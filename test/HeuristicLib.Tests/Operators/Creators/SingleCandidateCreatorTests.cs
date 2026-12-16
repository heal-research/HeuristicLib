using HEAL.HeuristicLib.Operators.Creators;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Operators.Creators;

/// <summary>
/// Pins the batching contract of the single-candidate authoring base. Batching is a configuration decision rather than
/// an override, so the same requested count must produce the same candidates for every degree of parallelism.
/// </summary>
public class SingleCandidateCreatorTests
{
    [Fact]
    public void MaxDegreeOfParallelism_DefaultsToOne()
    {
        new RandomValueCreator().MaxDegreeOfParallelism.ShouldBe(1);
    }

    // Empty, singleton and two-item batches use the stream for each position in either execution mode.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Create_UsesTheStreamForEachBatchPosition(int count)
    {
        var random = RandomNumberGenerator.Create(42);
        var expected = Enumerable.Range(0, count).Select(i => random.Fork(i).NextInt(0, 1000)).ToArray();
        var sequential = new RandomValueCreator();
        var concurrent = sequential with { MaxDegreeOfParallelism = 2 };

        sequential.Create(count, RandomNumberGenerator.Create(42), DummySearchSpace<int>.Instance).ShouldBe(expected);
        concurrent.Create(count, RandomNumberGenerator.Create(42), DummySearchSpace<int>.Instance).ShouldBe(expected);
    }

    private sealed record RandomValueCreator : SingleCandidateCreator<int, DummySearchSpace<int>>
    {
        public override int CreateCandidate(IRandomNumberGenerator random, DummySearchSpace<int> searchSpace) =>
            random.NextInt(0, 1000);
    }
}
