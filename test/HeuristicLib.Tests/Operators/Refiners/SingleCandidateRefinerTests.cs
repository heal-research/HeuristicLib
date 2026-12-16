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

    // Empty, singleton and two-item batches use the stream for each position in either execution mode.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Refine_UsesTheStreamForEachBatchPosition(int count)
    {
        int[] candidates = [10, 20];
        var random = RandomNumberGenerator.Create(42);
        var expected = Enumerable.Range(0, count).Select(i => candidates[i] + random.Fork(i).NextInt(0, 1000)).ToArray();
        var sequential = new RandomOffsetRefiner();
        var concurrent = sequential with { MaxDegreeOfParallelism = 2 };

        sequential.Refine(candidates[..count], RandomNumberGenerator.Create(42), DummySearchSpace<int>.Instance).ShouldBe(expected);
        concurrent.Refine(candidates[..count], RandomNumberGenerator.Create(42), DummySearchSpace<int>.Instance).ShouldBe(expected);
    }

    private sealed record RandomOffsetRefiner : SingleCandidateRefiner<int, DummySearchSpace<int>>
    {
        public override int RefineCandidate(int candidate, IRandomNumberGenerator random, DummySearchSpace<int> searchSpace) =>
            candidate + random.NextInt(0, 1000);
    }
}
