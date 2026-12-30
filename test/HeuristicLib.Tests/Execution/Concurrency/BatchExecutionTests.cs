namespace HEAL.HeuristicLib.Tests.Execution.Concurrency;

public class BatchExecutionTests
{
    // Valid values are -1 and positive ones, as for ParallelOptions.MaxDegreeOfParallelism.
    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    public void AnInvalidMaxDegreeOfParallelism_IsRejectedBeforeAnyItemRuns(int maxDegreeOfParallelism)
    {
        var started = 0;

        Should.Throw<ArgumentOutOfRangeException>(() => BatchExecution.Execute(3, _ => ++started, RandomNumberGenerator.Create(42), maxDegreeOfParallelism))
            .ParamName.ShouldBe("maxDegreeOfParallelism");

        started.ShouldBe(0);
    }

    [Theory]
    [InlineData(-2, false)]
    [InlineData(-1, true)]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void TheCheckAndTheGuardOfAMaxDegreeOfParallelism_Agree(int maxDegreeOfParallelism, bool valid)
    {
        BatchExecution.IsValidMaxDegreeOfParallelism(maxDegreeOfParallelism).ShouldBe(valid);
        (Record.Exception(() => BatchExecution.ThrowIfInvalidMaxDegreeOfParallelism(maxDegreeOfParallelism)) is null).ShouldBe(valid);
    }

    // A count beyond Array.MaxLength fails at allocation without reserving storage, so only an earlier check passes.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(-1)]
    public void PreCanceledBatch_ThrowsBeforeAllocatingItsOutput(int maxDegreeOfParallelism)
    {
        var token = new CancellationToken(canceled: true);

        Should.Throw<OperationCanceledException>(() => BatchExecution.Execute(Array.MaxLength + 1, _ => 0, RandomNumberGenerator.Create(42), maxDegreeOfParallelism, token))
            .CancellationToken.ShouldBe(token);
        BatchExecution.Execute(0, _ => 0, RandomNumberGenerator.Create(42), maxDegreeOfParallelism, token).ShouldBeEmpty();
    }

    [Fact]
    public void CanceledSequentialBatch_StartsNoFurtherItem()
    {
        using var cancellation = new CancellationTokenSource();
        var started = 0;

        Should.Throw<OperationCanceledException>(() => BatchExecution.Execute(3, _ =>
        {
            if (++started == 2)
                cancellation.Cancel();
            return started;
        }, RandomNumberGenerator.Create(42), maxDegreeOfParallelism: 1, cancellation.Token));

        started.ShouldBe(2);
    }

    // An item may throw the cancellation of a token linked to the batch's one, such as a timeout on top of it.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CanceledConcurrentBatch_ThrowsOneCancellation(bool linkedToken)
    {
        using var cancellation = new CancellationTokenSource();
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellation.Token);
        var itemToken = linkedToken ? linked.Token : cancellation.Token;

        var thrown = Record.Exception(() => BatchExecution.Execute<int>(2, _ =>
        {
            cancellation.Cancel();
            throw new OperationCanceledException(itemToken);
        }, RandomNumberGenerator.Create(42), maxDegreeOfParallelism: -1, cancellation.Token));

