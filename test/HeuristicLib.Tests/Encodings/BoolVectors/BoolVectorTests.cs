using HEAL.HeuristicLib.Encodings.BoolVectors;

namespace HEAL.HeuristicLib.Tests.Genotypes.Vectors;

public sealed class BoolVectorTests
{

    [Fact]
    public void Constructor_FromEnumerable_CreatesVector()
    {
        var vector = new BoolVector(true, false, true);

        vector.Count.ShouldBe(3);
        vector.ToArray().ShouldBe(new[] { true, false, true });
    }

    [Fact]
    public void Constructor_FromScalar_CreatesSingleElementVector()
    {
        var vector = new BoolVector(true);

        vector.ShouldHaveSingleItem();
        vector[0].ShouldBeTrue();
    }

    [Fact]
    public void ImplicitConversion_FromScalar_CreatesSingleElementVector()
    {
        BoolVector vector = true;

        vector.ShouldHaveSingleItem();
        vector[0].ShouldBeTrue();
    }

    [Fact]
    public void Contains_ReturnsTrue_WhenValueExists()
    {
        var vector = new BoolVector(true, false, true);

        vector.Contains(true).ShouldBeTrue();
        vector.Contains(false).ShouldBeTrue();
    }

    [Fact]
    public void Contains_ReturnsFalse_WhenValueDoesNotExist()
    {
        var allTrue = new BoolVector(true, true, true);
        var allFalse = new BoolVector(false, false, false);

        allTrue.Contains(false).ShouldBeFalse();
        allFalse.Contains(true).ShouldBeFalse();
    }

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

    [Fact]
    public void All_ReturnsTrue_WhenAllElementsAreTrue()
    {
        var vector = new BoolVector(true, true, true);

        vector.All().ShouldBeTrue();
    }

    [Fact]
    public void All_ReturnsFalse_WhenAtLeastOneElementIsFalse()
    {
        var vector = new BoolVector(true, false, true);

        vector.All().ShouldBeFalse();
    }

    [Fact]
    public void Any_ReturnsTrue_WhenAtLeastOneElementIsTrue()
    {
        var vector = new BoolVector(false, true, false);

        vector.Any().ShouldBeTrue();
    }

    [Fact]
    public void Any_ReturnsFalse_WhenAllElementsAreFalse()
    {
        var vector = new BoolVector(false, false, false);

        vector.Any().ShouldBeFalse();
    }

    [Fact]
    public void TrueCount_ReturnsNumberOfTrueElements()
    {
        var vector = new BoolVector(true, false, true, true, false);

        vector.TrueCount().ShouldBe(3);
    }

    [Fact]
    public void ToString_FormatsValuesAsTrueAndFalse()
    {
        var vector = new BoolVector(true, false, true);

        vector.ToString().ShouldBe("[True, False, True]");
    }

    [Fact]
    public void All_OnEmptyVector_ReturnsTrue()
    {
        var vector = new BoolVector();

        vector.All().ShouldBeTrue();
    }

    [Fact]
    public void Any_OnEmptyVector_ReturnsFalse()
    {
        var vector = new BoolVector();

        vector.Any().ShouldBeFalse();
    }

    [Fact]
    public void TrueCount_OnEmptyVector_ReturnsZero()
    {
        var vector = new BoolVector();

        vector.TrueCount().ShouldBe(0);
    }

    [Fact]
    public void ImplicitConversion_FromArray_CreatesVectorWithValues()
    {
        BoolVector vector = BoolVector.Create(true, false, true);

        vector.Count.ShouldBe(3);
        vector.ToArray().ShouldBe(new[] { true, false, true });
    }
}
