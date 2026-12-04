using HEAL.HeuristicLib.Encodings.BoolVectors;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Operators.BoolVectors;

public class BitFlipMutatorTests
{
    [Theory]
    [InlineData(0.0, 0)]
    [InlineData(0.5, 2)]
    [InlineData(0.99, 3)]
    public void Mutate_CountOfOneFlipsExactlyTheSelectedBit(double draw, int position)
    {
        BoolVector parent = [false, true, false, true];
        var result = BitFlipMutator.Mutate(parent, new SequenceRandomNumberGenerator(draw), positions: 1);

        for (var i = 0; i < parent.Count; i++)
            result[i].ShouldBe(i == position ? !parent[i] : parent[i]);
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

    [Theory]
    [InlineData(0.0, false)]
    [InlineData(1.0, true)]
    public void Mutate_FractionsZeroAndOneFlipNoneOrAllWithoutRandomness(double positions, bool expected)
    {
        BitFlipMutator.Mutate([false, false], new SequenceRandomNumberGenerator(), positions)
            .ShouldBe(new BoolVector(expected, expected));
    }

    [Theory]
    [InlineData(-0.1, false)]
    [InlineData(double.NaN, false)]
    [InlineData(1.1, true)]
    [InlineData(double.PositiveInfinity, true)]
    public void Mutate_InterpretsFractionsOutsideTheUnitIntervalAsNeverOrAlways(double positions, bool flipped)
    {
        BitFlipMutator.Mutate([false, false], new SequenceRandomNumberGenerator(), positions).ShouldBe(new BoolVector(flipped, flipped));
        BitFlipMutator.Mutate([false, false], new SequenceRandomNumberGenerator(), positions: -1).ShouldBe(new BoolVector(false, false));
    }

    [Fact]
    public void Mutate_DefaultFlipsEachBitWithOneOverTheLength()
    {
        new BitFlipMutator().Positions.ShouldBeNull();
        BitFlipMutator.Mutate([false, false, false, false], new SequenceRandomNumberGenerator(0, 0.249, 0.25, 0.99))
            .ShouldBe(new BoolVector(true, true, false, false));
    }

    [Fact]
    public void Mutate_EmptyDoesNotDrawRandomness()
    {
        BitFlipMutator.Mutate([], new SequenceRandomNumberGenerator(), positions: 1).Count.ShouldBe(0);
        BitFlipMutator.Mutate([], new SequenceRandomNumberGenerator()).Count.ShouldBe(0);
    }

    [Fact]
    public void Contract_PreservesLengthButNotCardinality()
    {
        var mutator = new BitFlipMutator();
        mutator.Ensures(new BoolVectorLength(4)).ShouldBe(true);
        mutator.Ensures(new BoolVectorCardinality(2)).ShouldBe(false);
    }
}
