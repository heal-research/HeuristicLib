using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;
using HEAL.HeuristicLib.Tests.Experiments.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;
using static HEAL.HeuristicLib.Tests.Runs.RunSessionTestSupport;

namespace HEAL.HeuristicLib.Tests.Runs;

public class RunSessionTests
{
    [Fact]
    public async Task ARun_GoesOnAfterItsObserverHasLeft()
    {
        var gate = new StepGate();
        var session = CreateSession(new SteppingAlgorithm(5, gate.BeforeStep));
        session.Start().ShouldBeTrue();
        await foreach (var _ in session.Follow(TestContext.Current.CancellationToken))
        {
            if (session.Run.LastState is not null)
                break;
        }

        gate.Open();

        (await session.WaitForEndAsync()).ShouldBe(new RunStatus(RunLifecycleState.Completed));
        Step(session.Run.LastState).ShouldBe(5);
    }

    [Fact]
    public async Task FollowingAnEndedRun_YieldsTheFinalStatusOnce()
    {
        var session = CreateSession(new SteppingAlgorithm(3));
        session.Start();
        await session.WaitForEndAsync();

        var changes = await session.Follow(TestContext.Current.CancellationToken).ToListAsync(TestContext.Current.CancellationToken);
        var last = await session.Follow(TestContext.Current.CancellationToken).LastAsync(TestContext.Current.CancellationToken);

        changes.ShouldBe([new RunStatus(RunLifecycleState.Completed)]);
        last.ShouldBe(new RunStatus(RunLifecycleState.Completed));
        session.Status.ShouldBe(last);
    }

