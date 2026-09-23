using HEAL.HeuristicLib.Encodings.BoolVectors;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Operators.BoolVectors;

public class SinglePositionBitFlipMutatorTests
{
    [Theory]
    [InlineData(0.0, 0)]
    [InlineData(0.5, 2)]
    [InlineData(0.99, 3)]
    public void Mutate_FlipsExactlyTheSelectedBit(double draw, int position)
    {
        BoolVector parent = [false, true, false, true];
        var result = SinglePositionBitFlipMutator.Mutate(parent, new SequenceRandomNumberGenerator(draw));

        for (var i = 0; i < parent.Count; i++)
            result[i].ShouldBe(i == position ? !parent[i] : parent[i]);
        parent.ShouldBe(new BoolVector(false, true, false, true));
    }

    [Fact]
    public void Mutate_EmptyDoesNotDrawRandomness() =>
        SinglePositionBitFlipMutator.Mutate([], new SequenceRandomNumberGenerator()).Count.ShouldBe(0);

    [Fact]
    public void Contract_PreservesLengthButNotCardinality()
    {
        var mutator = new SinglePositionBitFlipMutator();
        mutator.Ensures(new BoolVectorLength(4)).ShouldBe(true);
        mutator.Ensures(new BoolVectorCardinality(2)).ShouldBe(false);
    }
}
