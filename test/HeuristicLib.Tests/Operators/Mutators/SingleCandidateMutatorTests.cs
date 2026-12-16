using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Operators.Mutators;

/// <summary>
/// Pins the batching contract of the single-candidate authoring base. Batching is a configuration decision rather than
/// an override, so the same parents must produce the same offspring for every degree of parallelism.
/// </summary>
public class SingleCandidateMutatorTests
{
    [Fact]
    public void MaxDegreeOfParallelism_DefaultsToOne()
    {
        new RandomOffsetMutator().MaxDegreeOfParallelism.ShouldBe(1);
    }

    // Empty, singleton and two-item batches use the stream for each position in either execution mode.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Mutate_UsesTheStreamForEachBatchPosition(int count)
    {
        int[] parents = [10, 20];
        var random = RandomNumberGenerator.Create(42);
        var expected = Enumerable.Range(0, count).Select(i => parents[i] + random.Fork(i).NextInt(0, 1000)).ToArray();
        var sequential = new RandomOffsetMutator();
        var concurrent = sequential with { MaxDegreeOfParallelism = 2 };

        sequential.Mutate(parents[..count], RandomNumberGenerator.Create(42), DummySearchSpace<int>.Instance).ShouldBe(expected);
        concurrent.Mutate(parents[..count], RandomNumberGenerator.Create(42), DummySearchSpace<int>.Instance).ShouldBe(expected);
    }

    private sealed record RandomOffsetMutator : SingleCandidateMutator<int, DummySearchSpace<int>>
    {
        public override int MutateCandidate(int parent, IRandomNumberGenerator random, DummySearchSpace<int> searchSpace) =>
            parent + random.NextInt(0, 1000);
    }
}