    // Seen by an observer who waits for each change. The operator is stuck, so no search state wakes the observer instead.
    [Fact]
    public async Task EveryRequestThatChangesTheStatus_ReachesAWaitingObserver()
    {
        using var holding = new SemaphoreSlim(0);
        using var stuck = new SemaphoreSlim(0);
        using var firstState = new ManualResetEventSlim();
        var session = CreateSession(new SteppingAlgorithm(3, async _ =>
        {
            holding.Release();
            await stuck.WaitAsync(CancellationToken.None);
        }, () => firstState.Wait(TimeSpan.FromSeconds(60))));
        await using var observer = session.Follow(TestContext.Current.CancellationToken)
            .GetAsyncEnumerator(TestContext.Current.CancellationToken);
        (await observer.MoveNextAsync()).ShouldBeTrue();
        observer.Current.ShouldBe(new RunStatus(RunLifecycleState.Ready));

        (await NextAfterAsync(session.Start)).ShouldBe(new RunStatus(RunLifecycleState.Running));
        session.Run.LastState.ShouldBeNull();
        (await NextAfterAsync(() => { firstState.Set(); return true; })).ShouldBe(new RunStatus(RunLifecycleState.Running));
        await holding.WaitAsync(TestContext.Current.CancellationToken);

        (await NextAfterAsync(session.RequestPause)).ShouldBe(new RunStatus(RunLifecycleState.Running, PauseRequested: true));
        (await NextAfterAsync(session.Start)).ShouldBe(new RunStatus(RunLifecycleState.Running));
        (await NextAfterAsync(session.RequestPause)).ShouldBe(new RunStatus(RunLifecycleState.Running, PauseRequested: true));
        (await NextAfterAsync(session.Cancel)).ShouldBe(new RunStatus(RunLifecycleState.Running, CancelRequested: true));

        // The operator ignores the token, so the run is still there. Only another cancellation is accepted.
        Step(session.Run.LastState).ShouldBe(1);
        session.Start().ShouldBeFalse();
        session.RequestPause().ShouldBeFalse();
        session.Cancel().ShouldBeTrue();
        session.Status.ShouldBe(new RunStatus(RunLifecycleState.Running, CancelRequested: true));

        (await NextAfterAsync(() => stuck.Release() == 0)).ShouldBe(new RunStatus(RunLifecycleState.Canceled, CancelRequested: true));
        (await observer.MoveNextAsync()).ShouldBeFalse();

        async Task<RunStatus> NextAfterAsync(Func<bool> request)
        {
            var next = observer.MoveNextAsync().AsTask();
            next.IsCompleted.ShouldBeFalse();
            request().ShouldBeTrue();
            (await next.WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken)).ShouldBeTrue();
            return observer.Current;
        }
    }

    [Fact]
    public async Task EveryNewState_ReachesAWaitingObserver()
    {
        var gate = new StepGate();
        var session = CreateSession(new SteppingAlgorithm(4, gate.BeforeStep));
        session.Start();
        await gate.WaitUntilHoldingAsync(1, TestContext.Current.CancellationToken);
        await using var observer = session.Follow(TestContext.Current.CancellationToken)
            .GetAsyncEnumerator(TestContext.Current.CancellationToken);
        (await observer.MoveNextAsync()).ShouldBeTrue();
        Step(session.Run.LastState).ShouldBe(1);

        for (var step = 2; step <= 3; step++)
        {
            var next = observer.MoveNextAsync().AsTask();
            next.IsCompleted.ShouldBeFalse();
            gate.Release(1);
            (await next.WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken)).ShouldBeTrue();
            Step(session.Run.LastState).ShouldBe(step);
        }

        gate.Open();
        await session.WaitForEndAsync();
    }

    [Fact]
    public async Task ASlowObserver_ContinuesWithTheNewestStatus()
    {
        var session = CreateSession(new SteppingAlgorithm(1_000));
        await using var observer = session.Follow(TestContext.Current.CancellationToken)
            .GetAsyncEnumerator(TestContext.Current.CancellationToken);
        (await observer.MoveNextAsync()).ShouldBeTrue();
        observer.Current.ShouldBe(new RunStatus(RunLifecycleState.Ready));
        session.Start();
        await session.WaitForEndAsync();

        (await observer.MoveNextAsync()).ShouldBeTrue();
        observer.Current.ShouldBe(new RunStatus(RunLifecycleState.Completed));
        (await observer.MoveNextAsync()).ShouldBeFalse();
    }

    [Fact]
    public async Task CancelingAnObserversToken_EndsOnlyThatObserver()
    {
        var gate = new StepGate();
        var session = CreateSession(new SteppingAlgorithm(3, gate.BeforeStep));
        session.Start();
        await gate.WaitUntilHoldingAsync(1, TestContext.Current.CancellationToken);
        using var connection = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        await using var behind = session.Follow(connection.Token).GetAsyncEnumerator(TestContext.Current.CancellationToken);
        await behind.MoveNextAsync();
        await using var waiting = session.Follow(connection.Token).GetAsyncEnumerator(TestContext.Current.CancellationToken);
        await waiting.MoveNextAsync();
        var next = waiting.MoveNextAsync().AsTask();

        await connection.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() => next);
        session.Status.ShouldBe(new RunStatus(RunLifecycleState.Running));
        gate.Open();
        (await session.WaitForEndAsync()).State.ShouldBe(RunLifecycleState.Completed);
        // This one has a change to report and would not have to wait.
        await Should.ThrowAsync<OperationCanceledException>(async () => await behind.MoveNextAsync());
    }

    [Fact]
    public async Task APausedRun_ContinuesWithoutRepeatingAnIteration()
    {
        var gate = new StepGate();
        var iterations = 0;
        var session = CreateSession(new SteppingAlgorithm(5, gate.BeforeStep, () => iterations++));
        session.Start();
        await gate.WaitUntilHoldingAsync(1, TestContext.Current.CancellationToken);

        session.RequestPause().ShouldBeTrue();
        gate.Open();

        (await session.WaitForPauseAsync()).ShouldBe(new RunStatus(RunLifecycleState.Paused));
        Step(session.Run.LastState).ShouldBe(2);
        session.RequestPause().ShouldBeTrue();
        session.Status.ShouldBe(new RunStatus(RunLifecycleState.Paused));

        session.Start().ShouldBeTrue();
        (await session.WaitForEndAsync()).State.ShouldBe(RunLifecycleState.Completed);
        iterations.ShouldBe(5);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StartingBeforeAPauseTakesEffect_WithdrawsIt(bool pauseAgain)
    {
        var gate = new StepGate();
        var session = CreateSession(new SteppingAlgorithm(5, gate.BeforeStep));
        session.Start();
        await gate.WaitUntilHoldingAsync(1, TestContext.Current.CancellationToken);

        session.RequestPause();
        session.Start().ShouldBeTrue();
        if (pauseAgain)
            session.RequestPause();
        gate.Open();

        var status = await session.WaitUntilAsync(static status => status.State != RunLifecycleState.Running);
        status.State.ShouldBe(pauseAgain ? RunLifecycleState.Paused : RunLifecycleState.Completed);
        Step(session.Run.LastState).ShouldBe(pauseAgain ? 2 : 5);
    }

    [Fact]
    public async Task ARunThatPausesOften_FindsTheSameAsAnUninterruptedRun()
    {
        var problem = new TestFunctionProblem(new SphereFunction(dimension: 5));
        var algorithm = new GeneticAlgorithm<RealVector>
        {
            Creator = new UniformDistributedCreator(),
            Crossover = new SinglePointCrossover(),
            Mutator = new GaussianMutator(positions: 0.2, mutationStrength: 0.15),
            PopulationSize = 20,
            MaximumGenerations = 30
        };
        var best = Analyzer.BestSoFar<RealVector>();
        var uninterrupted = algorithm.CreateRun(
            problem, RandomNumberGenerator.Create(7), [best], cancellationToken: TestContext.Current.CancellationToken);
        var expected = await uninterrupted.CompleteAsync();

        var session = RunSession.Create(token =>
            algorithm.CreateRun(problem, RandomNumberGenerator.Create(7), [best], cancellationToken: token));
        while (!session.Status.HasEnded)
        {
            session.Start();
            session.RequestPause();
            await session.WaitUntilAsync(static status => status.State != RunLifecycleState.Running);
        }

        session.Run.LastState.ShouldNotBeNull().Population.EvaluatedCandidates.ShouldBe(expected.Population.EvaluatedCandidates);
        session.Run.Result(best).Select(point => (point.Evaluations, point.Value))
            .ShouldBe(uninterrupted.Result(best).Select(point => (point.Evaluations, point.Value)));
    }

    [Fact]
    public async Task ARun_StartsFromTheInitialStateAndContinuesWithoutIt()
    {
        var gate = new StepGate();
        var session = CreateSession(new SteppingAlgorithm(3, gate.BeforeStep), ExperimentTestSupport.CreateState(9));
        session.Start();
        await gate.WaitUntilHoldingAsync(1, TestContext.Current.CancellationToken);
        Step(session.Run.LastState).ShouldBe(10);
        session.RequestPause();
        gate.Open();
        await session.WaitForPauseAsync();

        session.Start();

        (await session.WaitForEndAsync()).State.ShouldBe(RunLifecycleState.Completed);
        Step(session.Run.LastState).ShouldBe(12);
    }

    [Fact]
    public async Task AnEndedRun_RefusesEveryRequest()
    {
        var session = CreateSession(new SteppingAlgorithm(2));
        session.Start();
        await session.WaitForEndAsync();

        session.Start().ShouldBeFalse();
        session.RequestPause().ShouldBeFalse();
        session.Cancel().ShouldBeFalse();

        session.Status.ShouldBe(new RunStatus(RunLifecycleState.Completed));
        Step(session.Run.LastState).ShouldBe(2);
    }

    [Fact]
    public async Task Canceling_AbortsTheIterationAndKeepsTheLastState()
    {
        var gate = new StepGate();
        var disposals = 0;
        var session = CreateSession(new SteppingAlgorithm(5, gate.BeforeStep, AfterEnd: () => disposals++));
        session.Start();
        await gate.WaitUntilHoldingAsync(1, TestContext.Current.CancellationToken);

        session.Cancel().ShouldBeTrue();

        (await session.WaitForEndAsync()).ShouldBe(new RunStatus(RunLifecycleState.Canceled, CancelRequested: true));
        Step(session.Run.LastState).ShouldBe(1);
        session.Run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
        disposals.ShouldBe(1);
    }

    [Fact]
    public async Task CancelingARunThatNeverStarted_EndsItWithoutAnIteration()
    {
        var iterations = 0;
        var session = CreateSession(new SteppingAlgorithm(3, BeforeState: () => iterations++));

        session.RequestPause().ShouldBeTrue();
        session.Status.ShouldBe(new RunStatus(RunLifecycleState.Ready));
        session.Cancel().ShouldBeTrue();

        (await session.WaitForEndAsync()).ShouldBe(new RunStatus(RunLifecycleState.Canceled, CancelRequested: true));
        iterations.ShouldBe(0);
        session.Run.LastState.ShouldBeNull();
    }

    // The cancellation arrives while the algorithm ends by itself.
    [Fact]
    public async Task ACancellationThatComesTooLate_LeavesTheRunCompleted()
    {
        RunSession? canceling = null;
        var accepted = false;
        var session = CreateSession(new SteppingAlgorithm(3, AfterEnd: () => accepted = canceling!.Cancel()));
        canceling = session;
        session.Start();

        (await session.WaitForEndAsync()).ShouldBe(new RunStatus(RunLifecycleState.Completed, CancelRequested: true));

        accepted.ShouldBeTrue();
        Step(session.Run.LastState).ShouldBe(3);
    }

    // Otherwise an application that closes a connection after the end would do so while a callback still uses it.
    [Fact]
    public async Task ACanceledRun_EndsAfterTheCallbacksOfItsToken()
    {
        var registered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var callbackMayEnd = new ManualResetEventSlim();
        var iterationEnded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var session = CreateSession(new SteppingAlgorithm(3, async token =>
        {
            var canceled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            token.Register(() =>
            {
                canceled.SetResult();
                callbackMayEnd.Wait(TimeSpan.FromSeconds(60));
                throw new IOException("The connection is closed already.");
            });
            registered.SetResult();
            await canceled.Task;
            token.ThrowIfCancellationRequested();
        }, AfterEnd: iterationEnded.SetResult));
        session.Start();
        await registered.Task.WaitAsync(TestContext.Current.CancellationToken);

        session.Cancel();
        await iterationEnded.Task.WaitAsync(TestContext.Current.CancellationToken);
        await Task.Delay(50, TestContext.Current.CancellationToken);

        session.Status.ShouldBe(new RunStatus(RunLifecycleState.Running, CancelRequested: true));
        callbackMayEnd.Set();
        // The exception of the callback reaches neither the caller nor the status.
        (await session.WaitForEndAsync()).ShouldBe(new RunStatus(RunLifecycleState.Canceled, CancelRequested: true));
    }

    // The token is easy to forget. The iteration in progress then finishes, but no further one starts.
    [Theory]
    [InlineData(RunLifecycleState.Ready, 0)]
    [InlineData(RunLifecycleState.Running, 2)]
    [InlineData(RunLifecycleState.Paused, 2)]
    public async Task CancelingARunCreatedWithoutTheToken_StartsNoFurtherIteration(RunLifecycleState state, int expectedStep)
    {
        var gate = new StepGate();
        var session = RunSession.Create(_ =>
            CreateRun(new SteppingAlgorithm(int.MaxValue, gate.BeforeStep), TestContext.Current.CancellationToken));
        if (state != RunLifecycleState.Ready)
        {
            session.Start();
            await gate.WaitUntilHoldingAsync(1, TestContext.Current.CancellationToken);
        }
        if (state == RunLifecycleState.Paused)
        {
            session.RequestPause();
            gate.Open();
            await session.WaitForPauseAsync();
        }

        session.Cancel();
        gate.Open();

        (await session.WaitForEndAsync()).ShouldBe(new RunStatus(RunLifecycleState.Canceled, CancelRequested: true));
        Step(session.Run.LastState).ShouldBe(expectedStep);
    }

    // An operator that times out throws a cancellation of its own, which is a failure.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AFailure_IsReportedInTheStatusAndNotThrown(bool throwsCancellation)
    {
        Exception failure = throwsCancellation
            ? new TaskCanceledException("The request timed out.")
            : new InvalidDataException("Bad data.");
        var session = CreateSession(new SteppingAlgorithm(3, _ => throw failure));
        session.Start();

        var last = await session.Follow(TestContext.Current.CancellationToken).LastAsync(TestContext.Current.CancellationToken);

        last.ShouldBe(new RunStatus(RunLifecycleState.Failed, Failure: failure));
        session.Run.Failure.ShouldBeSameAs(failure);
        Step(session.Run.LastState).ShouldBe(1);
        session.Start().ShouldBeFalse();
    }

    [Fact]
    public async Task AnOperatorThatTurnsTheCancellationIntoAnotherException_FailsTheRun()
    {
        var gate = new StepGate();
        var failure = new InvalidOperationException("The simulation stopped.");
        var session = CreateSession(new SteppingAlgorithm(3, async token =>
        {
            await gate.BeforeStep(token).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            throw failure;
        }));
        session.Start();
        await gate.WaitUntilHoldingAsync(1, TestContext.Current.CancellationToken);

        session.Cancel();

        (await session.WaitForEndAsync()).ShouldBe(new RunStatus(RunLifecycleState.Failed, CancelRequested: true, Failure: failure));
    }

    // The run is public for its results. This shows what happens to a caller who also reads its stream.
    [Fact]
    public async Task ReadingTheRunItself_TakesItAwayFromTheSession()
    {
        var gate = new StepGate();
        var session = CreateSession(new SteppingAlgorithm(5, gate.BeforeStep));
        session.Start();
        await gate.WaitUntilHoldingAsync(1, TestContext.Current.CancellationToken);
        session.RequestPause();
        gate.Open();
        await session.WaitForPauseAsync();
        await using var reader = session.Run.Stream().GetAsyncEnumerator(TestContext.Current.CancellationToken);
        await reader.MoveNextAsync();

        session.Start();

        var status = await session.WaitForEndAsync();
        status.State.ShouldBe(RunLifecycleState.Failed);
        status.Failure.ShouldBeOfType<InvalidOperationException>().Message.ShouldContain("already has an active execution stream");
    }

    // The other caller takes the run between two iterations, here as soon as the session has left the stream for a pause.
    [Fact]
    public async Task ReadingTheRunWhileItPauses_NeverLeavesTheSessionWithoutAnEnd()
    {
        for (var repetition = 0; repetition < 300; repetition++)
        {
            var session = CreateSession(new SteppingAlgorithm(int.MaxValue));
            // A thread of its own that never yields, because the session looks at the run right after it has left the stream.
            var reading = Task.Factory.StartNew(() =>
            {
                while (session.Run.LifecycleState != RunLifecycleState.Paused)
                    TestContext.Current.CancellationToken.ThrowIfCancellationRequested();
                var states = session.Run.Stream().GetAsyncEnumerator(TestContext.Current.CancellationToken);
                return (States: states, First: states.MoveNextAsync().AsTask());
            }, TestContext.Current.CancellationToken, TaskCreationOptions.LongRunning, TaskScheduler.Default);
            session.Start();
            session.RequestPause();
            var (reader, first) = await reading;
            await using var disposal = reader;
            await first;
            var status = await session.WaitUntilAsync(static status => status.State != RunLifecycleState.Running);

            if (status.State == RunLifecycleState.Paused)
            {
                session.Start();
                status = await session.WaitForEndAsync();
            }

            status.State.ShouldBe(RunLifecycleState.Failed);
            status.Failure.ShouldBeOfType<InvalidOperationException>();
        }
    }

    [Fact]
    public async Task ARunThatWasReadBefore_FailsWhenItGetsAnInitialState()
    {
        var run = CreateRun(new SteppingAlgorithm(5), TestContext.Current.CancellationToken);
        await run.Stream().FirstAsync(TestContext.Current.CancellationToken);
        var session = RunSession.Create(_ => run, ExperimentTestSupport.CreateState(10));

        session.Start();

        var status = await session.WaitForEndAsync();
        status.State.ShouldBe(RunLifecycleState.Failed);
        status.Failure.ShouldNotBeNull();
    }

    // With a run on every pool thread, other pool work such as an observer or a timer would have to wait for an end. The pool
    // makes its thread a background thread again after each work item, which tells one work item from the next.
    [Fact]
    public async Task TheRun_ReturnsItsPoolThreadAfterEveryState()
    {
        var background = new List<bool>();
        var session = CreateSession(new SteppingAlgorithm(4, BeforeState: () =>
        {
            background.Add(Thread.CurrentThread.IsBackground);
            Thread.CurrentThread.IsBackground = false;
        }));
        session.Start();

        await session.WaitForEndAsync();

        background.ShouldBe([true, true, true, true]);
    }

    // The request that starts a run can end long before the run does. Neither its context nor its values stay with the run.
    [Fact]
    public async Task TheRun_IsIndependentOfTheContextOfItsStarter()
    {
        var request = new AsyncLocal<string?>();
        var seen = new List<string?>();
        var context = new CountingContext();
        var session = CreateSession(new SteppingAlgorithm(10, async _ => await Task.Yield(), () => seen.Add(request.Value)));
        var before = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(context);
        request.Value = "request 17";
        try
        {
            session.Start();
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(before);
        }

        await session.WaitForEndAsync();

        seen.Count.ShouldBe(10);
        seen.ShouldAllBe(value => value == null);
        context.Posts.ShouldBe(0);
    }

    private sealed class CountingContext : SynchronizationContext
    {
        private int posts;

        public int Posts => Volatile.Read(ref posts);

        public override void Post(SendOrPostCallback d, object? state)
        {
            Interlocked.Increment(ref posts);
            base.Post(d, state);
        }
    }
}
