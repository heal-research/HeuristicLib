using HEAL.HeuristicLib.Operators.Evaluators;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Operators.Evaluators;

public class SingleCandidateEvaluatorTests
{
    [Fact]
    public void MaxDegreeOfParallelism_DefaultsToOne()
    {
        new RandomEvaluator().MaxDegreeOfParallelism.ShouldBe(1);
    }

    // Valid values are -1 and positive ones, as for ParallelOptions.MaxDegreeOfParallelism.
    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    public void AnInvalidMaxDegreeOfParallelism_FailsValidation(int maxDegreeOfParallelism)
    {
        var evaluator = new RandomEvaluator { MaxDegreeOfParallelism = maxDegreeOfParallelism };

        var diagnostic = SearchConfigurationValidation.Validate(evaluator, DummySearchSpace<int>.Instance).Diagnostics.ShouldHaveSingleItem();

        diagnostic.Path.ShouldBe("MaxDegreeOfParallelism");
        diagnostic.Message.ShouldBe($"must be positive or -1, but is {maxDegreeOfParallelism}");
        SearchConfigurationValidation.Validate(evaluator with { MaxDegreeOfParallelism = -1 }, DummySearchSpace<int>.Instance).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void Evaluate_WithConcurrentBatching_ProducesSequentialResults()
    {
        var candidates = Enumerable.Range(0, 64).ToArray();
        var sequential = new RandomEvaluator().Evaluate(candidates, RandomNumberGenerator.Create(42), DummySearchSpace<int>.Instance);
        var concurrent = new RandomEvaluator { MaxDegreeOfParallelism = 4 }
            .Evaluate(candidates, RandomNumberGenerator.Create(42), DummySearchSpace<int>.Instance);

        concurrent.ShouldBe(sequential);
    }

    [Fact]
    public void Evaluate_WithEmptyBatch_ReturnsEmptyResult()
    {
        new RandomEvaluator { MaxDegreeOfParallelism = -1 }
            .Evaluate([], RandomNumberGenerator.Create(42), DummySearchSpace<int>.Instance)
            .ShouldBeEmpty();
    }

    [Fact]
    public void Evaluate_CallsEvaluateCandidateOncePerCandidate()
    {
        var counter = new CountAccumulator();
        var evaluator = new CountingEvaluator(counter);

        evaluator.Evaluate([1, 2, 3], RandomNumberGenerator.Create(42), DummySearchSpace<int>.Instance);

        counter.CurrentCount.ShouldBe(3);
    }

    private sealed record RandomEvaluator : SingleCandidateEvaluator<int, DummySearchSpace<int>>
    {
        public override ObjectiveVector EvaluateCandidate(int candidate, IRandomNumberGenerator random, DummySearchSpace<int> searchSpace) =>
            new(random.NextInt(0, 1000));
    }

    private sealed record CountingEvaluator(CountAccumulator Counter) : SingleCandidateEvaluator<int, DummySearchSpace<int>>
    {
        public override ObjectiveVector EvaluateCandidate(int candidate, IRandomNumberGenerator random, DummySearchSpace<int> searchSpace)
        {
            Counter.IncrementBy(1);
            return new(candidate);
        }
    }
}
