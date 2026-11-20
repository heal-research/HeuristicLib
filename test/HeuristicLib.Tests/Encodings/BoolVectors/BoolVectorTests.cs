using HEAL.HeuristicLib.Encodings.BoolVectors;
using HEAL.HeuristicLib.Encodings.Vectors;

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
    public void BroadcastLength_ScalarAndEmptyVector_ReturnsZero()
    {
        BoolVector scalar = true;
        var empty = BoolVector.Create();

        Vector.BroadcastLength(scalar, empty).ShouldBe(0);
        Vector.BroadcastLength(empty, scalar).ShouldBe(0);
        (scalar & empty).ShouldBeEmpty();
        (empty & scalar).ShouldBeEmpty();
    }

    [Fact]
    public void And_SameLength_ComputesElementwiseAnd()
    {
        BoolVector a = new BoolVector(true, true, false, false);
        BoolVector b = new BoolVector(true, false, true, false);

        var result = BoolVector.And(a, b);

        result.ToArray().ShouldBe(new[] { true, false, false, false });
    }

    [Fact]
    public void Or_SameLength_ComputesElementwiseOr()
    {
        BoolVector a = new BoolVector(true, true, false, false);
        BoolVector b = new BoolVector(true, false, true, false);

        var result = BoolVector.Or(a, b);

        result.ToArray().ShouldBe(new[] { true, true, true, false });
    }

    [Fact]
    public void Xor_SameLength_ComputesElementwiseXor()
    {
        BoolVector a = new BoolVector(true, true, false, false);
        BoolVector b = new BoolVector(true, false, true, false);

        var result = BoolVector.Xor(a, b);

        result.ToArray().ShouldBe(new[] { false, true, true, false });
    }

    [Fact]
    public void Not_ComputesElementwiseNegation()
    {
        BoolVector a = new BoolVector(true, false, true);

        var result = BoolVector.Not(a);

        result.ToArray().ShouldBe(new[] { false, true, false });
    }

    [Fact]
    public void And_BroadcastsScalarLeft()
    {
        BoolVector scalar = true;
        BoolVector vector = new BoolVector(true, false, true);

        var result = BoolVector.And(scalar, vector);

        result.ToArray().ShouldBe(new[] { true, false, true });
    }

    [Fact]
    public void And_BroadcastsScalarRight()
    {
        BoolVector vector = new BoolVector(true, false, true);
        BoolVector scalar = false;

        var result = BoolVector.And(vector, scalar);

        result.ToArray().ShouldBe(new[] { false, false, false });
    }

    [Fact]
    public void Or_BroadcastsScalarLeft()
    {
        BoolVector scalar = false;
        BoolVector vector = new BoolVector(true, false, true);

        var result = BoolVector.Or(scalar, vector);

        result.ToArray().ShouldBe(new[] { true, false, true });
    }

    [Fact]
    public void Or_BroadcastsScalarRight()
    {
        BoolVector vector = new BoolVector(true, false, true);
        BoolVector scalar = true;

        var result = BoolVector.Or(vector, scalar);

        result.ToArray().ShouldBe(new[] { true, true, true });
    }

    [Fact]
    public void Xor_BroadcastsScalarLeft()
    {
        BoolVector scalar = true;
        BoolVector vector = new BoolVector(true, false, true);

        var result = BoolVector.Xor(scalar, vector);

        result.ToArray().ShouldBe(new[] { false, true, false });
    }

    [Fact]
    public void Xor_BroadcastsScalarRight()
    {
        BoolVector vector = new BoolVector(true, false, true);
        BoolVector scalar = false;

        var result = BoolVector.Xor(vector, scalar);

        result.ToArray().ShouldBe(new[] { true, false, true });
    }

    [Fact]
    public void LogicalOperators_DelegateToMethods()
    {
        BoolVector a = new BoolVector(true, true, false, false);
        BoolVector b = new BoolVector(true, false, true, false);

        (a & b).ToArray().ShouldBe(new[] { true, false, false, false });
        (a | b).ToArray().ShouldBe(new[] { true, true, true, false });
        (a ^ b).ToArray().ShouldBe(new[] { false, true, true, false });
        (!a).ToArray().ShouldBe(new[] { false, false, true, true });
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
