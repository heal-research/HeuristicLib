using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Composition.Algorithms;

public class PipelineAlgorithmTests
{
    [Fact]
    public void PipelineAlgorithm_SnapshotsAlgorithms()
    {
        var first = new AdditiveStepAlgorithm(1);
        var second = new AdditiveStepAlgorithm(2);
        var algorithms = new List<AdditiveStepAlgorithm> { first, second };
        var pipeline = new PipelineAlgorithm<int, PopulationState<int>>(algorithms);

        algorithms.Clear();

        pipeline.Algorithms.ShouldBe([first, second]);
    }

    [Fact]
    public void PipelineAlgorithm_ChecksCancellationBeforeCreatingAStageExecution()
    {
        var problem = MetaAlgorithmTestHelpers.CreateIntegerProblem();
        var evaluator = new CountingResolutionEvaluator();
        var algorithm = new CountingExecutionAlgorithm(1, evaluator);
        var pipeline = PipelineAlgorithm.Create(algorithm);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Should.Throw<OperationCanceledException>(() => pipeline.RunStreaming(problem, RandomNumberGenerator.Create(42), cancellationToken: cts.Token).ToList());

        algorithm.ExecutionCount.ShouldBe(0);
    }

    [Fact]
    public void PipelineAlgorithm_RunStreaming_PassesEachStageResultToNextStage()
    {
        var problem = MetaAlgorithmTestHelpers.CreateIntegerProblem();
        var pipeline = new AdditiveStepAlgorithm(1).Then(new AdditiveStepAlgorithm(10), new AdditiveStepAlgorithm(100));

        var states = pipeline
                     .RunStreaming(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken)
                     .ToList();

        states.Select(MetaAlgorithmTestHelpers.StateCandidate).ShouldBe([1, 11, 111]);
        states.Select(MetaAlgorithmTestHelpers.StateObjective).ShouldBe([1.0, 11.0, 111.0]);
    }

    [Fact]
    public void Then_OnAPipeline_AddsToItsList()
    {
        var first = new AdditiveStepAlgorithm(1);
        var second = new AdditiveStepAlgorithm(10);
        var third = new AdditiveStepAlgorithm(100);

        first.Then(second).Then(third).Algorithms.ShouldBe([first, second, third]);
        PipelineAlgorithm.Create(first.Then(second), third).Algorithms.Count.ShouldBe(2);
    }

    [Fact]
    public void PipelineAlgorithm_RunScopedAnalyzer_ObservesInnerStages()
    {
        var problem = MetaAlgorithmTestHelpers.CreateIntegerProblem();
        var evaluator = new ForwardingEvaluator();
        var pipeline = new AdditiveStepAlgorithm(1) { Evaluator = evaluator }.Then(new AdditiveStepAlgorithm(10) { Evaluator = evaluator }, new AdditiveStepAlgorithm(100) { Evaluator = evaluator });
        var analysis = new EvaluationCountAnalysis(evaluator);
        var run = pipeline.CreateRun(problem, RandomNumberGenerator.Create(0), [analysis], cancellationToken: TestContext.Current.CancellationToken);

        var states = run.Stream().ToList();

        states.Select(MetaAlgorithmTestHelpers.StateCandidate).ShouldBe([1, 11, 111]);
        analysis.AnalysisResult.Count.ShouldBe(3);
    }

    [Fact]
    public void PipelineAlgorithm_CreatesEachStageWithPrivateDependencies()
    {
        var problem = MetaAlgorithmTestHelpers.CreateIntegerProblem();
        var evaluator = new CountingResolutionEvaluator();
        var algorithm = new CountingExecutionAlgorithm(1, evaluator);
        var pipeline = algorithm.Then(algorithm);
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken);
        _ = scope.Resolve<int, DummySearchSpace<int>, IProblem<int, DummySearchSpace<int>>>(evaluator, problem);
        var pipelineExecutor = scope.Resolve<int, DummySearchSpace<int>, IProblem<int, DummySearchSpace<int>>, PopulationState<int>>(pipeline, problem);

        var states = pipelineExecutor.RunStreamingAsync(RandomNumberGenerator.Create(42), ct: TestContext.Current.CancellationToken).ToBlockingEnumerable(TestContext.Current.CancellationToken).ToList();

        states.Select(MetaAlgorithmTestHelpers.StateCandidate).ShouldBe([1, 2]);
        algorithm.ExecutionCount.ShouldBe(2);
        evaluator.ExecutionCount.ShouldBe(3);
    }

    private sealed record ForwardingEvaluator
        : StatelessEvaluator<int, DummySearchSpace<int>, IProblem<int, DummySearchSpace<int>>>
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<int> candidates, IRandomNumberGenerator random, DummySearchSpace<int> searchSpace, IProblem<int, DummySearchSpace<int>> problem)
        {
            return problem.Evaluate(candidates, random)
                .ToArray();
        }
    }

    // An analyzer of its own, built on Observing.
    private sealed class EvaluationCountAnalysis
        : ISubstitution
    {
        private readonly ISubstitution observing;

        public Result AnalysisResult { get; } = new();

        public EvaluationCountAnalysis(IOperator<Evaluation, int> evaluator)
        {
            observing = evaluator.Invocations.Observing(Record);
        }

        public IReadOnlyList<Substitution> Expand() => observing.Expand();

        public void Record(EvaluationObservation<int> observation) =>
            AnalysisResult.Count += observation.Candidates.Count;

        public sealed class Result
        {
            public int Count { get; set; }
        }
    }
}
