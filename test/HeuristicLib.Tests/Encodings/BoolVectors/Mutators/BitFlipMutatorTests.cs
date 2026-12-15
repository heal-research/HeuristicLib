using HEAL.HeuristicLib.Encodings.BoolVectors;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Operators.BoolVectors;

// NextPositions owns the count and fraction rules; these cases check that each form of Positions reaches it.
public class BitFlipMutatorTests
{
    [Fact]
    public void Mutate_ACountFlipsExactlyTheSelectedBit()
    {
        BoolVector parent = [false, true, false, true];

        var result = BitFlipMutator.Mutate(parent, new SequenceRandomNumberGenerator(0.5), positions: 1);

        result.ShouldBe(new BoolVector(false, true, true, true));
        parent.ShouldBe(new BoolVector(false, true, false, true));
    }

    [Fact]
    public void Mutate_FractionFlipsEachBitIndependently()
    {
        BoolVector parent = [true, false, true, false, false, false, false, true, false];
        BitFlipMutator.Mutate(parent, new SequenceRandomNumberGenerator(0.3, 0.3, 0.1, 0.1, 0.3, 0.3, 0.3, 0.1, 0.3), positions: 0.2)
            .ShouldBe(new BoolVector(true, false, false, true, false, false, false, false, false));
        parent[2].ShouldBeTrue();
    }

    // The default rate is 1 / length. Only the first draw lies below it, so only the first bit may flip.
    [Theory]
    [InlineData(2, 0.5)]
    [InlineData(4, 0.25)]
    public void MutateCandidate_DefaultRateFallsWithCandidateLength(int length, double threshold)
    {
        var searchSpace = new BoolVectorSearchSpace(length);
        var parent = new BoolVector(new bool[length]);
        var draws = Enumerable.Repeat(threshold, length).ToArray();
        draws[0] = Math.BitDecrement(threshold);

        var mutant = new BitFlipMutator().MutateCandidate(parent, new SequenceRandomNumberGenerator(draws), searchSpace);

        mutant.Count.ShouldBe(length);
        mutant[0].ShouldBeTrue();
        mutant.TrueCount().ShouldBe(1);
    }

    [Fact]
    public void Contract_PreservesLengthButNotCardinality()
    {
        var mutator = new BitFlipMutator();
        mutator.Ensures(new BoolVectorLength(4)).ShouldBe(true);
        mutator.Ensures(new BoolVectorCardinality(2)).ShouldBe(false);
    }
}
