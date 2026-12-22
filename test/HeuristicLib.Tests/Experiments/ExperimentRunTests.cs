using System.Runtime.CompilerServices;
using HEAL.HeuristicLib.Experiments;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Tests.Experiments.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Experiments;

public class ExperimentRunTests
{
    [Fact]
    public void RepeatingOneConfigurationRetainsTheOriginalAlgorithm()
    {
        var algorithm = new AdditiveStepAlgorithm(1);
        var problem = MetaAlgorithmTestHelpers.CreateIntegerProblem();
        var run = algorithm.Repeat(2).CreateRun(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);

        run.Trials.Select(trial => (trial.ProblemPosition, trial.ParameterCandidateIndex, trial.Repetition)).ShouldBe([(0, 0, 0), (0, 0, 1)]);
        run.Trials.ShouldAllBe(trial => ReferenceEquals(trial.Algorithm, algorithm) && ReferenceEquals(trial.Problem, problem));
    }

    // Valid values are -1 and positive ones, as for ParallelOptions.MaxDegreeOfParallelism.
    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    public async Task AnInvalidMaxDegreeOfParallelism_IsRejectedBeforeTheExperimentStarts(int maxDegreeOfParallelism)
    {
        var run = CreateRun();

        Should.Throw<ArgumentOutOfRangeException>(() => run.Stream(maxDegreeOfParallelism)).ParamName.ShouldBe("maxDegreeOfParallelism");
        Should.Throw<ArgumentOutOfRangeException>(() => run.StartTrials(maxDegreeOfParallelism));
        await Should.ThrowAsync<ArgumentOutOfRangeException>(() => run.CompleteAsync(maxDegreeOfParallelism));

        run.LifecycleState.ShouldBe(RunLifecycleState.Ready);
        run.Trials.ShouldAllBe(trial => trial.Run.LifecycleState == RunLifecycleState.Ready);
    }

    [Fact]
    public async Task AStreamThatIsNeverRead_LeavesTheExperimentAndItsTrialsReady()
    {
        var run = CreateRun();

        _ = run.Stream(maxDegreeOfParallelism: 2);

        run.LifecycleState.ShouldBe(RunLifecycleState.Ready);
        run.Trials.ShouldAllBe(trial => trial.Run.LifecycleState == RunLifecycleState.Ready);
        (await run.CompleteAsync()).Length.ShouldBe(run.Trials.Length);
        run.LifecycleState.ShouldBe(RunLifecycleState.Completed);
    }

    [Fact]
    public async Task AStreamThatIsNeverRead_LeavesItsSetupFailuresToTheNextStream()
    {
        var probe = new ExecutionProbe();
        var run = ExperimentTestSupport.CreateRun(Experiment.Create([
            new ProbeAlgorithm(0, probe, FailDuringSetup: true).AsParameterGrid(),
            new ProbeAlgorithm(1, probe).AsParameterGrid()]));
        var cancellationToken = TestContext.Current.CancellationToken;
        _ = run.Stream();

        var exception = await Should.ThrowAsync<AggregateException>(async () =>
            _ = await run.Stream().ToListAsync(cancellationToken));

        exception.InnerExceptions.Cast<ExperimentTrialException>().Select(failure => failure.ParameterCandidateIndex).ShouldBe([0]);
        probe.SetupCount.ShouldBe(2);
        probe.Candidates.ShouldBe([1]);
        run.LifecycleState.ShouldBe(RunLifecycleState.Failed);
    }

    [Fact]
    public async Task ATrialRunDirectlyBeforeTheStreamIsRead_KeepsTheExperimentFromStarting()
    {
        var run = CreateRun();
        var cancellationToken = TestContext.Current.CancellationToken;
        var stream = run.Stream();
        _ = await run.Trials[0].Run.CompleteAsync();

        await Should.ThrowAsync<InvalidOperationException>(async () => _ = await stream.ToListAsync(cancellationToken));

        run.Trials.Select(trial => trial.Run.LifecycleState).ShouldBe([RunLifecycleState.Completed, RunLifecycleState.Ready]);
    }

    [Fact]
    public void CombinedExecution_CreatesExecutionsBeforeEnumeration()
    {
        var evaluator = new CountingResolutionEvaluator();
        var algorithm = new CountingExecutionAlgorithm(1, evaluator);
        var experiment = algorithm.Repeat(2);
        var run = experiment.CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);

