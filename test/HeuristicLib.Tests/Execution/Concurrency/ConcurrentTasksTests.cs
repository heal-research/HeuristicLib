namespace HEAL.HeuristicLib.Tests.Execution.Concurrency;

public class ConcurrentTasksTests
{
    // Only a defect waits this long.
    private static readonly TimeSpan HangLimit = TimeSpan.FromSeconds(30);

    private static CancellationToken TestToken => TestContext.Current.CancellationToken;

    // items against slots: one item, one slot, fewer, equal, more
    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 1)]
    [InlineData(3, 4)]
    [InlineData(4, 4)]
    [InlineData(5, 4)]
    public void EachItem_KeepsItsPositionAndReceivesTheForkOfThatPosition(int count, int slotCount)
    {
        var random = RandomNumberGenerator.Create(42);
        var expected = Enumerable.Range(0, count).Select(index => (index, random.Fork((ulong)index).NextInt(int.MaxValue)));

        var results = ConcurrentTasks.Execute([.. Enumerable.Range(0, count)], async (item, own, token) =>
        {
            // Later items answer first.
            await Task.Delay(5 * (count - item), token);
            return (item, own.NextInt(int.MaxValue));
        }, RandomNumberGenerator.Create(42), new SemaphoreSlim(slotCount), TestToken);

        results.ShouldBe(expected);
    }

    [Fact]
    public void PreCanceledBatch_StartsNoCall()
    {
        var token = new CancellationToken(canceled: true);
        var calls = 0;

        Should.Throw<OperationCanceledException>(() => Execute(3, 2, (_, _) => Task.FromResult(++calls), token))
            .CancellationToken.ShouldBe(token);
        Execute(0, 2, (_, _) => Task.FromResult(++calls), token).ShouldBeEmpty();

        calls.ShouldBe(0);
    }

    // canceling item: the last one leaves a complete batch, the one before it an incomplete one
    [Theory]
    [InlineData(2, false)]
    [InlineData(1, true)]
    public void CancellationThatNoCallNotices_DiscardsOnlyAnIncompleteBatch(int cancelingItem, bool throws)
    {
        using var source = new CancellationTokenSource();
        var started = new List<int>();
        IReadOnlyList<int>? results = null;

        var thrown = Record.Exception(() =>
        {
            results = Execute(3, 1, (item, _) =>
            {
                started.Add(item);
                if (item == cancelingItem)
                    source.Cancel();
                return Task.FromResult(item);
            }, source.Token);
        });

        if (throws)
        {
            thrown.ShouldBeAssignableTo<OperationCanceledException>()!.CancellationToken.ShouldBe(source.Token);
        }
        else
        {
            thrown.ShouldBeNull();
            results.ShouldBe([0, 1, 2]);
        }

        started.ShouldBe(Enumerable.Range(0, cancelingItem + 1));
    }

    // Aborting a connection often surfaces as an input or output error instead of a cancellation.
    [Fact]
    public void ErrorAfterTheCancellation_IsPartOfTheCancellation()
    {
        using var source = new CancellationTokenSource();

        Should.Throw<OperationCanceledException>(() => Execute(4, 2, async (item, stop) =>
        {
            if (item == 1)
                await source.CancelAsync();
            await UntilCanceled(stop);
            throw new IOException("aborted");
        }, source.Token)).CancellationToken.ShouldBe(source.Token);
    }

    [Fact]
    public async Task FirstFailure_CancelsTheCallsInFlightAndWaitsForThem()
    {
        var secondIsRunning = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondEnded = false;
        var starts = 0;

        var batch = Task.Run(() => Execute(4, 2, async (item, stop) =>
        {
            Interlocked.Increment(ref starts);
            if (item == 0)
            {
                await secondIsRunning.Task;
                throw new IOException("first");
            }

            secondIsRunning.SetResult();
            await UntilCanceled(stop);
            await Task.Delay(20, CancellationToken.None);
            secondEnded = true;
            throw new IOException("consequence");
        }, TestToken), TestToken);

        (await Should.ThrowAsync<IOException>(() => batch.WaitAsync(HangLimit, TestToken))).Message.ShouldBe("first");
        secondEnded.ShouldBeTrue();
        starts.ShouldBe(2);
    }

    // The semaphore is full again at the end, and it would reject a slot that is returned twice.
    [Fact]
    public void CallThatThrowsBeforeItReturnsATask_CancelsTheOthersAndReturnsEverySlot()
    {
        var slots = new SemaphoreSlim(2, 2);
        var starts = 0;
        var firstEnded = false;

        Should.Throw<IOException>(() => Execute(4, slots, (item, stop) =>
        {
            starts++;
            return item == 0 ? RunFirst(stop) : throw new IOException("synchronous");
        }, TestToken)).Message.ShouldBe("synchronous");

        firstEnded.ShouldBeTrue();
        starts.ShouldBe(2);
        slots.CurrentCount.ShouldBe(2);

        async Task<int> RunFirst(CancellationToken stop)
        {
            await UntilCanceled(stop);
            firstEnded = true;
            return 0;
        }
    }

    [Fact]
    public void CancellationAfterAFailure_DoesNotHideTheFailure()
    {
        using var source = new CancellationTokenSource();
        var secondIsRunning = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        Should.Throw<IOException>(() => Execute(2, 2, async (item, stop) =>
        {
            if (item == 0)
            {
                await secondIsRunning.Task;
                throw new IOException("first");
            }

            secondIsRunning.SetResult();
            await UntilCanceled(stop);
            await source.CancelAsync();
            throw new OperationCanceledException(source.Token);
        }, source.Token)).Message.ShouldBe("first");

        source.IsCancellationRequested.ShouldBeTrue();
    }

    [Fact]
    public void FailingCancellationCallback_DoesNotHideTheFailure()
    {
        Should.Throw<IOException>(() => Execute(2, 1, (_, stop) =>
        {
            stop.Register(() => throw new InvalidOperationException("callback"));
            throw new IOException("original");
        }, TestToken)).Message.ShouldBe("original");
    }

    // A call can fail before and after its first await. Only one call throws, because a second throw of the same exception
    // would replace its stack trace.
    [Theory]
    [InlineData(1, false)]
    [InlineData(3, false)]
    [InlineData(1, true)]
    [InlineData(3, true)]
    public void Failure_ArrivesAsTheOriginalExceptionWithItsStackTrace(int slotCount, bool waits)
    {
        var failure = new IOException("diverged");

        var thrown = Should.Throw<IOException>(() => Execute(5, slotCount, async (item, stop) =>
        {
            if (item == 0)
                return await Diverge(waits);
            await UntilCanceled(stop);
            return item;
        }, TestToken));

        thrown.ShouldBeSameAs(failure);
        thrown.StackTrace.ShouldNotBeNull().ShouldContain(nameof(Diverge));

        async Task<int> Diverge(bool waitsFirst)
        {
            if (waitsFirst)
                await Task.Yield();
            throw failure;
        }
    }

    // A client reports its own time limit as a cancellation that the run did not ask for.
    [Fact]
    public void CanceledCallInABatchThatWasNotCanceled_IsAFailure()
    {
        var timeout = new TaskCanceledException("own time limit");

        Should.Throw<TaskCanceledException>(() => Execute(3, 2, (_, _) => Task.FromException<int>(timeout), TestToken))
            .ShouldBeSameAs(timeout);
    }

    [Fact]
    public async Task BatchesThatShareTheirSlots_ShareTheLimitAndReturnEverySlot()
    {
        var slots = new SemaphoreSlim(3);
        var running = 0;
        var maximum = 0;
        var sync = new Lock();

        // Batches 0 to 3 fail at the item of their number, and the others complete.
        var endings = await Task.WhenAll(Enumerable.Range(0, 6)
            .Select(batch => Task.Run(() => Record.Exception(() => RunBatch(batch)), TestToken)));

        endings.Count(ending => ending is IOException).ShouldBe(4);
        endings.Count(ending => ending is null).ShouldBe(2);
        maximum.ShouldBe(3);
        slots.CurrentCount.ShouldBe(3);

        void RunBatch(int batch)
        {
            Execute(20, slots, async (item, _) =>
            {
                lock (sync)
                    maximum = Math.Max(maximum, ++running);
                await Task.Delay(1, CancellationToken.None);
                lock (sync)
                    running--;
                return batch < 4 && batch == item ? throw new IOException() : item;
            }, TestToken);
        }
    }

    // The large batch would take far longer than the hang limit, so the small one can only finish by taking turns.
    [Fact]
    public async Task SmallBatch_DoesNotWaitForAllOfALargeOne()
    {
        using var source = CancellationTokenSource.CreateLinkedTokenSource(TestToken);
        var slots = new SemaphoreSlim(1);
        var largeIsRunning = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var large = Task.Run(() => Execute(100_000, slots, async (item, _) =>
        {
            largeIsRunning.TrySetResult();
            await Task.Delay(1, CancellationToken.None);
            return item;
        }, source.Token), TestToken);
        await largeIsRunning.Task.WaitAsync(HangLimit, TestToken);

        var small = Task.Run(() => Execute(3, slots, (item, _) => Task.FromResult(item), source.Token), TestToken);

        (await small.WaitAsync(HangLimit, TestToken)).ShouldBe([0, 1, 2]);
        await source.CancelAsync();
        await Should.ThrowAsync<OperationCanceledException>(() => large.WaitAsync(HangLimit, TestToken));
    }

    // The first call queues for the slot on behalf of another batch, so the second one waits for a slot that never comes.
    [Fact]
    public async Task CanceledBatch_DoesNotWaitForTheSlotOfAnotherBatch()
    {
        using var source = new CancellationTokenSource();
        var slots = new SemaphoreSlim(1);
        var otherHasTheSlot = new TaskCompletionSource<Task>(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;

        var batch = Task.Run(() => Execute(2, slots, (_, _) =>
        {
            otherHasTheSlot.TrySetResult(slots.WaitAsync(CancellationToken.None));
            return Task.FromResult(++calls);
        }, source.Token), TestToken);
        await (await otherHasTheSlot.Task.WaitAsync(HangLimit, TestToken)).WaitAsync(HangLimit, TestToken);
        await source.CancelAsync();

        (await Should.ThrowAsync<OperationCanceledException>(() => batch.WaitAsync(HangLimit, TestToken)))
            .CancellationToken.ShouldBe(source.Token);
        calls.ShouldBe(1);
        slots.CurrentCount.ShouldBe(0);
    }

    // A blocked user interface thread runs no posted work, so a call that resumes on its context would wait forever.
    [Fact]
    public void Execute_CompletesOnABlockedSynchronizationContext()
    {
        IReadOnlyList<int>? results = null;
        var token = TestToken;
        var thread = new Thread(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new BlockedSynchronizationContext());
            results = Execute(4, 2, async (item, stop) =>
            {
                await Task.Delay(1, stop);
                return item;
            }, token);
        })
        { IsBackground = true };

        thread.Start();

        thread.Join(HangLimit).ShouldBeTrue("Execute did not return.");
        results.ShouldBe([0, 1, 2, 3]);
    }

    // Random counts, limits, failures and cancellations: no call outlives the batch, no item starts twice, the limit holds
    // and the outcome is the complete result, the failure or the cancellation.
    [Fact]
    public void RandomSchedules_KeepTheInvariants()
    {
        var endings = Enumerable.Range(0, 500).Select(RunRandomSchedule).CountBy(ending => ending).ToDictionary();

        endings.Keys.ShouldBe(["result", "failure", "cancellation"], ignoreOrder: true);
    }

    private static string RunRandomSchedule(int seed)
    {
        var random = RandomNumberGenerator.Create(seed);
        var count = random.NextInt(1, 25);
        var slots = new SemaphoreSlim(random.NextInt(1, 9));
        var slotCount = slots.CurrentCount;
        var failing = random.NextDouble() < 0.3 ? random.NextInt(0, count) : -1;
        var canceling = random.NextDouble() < 0.3 ? random.NextInt(0, count) : -1;
        using var source = new CancellationTokenSource();
        var starts = new int[count];
        var running = 0;
        var exceeded = false;

        var ending = Record.Exception(() => Execute(count, slots, async (item, stop) =>
        {
            Interlocked.Increment(ref starts[item]);
            if (Interlocked.Increment(ref running) > slotCount)
                exceeded = true;
            try
            {
                for (var turn = random.Fork(item).NextInt(0, 4); turn > 0; turn--)
                    await Task.Yield();
                if (item == canceling)
                    await source.CancelAsync();
                stop.ThrowIfCancellationRequested();
                return item == failing ? throw new IOException() : item;
            }
            finally
            {
                Interlocked.Decrement(ref running);
            }
        }, source.Token).ShouldBe(Enumerable.Range(0, count)));

        running.ShouldBe(0, $"seed {seed}");
        exceeded.ShouldBeFalse($"seed {seed}");
        slots.CurrentCount.ShouldBe(slotCount, $"seed {seed}");
        starts.ShouldAllBe(times => times <= 1, $"seed {seed}");
        var name = ending switch
        {
            null => "result",
            IOException => "failure",
            OperationCanceledException canceled when canceled.CancellationToken == source.Token => "cancellation",
            _ => throw new InvalidOperationException($"Seed {seed} ended with an unexpected exception.", ending)
        };
        string[] possible = (failing >= 0, canceling >= 0) switch
        {
            (false, false) => ["result"],
            (true, false) => ["failure"],
            (false, true) => ["cancellation"],
            (true, true) => ["failure", "cancellation"]
        };
        possible.ShouldContain(name, $"seed {seed}");
        return name;
    }

    private static IReadOnlyList<int> Execute(
        int count, int slotCount, Func<int, CancellationToken, Task<int>> func, CancellationToken cancellationToken)
    {
        return Execute(count, new SemaphoreSlim(slotCount), func, cancellationToken);
    }

    private static IReadOnlyList<int> Execute(
        int count, SemaphoreSlim slots, Func<int, CancellationToken, Task<int>> func, CancellationToken cancellationToken)
    {
        return ConcurrentTasks.Execute(
            [.. Enumerable.Range(0, count)], (item, _, stop) => func(item, stop), RandomNumberGenerator.NoRandom, slots, cancellationToken);
    }

    private static async Task UntilCanceled(CancellationToken cancellationToken)
    {
        var canceled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var registration = cancellationToken.Register(canceled.SetResult);
        await canceled.Task;
    }

    // Drops posted work, like a thread that is blocked and never pumps its queue.
    private sealed class BlockedSynchronizationContext : SynchronizationContext
    {
        public override void Post(SendOrPostCallback d, object? state)
        {
        }
    }
}
