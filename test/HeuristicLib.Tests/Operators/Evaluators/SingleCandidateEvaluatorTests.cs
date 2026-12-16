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

    [Theory]
    [InlineData(-2, false)]
    [InlineData(-1, true)]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void MaxDegreeOfParallelism_AcceptsOnlyMinusOneOrPositiveValues(int degree, bool valid)
    {
        var evaluator = new RandomEvaluator { MaxDegreeOfParallelism = degree };
        var result = SearchConfigurationValidation.Validate(evaluator, DummySearchSpace<int>.Instance);

        result.IsValid.ShouldBe(valid);
        if (valid)
            return;

        var diagnostic = result.Diagnostics.ShouldHaveSingleItem();
        diagnostic.Path.ShouldBe("MaxDegreeOfParallelism");
        diagnostic.Message.ShouldBe($"must be positive or -1, but is {degree}");
    }

    // Empty, singleton and two-item batches use the stream for each position in either execution mode.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Evaluate_UsesTheStreamForEachBatchPosition(int count)
    {
        int[] candidates = [10, 20];
        var random = RandomNumberGenerator.Create(42);
        var expected = Enumerable.Range(0, count).Select(i => new ObjectiveVector(random.Fork(i).NextInt(0, 1000))).ToArray();
        var sequential = new RandomEvaluator();
        var concurrent = sequential with { MaxDegreeOfParallelism = 2 };

        sequential.Evaluate(candidates[..count], RandomNumberGenerator.Create(42), DummySearchSpace<int>.Instance).ShouldBe(expected);
        concurrent.Evaluate(candidates[..count], RandomNumberGenerator.Create(42), DummySearchSpace<int>.Instance).ShouldBe(expected);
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
