using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Composition.Operators;

public class RepeatingEvaluatorTests
{
    [Fact]
    public void Aggregator_DefaultsToMean()
    {
        var evaluator = new RepeatingEvaluator<int>(new CandidateEvaluator(), 3);

        evaluator.Aggregator.ShouldBe(ObjectiveVectorAggregation.Mean);
    }

    [Fact]
    public void Evaluate_PerformsConfiguredTotalNumberOfRepetitions()
    {
        var problem = CreateProblem();
        var observed = new CandidateEvaluator();
        var evaluator = observed.AsRepeated(3);

        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken);
        scope.Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>>(evaluator.Counting(observed, out var counter), problem)
            .Evaluate([1], RandomNumberGenerator.Create(1));

        scope.Results.Result(counter).CurrentCount.ShouldBe(3);
    }

    [Fact]
    public void Evaluate_AggregatesRepeatedObjectiveVectorsByCandidate()
    {
        var problem = CreateProblem();
        var evaluator = new RandomEvaluator().AsRepeated(5);
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>>(evaluator, problem);

        var actual = executor.Evaluate([1, 2], RandomNumberGenerator.Create(42));
        var rootRandom = RandomNumberGenerator.Create(42);
        var repeated = Enumerable.Range(0, 5)
            .Select(repetition => Enumerable.Range(0, 2)
                .Select(candidate => new ObjectiveVector(rootRandom.Fork(repetition).Fork(candidate).NextDouble()))
                .ToArray())
            .ToArray();
        var expected = Enumerable.Range(0, 2)
            .Select(candidateIndex => ObjectiveVectorAggregation.Mean.Aggregate(repeated.Select(values => values[candidateIndex]).ToArray(), problem.Objective))
            .ToArray();

        actual.ShouldBe(expected);
    }

    // Fewer results than candidates are an answer of EvaluateWithinLimit only. Elsewhere they are a mistake of the evaluator.
    [Fact]
    public void OnlyEvaluateWithinLimit_AcceptsAnEvaluatorThatLeavesACandidateOut()
    {
        var executor = Resolve(new FirstCandidateEvaluator().AsRepeated(2));

        executor.EvaluateWithinLimit([1, 2], RandomNumberGenerator.Create(1)).ShouldBe([1.0]);
        Should.Throw<Exception>(() => executor.Evaluate([1, 2], RandomNumberGenerator.Create(1)));
    }

    [Fact]
    public void Evaluate_IsIndependentOfConfiguredConcurrency()
    {
        var problem = CreateProblem();
        var sequential = new RandomEvaluator().AsRepeated(32);
        var concurrent = sequential with { MaxDegreeOfParallelism = 4 };

        var sequentialResult = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>>(sequential, problem)
            .Evaluate([1, 2], RandomNumberGenerator.Create(42));
        var concurrentResult = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>>(concurrent, problem)
            .Evaluate([1, 2], RandomNumberGenerator.Create(42));

        concurrentResult.ShouldBe(sequentialResult);
    }

    // The first candidate's aggregation cancels the run, so the second candidate is not aggregated.
    [Fact]
    public void Evaluate_StopsAggregatingOnceCanceled()
    {
        using var cancellation = new CancellationTokenSource();
        var aggregator = new CancelingAggregator(cancellation);
        var executor = ResolutionScope.Create(cancellation.Token)
            .Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>>(new CandidateEvaluator().AsRepeated(2, aggregator), CreateProblem());

        Should.Throw<OperationCanceledException>(() => executor.Evaluate([1, 2], RandomNumberGenerator.Create(42)))
            .CancellationToken.ShouldBe(cancellation.Token);
        aggregator.Calls.ShouldBe(1);
    }

    // Rejected class: zero and below. One is the smallest valid count.
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Resolution_RejectsNonPositiveRepetitions(int repetitions)
    {
        var constructed = new RepeatingEvaluator<int>(new CandidateEvaluator(), repetitions);
        var reconfigured = new RepeatingEvaluator<int>(new CandidateEvaluator(), 1) with
        {
            Repetitions = repetitions
        };

        constructed.Repetitions.ShouldBe(repetitions);
        reconfigured.Repetitions.ShouldBe(repetitions);
        Should.Throw<InvalidOperationException>(() => Resolve(constructed));
        Should.Throw<InvalidOperationException>(() => Resolve(reconfigured));
    }

    private static IEvaluationExecutor<int> Resolve(IOperator<Evaluation, int> evaluator) =>
        ResolutionScope.Create().Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>>(evaluator, CreateProblem());

    private static FuncProblem<int, DummySearchSpace<int>> CreateProblem() =>
        FuncProblem.Create(static (int candidate) => candidate, DummySearchSpace<int>.Instance, SingleObjective.Minimize);

    private sealed record CandidateEvaluator : SingleCandidateEvaluator<int, DummySearchSpace<int>>
    {
        public override ObjectiveVector EvaluateCandidate(int candidate, IRandomNumberGenerator random, DummySearchSpace<int> searchSpace) =>
            new(candidate);
    }

    private sealed record FirstCandidateEvaluator : StatelessEvaluator<int>
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<int> candidates, IRandomNumberGenerator random)
        {
            return [candidates[0]];
        }
    }

    private sealed record RandomEvaluator : SingleCandidateEvaluator<int, DummySearchSpace<int>>
    {
        public override ObjectiveVector EvaluateCandidate(int candidate, IRandomNumberGenerator random, DummySearchSpace<int> searchSpace) =>
            new(random.NextDouble());
    }

    private sealed class CancelingAggregator(CancellationTokenSource cancellation) : IObjectiveVectorAggregator
    {
        public int Calls { get; private set; }

        public bool RequiresTotalOrder => false;

        public ObjectiveVector Aggregate(IReadOnlyList<ObjectiveVector> objectiveVectors, ObjectiveDirections objectiveDirections)
        {
            Calls++;
            cancellation.Cancel();
            return objectiveVectors[0];
        }
    }
}
