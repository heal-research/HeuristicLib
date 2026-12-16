using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Operators.Crossovers;

/// <summary>
/// Pins the batching contract of the single-candidate authoring base. Batching is a configuration decision rather than
/// an override, so the same parent groups must produce the same offspring for every degree of parallelism.
/// </summary>
public class SingleCandidateCrossoverTests
{
    [Fact]
    public void MaxDegreeOfParallelism_DefaultsToOne()
    {
        new RandomBlendCrossover().MaxDegreeOfParallelism.ShouldBe(1);
    }

    // Empty, singleton and two-item batches use the stream for each position in either execution mode.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Cross_UsesTheStreamForEachBatchPosition(int count)
    {
        Parents<int>[] parents = [new(10, 20), new(30, 40)];
        var random = RandomNumberGenerator.Create(42);
        var expected = Enumerable.Range(0, count).Select(i => random.Fork(i).NextDouble() < 0.5 ? parents[i].Parent1 : parents[i].Parent2).ToArray();
        var sequential = new RandomBlendCrossover();
        var concurrent = sequential with { MaxDegreeOfParallelism = 2 };

        sequential.Cross(parents[..count], RandomNumberGenerator.Create(42), DummySearchSpace<int>.Instance).ShouldBe(expected);
        concurrent.Cross(parents[..count], RandomNumberGenerator.Create(42), DummySearchSpace<int>.Instance).ShouldBe(expected);
    }

    private sealed record RandomBlendCrossover : SingleCandidateCrossover<int, DummySearchSpace<int>>
    {
        public override int CrossParents(Parents<int> parents, IRandomNumberGenerator random, DummySearchSpace<int> searchSpace) =>
            random.NextDouble() < 0.5 ? parents.Parent1 : parents.Parent2;
    }
}
