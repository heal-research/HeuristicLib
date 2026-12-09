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
        var run = algorithm.Repeat(2).CreateRun(problem, RandomNumberGenerator.Create(42));

        run.Trials.Select(trial => (trial.ProblemPosition, trial.ParameterCandidateIndex, trial.Repetition)).ShouldBe([(0, 0, 0), (0, 0, 1)]);
        run.Trials.ShouldAllBe(trial => ReferenceEquals(trial.Algorithm, algorithm) && ReferenceEquals(trial.Problem, problem));
    }

    [Fact]
    public async Task AStreamThatIsNeverRead_LeavesTheExperimentAndItsTrialsReady()
    {
        var run = CreateRun();

        _ = run.Stream(ExecutionConcurrency.Concurrent(2), cancellationToken: TestContext.Current.CancellationToken);

        run.LifecycleState.ShouldBe(RunLifecycleState.Ready);
        run.Trials.ShouldAllBe(trial => trial.Run.LifecycleState == RunLifecycleState.Ready);
        (await run.CompleteAsync(cancellationToken: TestContext.Current.CancellationToken)).Length.ShouldBe(run.Trials.Length);
        run.LifecycleState.ShouldBe(RunLifecycleState.Completed);
    }

    [Fact]
    public void CombinedExecution_CreatesExecutionsBeforeEnumeration()
    {
        var evaluator = new CountingResolutionEvaluator();
        var algorithm = new CountingExecutionAlgorithm(1, evaluator);
        var experiment = algorithm.Repeat(2);
        var run = experiment.CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42));

        algorithm.ExecutionCount.ShouldBe(0);
        evaluator.ExecutionCount.ShouldBe(0);

        _ = run.Stream(cancellationToken: TestContext.Current.CancellationToken);

        algorithm.ExecutionCount.ShouldBe(2);
        evaluator.ExecutionCount.ShouldBe(2);
    }

    [Fact]
    public async Task StartTrials_StartsAndConsumesTheExperimentRun()
    {
        var run = CreateRun();

        var tasks = run.StartTrials(cancellationToken: TestContext.Current.CancellationToken);

        run.LifecycleState.ShouldNotBe(RunLifecycleState.Ready);
        Should.Throw<InvalidOperationException>(() => run.StartTrials(cancellationToken: TestContext.Current.CancellationToken));
        await Task.WhenAll(tasks);
        run.Trials.ShouldAllBe(trial => trial.Run.LifecycleState == RunLifecycleState.Completed);
    }

    [Fact]
    public void IndividualExecution_PreventsCombinedExecutionButLeavesOtherTrialsAvailable()
    {
        var run = CreateRun();

        _ = run.Trials[0].Run.Complete(cancellationToken: TestContext.Current.CancellationToken);

        run.LifecycleState.ShouldBe(RunLifecycleState.Ready);
        Should.Throw<InvalidOperationException>(() => run.Stream(cancellationToken: TestContext.Current.CancellationToken));
        _ = run.Trials[1].Run.Complete(cancellationToken: TestContext.Current.CancellationToken);
    }

    [Fact]
    public void CombinedExecution_WithCancelledToken_ConsumesRun()
    {
        var run = CreateRun();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        Should.Throw<OperationCanceledException>(() => run.Stream(cancellationToken: cancellation.Token));

        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
        Should.Throw<InvalidOperationException>(() => run.Stream(cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task CompleteAsync_ReportsCompletedLifecycle()
    {
        var run = CreateRun();

        _ = await run.CompleteAsync(cancellationToken: TestContext.Current.CancellationToken);

        run.LifecycleState.ShouldBe(RunLifecycleState.Completed);
        run.Trials.ShouldAllBe(trial => trial.Run.LifecycleState == RunLifecycleState.Completed);
    }

    [Fact]
    public async Task LeavingTheStreamAfterCancelingItsToken_ReportsCanceledLifecycle()
    {
        var run = new ProbeAlgorithm(1, HoldAfterYieldMilliseconds: 1_000).Repeat(2).CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

        await foreach (var _ in run.Stream(cancellationToken: cancellation.Token))
        {
            await cancellation.CancelAsync();
            break;
        }

        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
    }

    [Fact]
    public void CancelingDuringPreparation_LeavesNoTrialRunning()
    {
        using var cancellation = new CancellationTokenSource();
        var run = new PreparationAlgorithm(cancellation.Cancel).Repeat(2).CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42));

        Should.Throw<OperationCanceledException>(() => run.Stream(cancellationToken: cancellation.Token));

        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
        run.Trials.Select(trial => trial.Run.LifecycleState).ShouldBe([RunLifecycleState.Canceled, RunLifecycleState.Ready]);
    }

    // The token passed to the stream reaches the trial before the experiment's own token linked to it. Here the trial's
    // callback holds back the experiment's token until the stream has ended.
    [Fact]
    public async Task CancelingTheStreamToken_CancelsTheExperimentAlsoWhenTheTrialHearsOfItFirst()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var released = new ManualResetEventSlim();
        var run = new HoldingAlgorithm(started, released).Repeat(1).CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42));
        using var cancellation = new CancellationTokenSource();
        var consuming = run.Stream(cancellationToken: cancellation.Token).ToListAsync(TestContext.Current.CancellationToken).AsTask();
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
        run.Trials.Single().Run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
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
    public async Task DisposingStreamEarly_ReportsStoppedLifecycle()
    {
        var run = CreateRun();

        await using (var stream = run.Stream(cancellationToken: TestContext.Current.CancellationToken)
            .GetAsyncEnumerator(TestContext.Current.CancellationToken))
            (await stream.MoveNextAsync()).ShouldBeTrue();

        run.LifecycleState.ShouldBe(RunLifecycleState.Stopped);
    }

    private static Experiment<int, AdditiveStepAlgorithm, PopulationState<int>> CreateExperiment() =>
        new AdditiveStepAlgorithm(1).Repeat(2);

    private static ExperimentRun<int, DummySearchSpace<int>, IProblem<int, DummySearchSpace<int>>, PopulationState<int>, AdditiveStepAlgorithm> CreateRun() =>
        CreateExperiment().CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42));
}