        algorithm.ExecutionCount.ShouldBe(0);
        evaluator.ExecutionCount.ShouldBe(0);

        _ = run.Stream();

        algorithm.ExecutionCount.ShouldBe(2);
        evaluator.ExecutionCount.ShouldBe(2);
    }

    [Fact]
    public async Task StartTrials_ReservesTheExperimentUntilItsTrialsEnd()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var run = new GatedAlgorithm(gate.Task).Repeat(2).CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);

        var tasks = run.StartTrials();

        run.LifecycleState.ShouldBe(RunLifecycleState.Running);
        Should.Throw<InvalidOperationException>(() => run.StartTrials());
        gate.SetResult();
        await Task.WhenAll(tasks);
        run.LifecycleState.ShouldBe(RunLifecycleState.Completed);
        run.Trials.ShouldAllBe(trial => trial.Run.LifecycleState == RunLifecycleState.Completed);
    }

    [Fact]
    public void IndividualExecution_PreventsCombinedExecutionButLeavesOtherTrialsAvailable()
    {
        var run = CreateRun();

        _ = run.Trials[0].Run.Complete();

        run.LifecycleState.ShouldBe(RunLifecycleState.Ready);
        Should.Throw<InvalidOperationException>(() => run.Stream());
        _ = run.Trials[1].Run.Complete();
    }

    [Fact]
    public void Stream_OfARunWhoseTokenIsCanceled_ThrowsAndCancelsTheExperiment()
    {
        using var cancellation = new CancellationTokenSource();
        var run = CreateRun(cancellation.Token);
        cancellation.Cancel();

        Should.Throw<OperationCanceledException>(() => run.Stream()).CancellationToken.ShouldBe(cancellation.Token);

        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
        Should.Throw<InvalidOperationException>(() => run.Stream());
    }

    [Fact]
    public async Task CompleteAsync_ReportsCompletedLifecycle()
    {
        var run = CreateRun();

        _ = await run.CompleteAsync();

        run.LifecycleState.ShouldBe(RunLifecycleState.Completed);
        run.Trials.ShouldAllBe(trial => trial.Run.LifecycleState == RunLifecycleState.Completed);
    }

    [Fact]
    public async Task LeavingTheStreamAfterCancelingTheRunToken_ReportsCanceledLifecycle()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var run = new ProbeAlgorithm(1, HoldAfterYieldMilliseconds: 1_000).Repeat(2).CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: cancellation.Token);

        await using (var states = run.Stream().GetAsyncEnumerator(TestContext.Current.CancellationToken))
        {
            (await states.MoveNextAsync()).ShouldBeTrue();
            await cancellation.CancelAsync();
        }

        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
    }

    [Fact]
    public void CancelingDuringPreparation_LeavesNoTrialRunning()
    {
        using var cancellation = new CancellationTokenSource();
        var run = new PreparationAlgorithm(cancellation.Cancel).Repeat(2).CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: cancellation.Token);

        Should.Throw<OperationCanceledException>(() => run.Stream());

        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
        run.Trials.Select(trial => trial.Run.LifecycleState).ShouldBe([RunLifecycleState.Canceled, RunLifecycleState.Ready]);
    }

    // The trial's callback holds the canceling thread until the stream has ended, and the next trial must not start meanwhile.
    [Fact]
    public async Task CancelingTheRunToken_StartsNoFurtherTrialWhileTheCancellationIsInProgress()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var released = new ManualResetEventSlim();
        using var cancellation = new CancellationTokenSource();
        var run = new HoldingAlgorithm(started, released).Repeat(2).CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: cancellation.Token);
        var consuming = run.Stream().ToListAsync(TestContext.Current.CancellationToken).AsTask();
        await started.Task.WaitAsync(TestContext.Current.CancellationToken);
        // The callbacks block, so cancel on a thread outside the pool.
        var canceling = Task.Factory.StartNew(cancellation.Cancel, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        OperationCanceledException thrown;

        try
        {
            thrown = await Should.ThrowAsync<OperationCanceledException>(() => consuming);
        }
        finally
        {
            released.Set();
            await canceling;
        }

        thrown.CancellationToken.ShouldBe(cancellation.Token);
        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
        run.Trials.Select(trial => trial.Run.LifecycleState).ShouldBe([RunLifecycleState.Canceled, RunLifecycleState.Ready]);
    }

    [Fact]
    public async Task ATrialStartedDirectlyWhileTheExperimentRuns_FailsInsteadOfResuming()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cancellationToken = TestContext.Current.CancellationToken;
        var run = new GatedAlgorithm(gate.Task).Repeat(2).CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: cancellationToken);
        await using var experiment = run.Stream().GetAsyncEnumerator(cancellationToken);
        (await experiment.MoveNextAsync()).ShouldBeTrue();
        await using (var trial = run.Trials[1].Run.Stream().GetAsyncEnumerator(cancellationToken))
        {
            (await trial.MoveNextAsync()).ShouldBeTrue();
        }

        gate.SetResult();
        var exception = await Should.ThrowAsync<AggregateException>(async () =>
        {
            while (await experiment.MoveNextAsync())
            {
                experiment.Current.Trial.Repetition.ShouldBe(0);
            }
        });

        exception.InnerExceptions.Cast<ExperimentTrialException>().Select(failure => failure.Repetition).ShouldBe([1]);
        run.LifecycleState.ShouldBe(RunLifecycleState.Failed);
        run.Trials.Select(trial => trial.Run.LifecycleState).ShouldBe([RunLifecycleState.Completed, RunLifecycleState.Paused]);
    }

    [Fact]
    public async Task CancelingTheTokenAfterTheLastState_LeavesTheExperimentCompleted()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var run = new EndingAlgorithm(cancellation.Cancel).Repeat(1).CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: cancellation.Token);

        var results = await run.CompleteAsync();

        results.Length.ShouldBe(1);
        run.LifecycleState.ShouldBe(RunLifecycleState.Completed);
        run.Trials.Single().Run.LifecycleState.ShouldBe(RunLifecycleState.Completed);
    }

    // Yields the states of a probe, waits for the gate and yields them again.
    private sealed record GatedAlgorithm(Task Gate) : Algorithm<GatedAlgorithm, int, PopulationState<int>>
    {
        protected override IAlgorithmExecutor<PopulationState<int>> CreateExecutor<TSearchSpace, TProblem>(ResolutionScope<int, TSearchSpace, TProblem, PopulationState<int>> scope)
        {
            return new Executor(scope.Resolve(new ProbeAlgorithm(1)), Gate);
        }

        private sealed class Executor(IAlgorithmExecutor<PopulationState<int>> probe, Task gate) : AlgorithmExecutor<PopulationState<int>>
        {
            public override async IAsyncEnumerable<PopulationState<int>> RunStreamingAsync(IRandomNumberGenerator random, PopulationState<int>? initialState = null, [EnumeratorCancellation] CancellationToken ct = default)
            {
                await foreach (var state in probe.RunStreamingAsync(random, initialState, ct))
                {
                    yield return state;
                }

                await gate.WaitAsync(ct);
                await foreach (var state in probe.RunStreamingAsync(random, null, ct))
                {
                    yield return state;
                }
            }
        }
    }

    // Yields the states of a probe and calls back before it ends.
    private sealed record EndingAlgorithm(Action Ending) : Algorithm<EndingAlgorithm, int, PopulationState<int>>
    {
        protected override IAlgorithmExecutor<PopulationState<int>> CreateExecutor<TSearchSpace, TProblem>(ResolutionScope<int, TSearchSpace, TProblem, PopulationState<int>> scope)
        {
            return new Executor(scope.Resolve(new ProbeAlgorithm(1)), Ending);
        }

        private sealed class Executor(IAlgorithmExecutor<PopulationState<int>> probe, Action ending) : AlgorithmExecutor<PopulationState<int>>
        {
            public override async IAsyncEnumerable<PopulationState<int>> RunStreamingAsync(IRandomNumberGenerator random, PopulationState<int>? initialState = null, [EnumeratorCancellation] CancellationToken ct = default)
            {
                await foreach (var state in probe.RunStreamingAsync(random, initialState, ct))
                {
                    yield return state;
                }

                ending();
            }
        }
    }

    // Waits for its token. Once canceled, a callback registered before the wait holds the canceling thread until released.
    private sealed record HoldingAlgorithm(TaskCompletionSource Started, ManualResetEventSlim Released) : Algorithm<HoldingAlgorithm, int, PopulationState<int>>
    {
        protected override IAlgorithmExecutor<PopulationState<int>> CreateExecutor<TSearchSpace, TProblem>(ResolutionScope<int, TSearchSpace, TProblem, PopulationState<int>> scope) =>
            new Executor(Started, Released);

        private sealed class Executor(TaskCompletionSource started, ManualResetEventSlim released) : AlgorithmExecutor<PopulationState<int>>
        {
            public override async IAsyncEnumerable<PopulationState<int>> RunStreamingAsync(IRandomNumberGenerator random, PopulationState<int>? initialState = null, [EnumeratorCancellation] CancellationToken ct = default)
            {
                ct.Register(() => released.Wait(TimeSpan.FromSeconds(10), CancellationToken.None));
                started.SetResult();
                await Task.Delay(Timeout.Infinite, ct);
                yield break;
            }
        }
    }

    private sealed record PreparationAlgorithm(Action Prepared) : Algorithm<PreparationAlgorithm, int, PopulationState<int>>
    {
        protected override IAlgorithmExecutor<PopulationState<int>> CreateExecutor<TSearchSpace, TProblem>(ResolutionScope<int, TSearchSpace, TProblem, PopulationState<int>> scope)
        {
            Prepared();
            return scope.Resolve(new ProbeAlgorithm(1));
        }
    }

    [Fact]
    public async Task DisposingStreamEarly_PausesTheExperiment()
    {
        var run = CreateRun();

        await using (var stream = run.Stream().GetAsyncEnumerator(TestContext.Current.CancellationToken))
            (await stream.MoveNextAsync()).ShouldBeTrue();

        run.LifecycleState.ShouldBe(RunLifecycleState.Paused);
        (await run.CompleteAsync()).Length.ShouldBe(run.Trials.Length);
        run.LifecycleState.ShouldBe(RunLifecycleState.Completed);
    }

    [Fact]
    public async Task ACompletedExperiment_StreamsNothingAndReturnsItsFinalStatesAgain()
    {
        var run = CreateRun();
        var results = await run.CompleteAsync();

        (await run.Stream().ToListAsync(TestContext.Current.CancellationToken)).ShouldBeEmpty();
        var again = await run.CompleteAsync();
        var tasks = run.StartTrials();

        again.ShouldBe(results);
        (await Task.WhenAll(tasks)).ShouldBe(results);
        run.LifecycleState.ShouldBe(RunLifecycleState.Completed);
    }

    // The trials receive the token passed to CreateRun itself, so only the caller can cancel what they observe.
    [Fact]
    public async Task TrialsReceiveTheTokenPassedToCreateRun()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var received = new List<CancellationToken>();
        var run = new TokenRecordingAlgorithm(received.Add).Repeat(2).CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: cancellation.Token);

        _ = await run.Stream().ToListAsync(TestContext.Current.CancellationToken);

        received.ShouldBe([cancellation.Token, cancellation.Token]);
        cancellation.IsCancellationRequested.ShouldBeFalse();
    }

    // Records the token it runs with and yields one state.
    private sealed record TokenRecordingAlgorithm(Action<CancellationToken> Record) : Algorithm<TokenRecordingAlgorithm, int, PopulationState<int>>
    {
        protected override IAlgorithmExecutor<PopulationState<int>> CreateExecutor<TSearchSpace, TProblem>(ResolutionScope<int, TSearchSpace, TProblem, PopulationState<int>> scope) =>
            new Executor(Record);

        private sealed class Executor(Action<CancellationToken> record) : AlgorithmExecutor<PopulationState<int>>
        {
            public override async IAsyncEnumerable<PopulationState<int>> RunStreamingAsync(IRandomNumberGenerator random, PopulationState<int>? initialState = null, [EnumeratorCancellation] CancellationToken ct = default)
            {
                record(ct);
                await Task.CompletedTask;
                yield return ExperimentTestSupport.CreateState(1);
            }
        }
    }

    private static Experiment<int, AdditiveStepAlgorithm, PopulationState<int>> CreateExperiment() =>
        new AdditiveStepAlgorithm(1).Repeat(2);

    private static ExperimentRun<int, DummySearchSpace<int>, IProblem<int, DummySearchSpace<int>>, PopulationState<int>, AdditiveStepAlgorithm> CreateRun(CancellationToken? cancellationToken = null) =>
        CreateExperiment().CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: cancellationToken ?? TestContext.Current.CancellationToken);
}
