using HEAL.HeuristicLib.Operators.Refiners;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Operators.Refiners;

public class SingleCandidateRefinerTests
{
    [Fact]
    public void MaxDegreeOfParallelism_DefaultsToOne()
    {
        new RandomOffsetRefiner().MaxDegreeOfParallelism.ShouldBe(1);
    }

    [Fact]
    public void Refine_WithConcurrentBatching_ProducesSequentialResults()
    {
        var candidates = Enumerable.Range(0, 64).ToArray();

        var sequential = new RandomOffsetRefiner().Refine(candidates, RandomNumberGenerator.Create(42), DummySearchSpace<int>.Instance);
        var concurrent = new RandomOffsetRefiner { MaxDegreeOfParallelism = 4 }
            .Refine(candidates, RandomNumberGenerator.Create(42), DummySearchSpace<int>.Instance);

        concurrent.ShouldBe(sequential);
    }

    [Fact]
    public void Refine_WithEmptyBatch_ReturnsEmptyResult()
    {
        var refiner = new RandomOffsetRefiner { MaxDegreeOfParallelism = -1 };

        refiner.Refine([], RandomNumberGenerator.Create(42), DummySearchSpace<int>.Instance).ShouldBeEmpty();
    }

    [Fact]
    public void Refine_CallsRefineCandidateOncePerCandidate()
    {
        var candidates = new[] { 10, 20, 30 };

        var refined = new RandomOffsetRefiner().Refine(candidates, RandomNumberGenerator.Create(42), DummySearchSpace<int>.Instance);

        refined.Count.ShouldBe(candidates.Length);
        refined.ShouldAllBe(candidate => candidate >= 10);
    }

    private sealed record RandomOffsetRefiner : SingleCandidateRefiner<int, DummySearchSpace<int>>
    {
        public override int RefineCandidate(int candidate, IRandomNumberGenerator random, DummySearchSpace<int> searchSpace) =>
            candidate + random.NextInt(0, 1000);
    }
}
