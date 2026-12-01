using HEAL.HeuristicLib.Encodings.BoolVectors;

namespace HEAL.HeuristicLib.Tests.Genotypes.Vectors;

public sealed class BoolVectorTests
{
    [Fact]
    public void And_WithScalarAndEmptyVector_ReturnsEmpty()
    {
        BoolVector scalar = true;
        var empty = BoolVector.Create();

        (scalar & empty).ShouldBeEmpty();
        (empty & scalar).ShouldBeEmpty();
    }

    [Theory]
    [InlineData(false, false, false, true)]
    [InlineData(false, true, false, false)]
    [InlineData(true, false, false, false)]
    [InlineData(true, true, true, false)]
    public void And_MatchesTruthTable(bool left, bool right, bool expectedFirst, bool expectedSecond)
    {
        BoolVector leftVector = [left, !left];
        BoolVector rightVector = [right, !right];
        bool[] expected = [expectedFirst, expectedSecond];

        BoolVector.And(leftVector, rightVector).ToArray().ShouldBe(expected);
        (leftVector & rightVector).ToArray().ShouldBe(expected);
    }

    [Theory]
    [InlineData(false, false, false, true)]
    [InlineData(false, true, true, true)]
    [InlineData(true, false, true, true)]
    [InlineData(true, true, true, false)]
    public void Or_MatchesTruthTable(bool left, bool right, bool expectedFirst, bool expectedSecond)
    {
        BoolVector leftVector = [left, !left];
        BoolVector rightVector = [right, !right];
        bool[] expected = [expectedFirst, expectedSecond];

        BoolVector.Or(leftVector, rightVector).ToArray().ShouldBe(expected);
        (leftVector | rightVector).ToArray().ShouldBe(expected);
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, true, true)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    public void Xor_MatchesTruthTable(bool left, bool right, bool expectedValue)
    {
        BoolVector leftVector = [left, !left, true, false];
        BoolVector rightVector = [right, !right, false, false];
        bool[] expected = [expectedValue, expectedValue, true, false];

        BoolVector.Xor(leftVector, rightVector).ToArray().ShouldBe(expected);
        (leftVector ^ rightVector).ToArray().ShouldBe(expected);
    }

    [Fact]
    public void Not_ComputesElementwiseNegation()
    {
        BoolVector vector = [true, false, true];
        bool[] expected = [false, true, false];

        BoolVector.Not(vector).ToArray().ShouldBe(expected);
        (!vector).ToArray().ShouldBe(expected);
    }

    [Fact]
    public void And_BroadcastsScalarOnEitherSide()
    {
        BoolVector vector = [true, false, true];

        BoolVector.And(true, vector).ToArray().ShouldBe(new[] { true, false, true });
        BoolVector.And(vector, false).ToArray().ShouldBe(new[] { false, false, false });
    }

    [Fact]
    public void Or_BroadcastsScalarOnEitherSide()
    {
        BoolVector vector = [true, false, true];

        BoolVector.Or(false, vector).ToArray().ShouldBe(new[] { true, false, true });
        BoolVector.Or(vector, true).ToArray().ShouldBe(new[] { true, true, true });
    }

    [Fact]
    public void Xor_BroadcastsScalarOnEitherSide()
    {
        BoolVector vector = [true, false, true];

        BoolVector.Xor(true, vector).ToArray().ShouldBe(new[] { false, true, false });
        BoolVector.Xor(vector, false).ToArray().ShouldBe(new[] { true, false, true });
    }

    [Fact]
    public void And_IncompatibleLengths_ThrowsArgumentException()
    {
        BoolVector a = new BoolVector(true, false);
        BoolVector b = new BoolVector(true, false, true);

        Should.Throw<ArgumentException>(() => BoolVector.And(a, b));
    }

    [Fact]
    public void Or_IncompatibleLengths_ThrowsArgumentException()
    {
        BoolVector a = new BoolVector(true, false);
        BoolVector b = new BoolVector(true, false, true);

        Should.Throw<ArgumentException>(() => BoolVector.Or(a, b));
    }

    [Fact]
    public void Xor_IncompatibleLengths_ThrowsArgumentException()
    {
        BoolVector a = new BoolVector(true, false);
        BoolVector b = new BoolVector(true, false, true);

        Should.Throw<ArgumentException>(() => BoolVector.Xor(a, b));
    }

    // Empty, all false, mixed and all true distinguish the summary operations.
    [Theory]
    [InlineData(new bool[0], true, false, 0)]
    [InlineData(new[] { false, false }, false, false, 0)]
    [InlineData(new[] { true, false, true }, false, true, 2)]
    [InlineData(new[] { true, true }, true, true, 2)]
    public void Summaries_FollowTheElementDistribution(bool[] values, bool all, bool any, int trueCount)
    {
        var vector = new BoolVector(values);

        vector.All().ShouldBe(all);
        vector.Any().ShouldBe(any);
        vector.TrueCount().ShouldBe(trueCount);
    }
}