        thrown.ShouldBeAssignableTo<OperationCanceledException>()!.CancellationToken.ShouldBe(cancellation.Token);
    }

    [Fact]
    public void FailureInACanceledConcurrentBatch_IsNotReportedAsCancellation()
    {
        using var cancellation = new CancellationTokenSource();

        var thrown = Should.Throw<AggregateException>(() => BatchExecution.Execute<int>(1, _ =>
        {
            cancellation.Cancel();
            throw new InvalidOperationException("Item failed.");
        }, RandomNumberGenerator.Create(42), maxDegreeOfParallelism: -1, cancellation.Token));

        thrown.InnerExceptions.ShouldContain(exception => exception is InvalidOperationException);
    }

    [Fact]
    public void Sequential_ProcessesInputsInOrder()
    {
        var processingOrder = new List<int>();

        var results = BatchExecution.Sequential([3, 1, 2], (value, _) =>
        {
            processingOrder.Add(value);
            return value * 2;
        }, RandomNumberGenerator.Create(42));

        processingOrder.ShouldBe([3, 1, 2]);
        results.ShouldBe([6, 2, 4]);
    }

    [Fact]
    public void Concurrent_PreservesOutputOrder()
    {
        var results = BatchExecution.Parallel([3, 1, 2], (value, _) => value * 2, RandomNumberGenerator.Create(42));

        results.ShouldBe([6, 2, 4]);
    }

    // -1 processes up to one item per processor at once.
    [Theory]
    [InlineData(2)]
    [InlineData(-1)]
    public void Concurrent_DoesNotExceedTheMaxDegreeOfParallelism(int maxDegreeOfParallelism)
    {
        var active = 0;
        var maximumActive = 0;

        _ = BatchExecution.Parallel(200, _ =>
        {
            var currentActive = Interlocked.Increment(ref active);
            UpdateMaximum(ref maximumActive, currentActive);
            Thread.SpinWait(2000);
            Interlocked.Decrement(ref active);
            return currentActive;
        }, RandomNumberGenerator.Create(42), maxDegreeOfParallelism);

        maximumActive.ShouldBeLessThanOrEqualTo(maxDegreeOfParallelism == -1 ? Environment.ProcessorCount : maxDegreeOfParallelism);
    }

    [Fact]
    public void Concurrent_RunsOperationsConcurrently()
    {
        // Two items that each wait for the other to start, so they finish in time only when two workers run them at once,
        // and a generous rendezvous timeout so slow thread pool injection on CI does not fail the test.
        var active = 0;
        var maximumActive = 0;
        using var bothStarted = new CountdownEvent(2);

        _ = BatchExecution.Parallel(2, _ =>
        {
            var currentActive = Interlocked.Increment(ref active);
            UpdateMaximum(ref maximumActive, currentActive);

            bothStarted.Signal();
            bothStarted.Wait(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);

            Interlocked.Decrement(ref active);
            return currentActive;
        }, RandomNumberGenerator.Create(42), maxDegreeOfParallelism: 2);

        maximumActive.ShouldBe(2);
    }

    // A free worker takes the next item, so a slow item holds up no other: the first item here waits for all the others.
    [Fact]
    public void Concurrent_ASlowItemHoldsUpNoOtherItem()
    {
        var items = Enumerable.Range(0, 200).ToArray();
        using var othersDone = new CountdownEvent(items.Length - 1);
        var othersFinishedFirst = false;

        _ = BatchExecution.Parallel(items, (item, _) =>
        {
            if (item == 0)
                othersFinishedFirst = othersDone.Wait(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
            else
                othersDone.Signal();
            return item;
        }, RandomNumberGenerator.Create(42), maxDegreeOfParallelism: 2);

        othersFinishedFirst.ShouldBeTrue();
    }

    [Theory]
    [InlineData(3, null)]
    [InlineData(20, 1)]
    [InlineData(20, 4)]
    public void CountOverloads_UseTheForkForEachBatchPosition(int count, int? maxDegreeOfParallelism)
    {
        var random = RandomNumberGenerator.Create(42);
        var expected = Enumerable.Range(0, count).Select(index => random.Fork((ulong)index).NextInt(int.MaxValue)).ToArray();

        var sequential = BatchExecution.Sequential(count, item => item.NextInt(int.MaxValue), RandomNumberGenerator.Create(42));
        var parallel = maxDegreeOfParallelism is int limit
            ? BatchExecution.Parallel(count, item => item.NextInt(int.MaxValue), RandomNumberGenerator.Create(42), limit)
            : BatchExecution.Parallel(count, item => item.NextInt(int.MaxValue), RandomNumberGenerator.Create(42));

        sequential.ShouldBe(expected);
        parallel.ShouldBe(expected);
    }

    [Fact]
    public void StateCarryingOverloads_PreserveOutputOrder()
    {
        var sequential = BatchExecution.Sequential([3, 1, 2], 10, (value, _, offset) => value + offset, RandomNumberGenerator.Create(42));
        var parallel = BatchExecution.Parallel([3, 1, 2], 10, (value, _, offset) => value + offset, RandomNumberGenerator.Create(42));

        sequential.ShouldBe([13, 11, 12]);
        parallel.ShouldBe(sequential);
    }

    [Fact]
    public void StateCarryingCountOverloads_ApplyTheSameStateToEachFork()
    {
        const int count = 4;
        const long factor = 3;
        var random = RandomNumberGenerator.Create(42);
        var expected = Enumerable.Range(0, count).Select(index => random.Fork((ulong)index).NextInt(int.MaxValue) * factor).ToArray();
        Func<IRandomNumberGenerator, long, long> operation = (item, scale) => item.NextInt(int.MaxValue) * scale;

        BatchExecution.Sequential(count, factor, operation, RandomNumberGenerator.Create(42)).ShouldBe(expected);
        BatchExecution.Execute(count, factor, operation, RandomNumberGenerator.Create(42), maxDegreeOfParallelism: 1, cancellationToken: TestContext.Current.CancellationToken).ShouldBe(expected);
        BatchExecution.Parallel(count, factor, operation, RandomNumberGenerator.Create(42)).ShouldBe(expected);
        BatchExecution.Parallel(count, factor, operation, RandomNumberGenerator.Create(42), maxDegreeOfParallelism: 2).ShouldBe(expected);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void StateCarryingOverloads_UseTheForkForEachBatchPosition(int maxDegreeOfParallelism)
    {
        var inputs = new[] { 3, 1, 2 };
        const long factor = 3;
        var random = RandomNumberGenerator.Create(42);
        var expected = inputs.Select((value, index) => value + (random.Fork((ulong)index).NextInt(int.MaxValue) * factor)).ToArray();

        var sequential = BatchExecution.Execute(inputs, factor, (value, item, scale) => value + (item.NextInt(int.MaxValue) * scale),
            RandomNumberGenerator.Create(42), maxDegreeOfParallelism: 1, cancellationToken: TestContext.Current.CancellationToken);
        var concurrent = BatchExecution.Execute(inputs, factor, (value, item, scale) => value + (item.NextInt(int.MaxValue) * scale),
            RandomNumberGenerator.Create(42), maxDegreeOfParallelism, cancellationToken: TestContext.Current.CancellationToken);

        sequential.ShouldBe(expected);
        concurrent.ShouldBe(expected);
    }

    [Fact]
    public void EmptyInputs_ProduceEmptyOutputs()
    {
        Func<IRandomNumberGenerator, int> countOperation = _ => throw new InvalidOperationException();
        Func<int, IRandomNumberGenerator, int> listOperation = (_, _) => throw new InvalidOperationException();

        BatchExecution.Sequential(0, countOperation, RandomNumberGenerator.Create(42)).ShouldBeEmpty();
        BatchExecution.Parallel(0, countOperation, RandomNumberGenerator.Create(42)).ShouldBeEmpty();
        BatchExecution.Sequential(Array.Empty<int>(), listOperation, RandomNumberGenerator.Create(42)).ShouldBeEmpty();
        BatchExecution.Parallel(Array.Empty<int>(), listOperation, RandomNumberGenerator.Create(42)).ShouldBeEmpty();

        Func<int, IRandomNumberGenerator, int, int> statefulOperation = (_, _, _) => throw new InvalidOperationException();

        BatchExecution.Sequential(Array.Empty<int>(), 0, statefulOperation, RandomNumberGenerator.Create(42)).ShouldBeEmpty();
        BatchExecution.Parallel(Array.Empty<int>(), 0, statefulOperation, RandomNumberGenerator.Create(42)).ShouldBeEmpty();
    }

    // Failures follow the Task Parallel Library: a concurrent batch wraps the item failure in an AggregateException.
    [Fact]
    public void Parallel_WrapsItemFailuresInAnAggregateException()
    {
        var failure = new InvalidOperationException("Failure");

        var exception = Should.Throw<AggregateException>(() =>
            BatchExecution.Parallel<int>(1, _ => throw failure, RandomNumberGenerator.Create(42)));

        exception.InnerExceptions.ShouldHaveSingleItem().ShouldBeSameAs(failure);
    }

    // A sequential batch throws the original exception of the first failing item and runs no later item.
    [Fact]
    public void Sequential_ThrowsTheFirstFailureUnwrapped()
    {
        var failure = new InvalidOperationException("Failure");
        var processed = new List<int>();

        var exception = Should.Throw<InvalidOperationException>(() =>
            BatchExecution.Sequential([0, 1, 2], (value, _) =>
            {
                processed.Add(value);
                return value == 1 ? throw failure : value;
            }, RandomNumberGenerator.Create(42)));

        exception.ShouldBeSameAs(failure);
        processed.ShouldBe([0, 1]);
    }

    private static void UpdateMaximum(ref int maximum, int candidate)
    {
        var currentMaximum = Volatile.Read(ref maximum);
        while (candidate > currentMaximum)
        {
            var observed = Interlocked.CompareExchange(ref maximum, candidate, currentMaximum);
            if (observed == currentMaximum)
            {
                return;
            }

            currentMaximum = observed;
        }
    }
}
