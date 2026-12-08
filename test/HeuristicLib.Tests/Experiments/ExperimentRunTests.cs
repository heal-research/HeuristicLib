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
    public void CombinedExecution_PreparesEveryTrialBeforeEnumeration()
    {
        var run = CreateRun();

        run.LifecycleState.ShouldBe(RunLifecycleState.Ready);
        _ = run.Stream(ExecutionConcurrency.Concurrent(2), cancellationToken: TestContext.Current.CancellationToken);

        run.LifecycleState.ShouldBe(RunLifecycleState.Running);
        run.Trials.ShouldAllBe(trial => trial.Run.LifecycleState == RunLifecycleState.Running);
        Should.Throw<InvalidOperationException>(() => run.Trials[0].Run.Stream(cancellationToken: TestContext.Current.CancellationToken));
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
    public void StartTrials_StartsAndConsumesTheExperimentRun()
    {
        var run = CreateRun();

        _ = run.StartTrials(cancellationToken: TestContext.Current.CancellationToken);

        run.LifecycleState.ShouldNotBe(RunLifecycleState.Ready);
        run.Trials.ShouldAllBe(trial => trial.Run.LifecycleState != RunLifecycleState.Ready);
        Should.Throw<InvalidOperationException>(() => run.StartTrials(cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public void IndividualExecution_PreventsCombinedExecutionButLeavesOtherTrialsAvailable()
    {
        var run = CreateRun();

        _ = run.Trials[0].Run.Stream(cancellationToken: TestContext.Current.CancellationToken);

        run.LifecycleState.ShouldBe(RunLifecycleState.Ready);
        Should.Throw<InvalidOperationException>(() => run.Stream(cancellationToken: TestContext.Current.CancellationToken));
        _ = run.Trials[1].Run.Stream(cancellationToken: TestContext.Current.CancellationToken);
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
