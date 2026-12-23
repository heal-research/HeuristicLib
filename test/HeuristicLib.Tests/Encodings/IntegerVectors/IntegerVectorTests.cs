using HEAL.HeuristicLib.Encodings.IntegerVectors;
using HEAL.HeuristicLib.Tests.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Genotypes.Vectors;

public sealed class IntegerVectorTests
{
    // For length two, -1 and 2 are the first invalid indices.
    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    public void AtMethods_RejectOutOfRangeDimensions(int dimension)
    {
        var input = IntegerVector.Create(1, 2);

        Should.Throw<ArgumentOutOfRangeException>(() => input.ClampAt(0, 10, dimension));
        Should.Throw<ArgumentOutOfRangeException>(() => input.ToRealAt(dimension));
    }

    [Fact]
    public void ToRealVector_ConvertsAllElementsToDouble()
    {
        IntegerVector input = IntegerVector.Create(1, -2, 3);

        var result = input.ToRealVector();

        result.ToArray().ShouldBe([1.0, -2.0, 3.0]);
        input.ToRealAt(0).ShouldBe(1.0);
        input.ToRealAt(1).ShouldBe(-2.0);
        input.ToRealAt(2).ShouldBe(3.0);
    }

    // Addition broadcasts a scalar on either side, including against an empty vector.
    [Theory]
    [InlineData(new int[0], new[] { 2 }, new int[0])]
    [InlineData(new[] { 2 }, new int[0], new int[0])]
    [InlineData(new[] { 2 }, new[] { 10 }, new[] { 12 })]
    [InlineData(new[] { 2 }, new[] { 10, 20 }, new[] { 12, 22 })]
    [InlineData(new[] { 10, 20 }, new[] { 2 }, new[] { 12, 22 })]
    public void Add_BroadcastsScalars(int[] left, int[] right, int[] expected)
    {
        (IntegerVector.Create(left) + IntegerVector.Create(right)).ToArray().ShouldBe(expected);
    }

    [Fact]
    public void Add_IncompatibleLengths_Throws()
    {
        Should.Throw<ArgumentException>(() => IntegerVector.Add([1, 2], [10, 20, 30]));
    }

    [Fact]
    public void ArithmeticOperators_ApplyElementwise()
    {
        IntegerVector a = [10, -9];
        IntegerVector b = [2, 4];

        (a + b).ToArray().ShouldBe([12, -5]);
        (a - b).ToArray().ShouldBe([8, -13]);
        (a * b).ToArray().ShouldBe([20, -36]);
        (a / b).ToArray().ShouldBe([5, -2]);
    }

    [Fact]
    public void Clamp_AppliesOnlyTheSuppliedScalarBounds()
    {
        var input = IntegerVector.Create(-1, 2, 10);

        IntegerVector.Clamp(input, 0, 5).ToArray().ShouldBe([0, 2, 5]);
        input.ToArray().ShouldBe([-1, 2, 10]);
        IntegerVector.Clamp(input, null, null).ShouldBeSameAs(input);
        IntegerVector.Clamp(input, -1, 10).ShouldBeSameAs(input);
        IntegerVector.Clamp(input, 0, null).ToArray().ShouldBe([0, 2, 10]);
        IntegerVector.Clamp(input, null, 5).ToArray().ShouldBe([-1, 2, 5]);
    }

    [Fact]
    public void Clamp_EmptyInput_AcceptsEmptyAndScalarBounds()
    {
        var input = IntegerVector.Create();

        var result = IntegerVector.Clamp(input, IntegerVector.Create(), 1);

        result.ShouldBeSameAs(input);
    }

    [Fact]
    public void Clamp_NonEmptyInput_RejectsEmptyBound()
    {
        var input = IntegerVector.Create(1, 2);

        Should.Throw<ArgumentException>(() => IntegerVector.Clamp(input, IntegerVector.Create(), 3));
    }

    [Fact]
    public void ClampAt_UsesDimensionBounds()
    {
        IntegerVector input = IntegerVector.Create(-1, 2, 10);
        IntegerVector min = IntegerVector.Create(0, 1, 2);
        IntegerVector max = IntegerVector.Create(5, 3, 8);

        input.ClampAt(min, max, 0).ShouldBe(0);
        input.ClampAt(min, max, 1).ShouldBe(2);
        input.ClampAt(min, max, 2).ShouldBe(8);
    }

    // Each shape compares less, equal and greater elements, in that order.
    [Theory]
    [InlineData(new[] { 1, 3, 5 }, new[] { 2, 3, 4 })]
    [InlineData(new[] { 3 }, new[] { 4, 3, 2 })]
    [InlineData(new[] { 2, 3, 4 }, new[] { 3 })]
    public void ComparisonOperators_RespectOrderAndEquality(int[] left, int[] right)
    {
        var a = IntegerVector.Create(left);
        var b = IntegerVector.Create(right);

        (a > b).ToArray().ShouldBe([false, false, true]);
        (a < b).ToArray().ShouldBe([true, false, false]);
        (a >= b).ToArray().ShouldBe([false, true, true]);
        (a <= b).ToArray().ShouldBe([true, true, false]);
    }

    [Fact]
    public void ComparisonOperators_IncompatibleLengths_ThrowArgumentException()
    {
        IntegerVector a = IntegerVector.Create(1, 2);
        IntegerVector b = IntegerVector.Create(1, 2, 3);

        Should.Throw<ArgumentException>(() => a > b);
        Should.Throw<ArgumentException>(() => a < b);
        Should.Throw<ArgumentException>(() => a >= b);
        Should.Throw<ArgumentException>(() => a <= b);
    }

    [Fact]
    public void CreateUniform_MapsUniformDrawsIntoScalarBounds()
    {
        var rng = new SequenceRandomNumberGenerator(0.9, 0.5, 0.1);

        IntegerVector low = 10;
        IntegerVector high = 12;

        var result = IntegerVector.CreateUniform(3, low, high, rng);

        result.ToArray().ShouldBe(new[] { 12, 11, 10 });
    }

    [Fact]
    public void CreateUniform_UsesElementwiseBounds()
    {
        var rng = new SequenceRandomNumberGenerator(0.9, 0.9, 0.9);

        IntegerVector low = IntegerVector.Create(10, 20, 30);
        IntegerVector high = IntegerVector.Create(12, 22, 32);

        var result = IntegerVector.CreateUniform(3, low, high, rng);

        result.ToArray().ShouldBe(new[] { 12, 22, 32 });
    }

    [Fact]
    public void CreateUniform_CollapsesEqualAndReversedBoundsPerCoordinate()
    {
        var rng = new SequenceRandomNumberGenerator(0.5);

        IntegerVector low = IntegerVector.Create(10, 20, 30);
        IntegerVector high = IntegerVector.Create(10, 15, 32);

        var result = IntegerVector.CreateUniform(3, low, high, rng);

        result.ToArray().ShouldBe(new[] { 10, 20, 31 });
    }

    // A non-scalar bound must match the requested length on either side.
    [Theory]
    [InlineData(new[] { 0, 1 }, new[] { 10 })]
    [InlineData(new[] { 0 }, new[] { 10, 11 })]
    public void CreateUniform_RejectsMismatchedBoundsBeforeDrawing(int[] low, int[] high)
    {
        Should.Throw<ArgumentException>(() => IntegerVector.CreateUniform(3, IntegerVector.Create(low), IntegerVector.Create(high), new SequenceRandomNumberGenerator()));
    }

    // Clamp to [-1, 1]. Floor and ceiling tolerate deviations of 1e-12 from an integer.
    // Rounding breaks ties to the nearest even number. NaN maps to zero before clamping.
    public static TheoryData<double, int, int, int> IntegerConversions => new()
    {
        { double.NegativeInfinity, -1, -1, -1 },
        { Math.BitDecrement(-1.0), -1, -1, -1 },
        { -1.0, -1, -1, -1 },
        { Math.BitIncrement(-1.0), -1, -1, -1 },
        { Math.BitDecrement(-0.5), -1, 0, -1 },
        { -0.5, -1, 0, 0 },
        { Math.BitIncrement(-0.5), -1, 0, 0 },
        { Math.BitDecrement(-1e-12), -1, 0, 0 },
        { -1e-12, 0, 0, 0 },
        { 0.0, 0, 0, 0 },
        { 1e-12, 0, 0, 0 },
        { Math.BitIncrement(1e-12), 0, 1, 0 },
        { Math.BitDecrement(0.5), 0, 1, 0 },
        { 0.5, 0, 1, 0 },
        { Math.BitIncrement(0.5), 0, 1, 1 },
        { Boundaries.JustBelowOne, 1, 1, 1 },
        { 1.0, 1, 1, 1 },
        { Boundaries.JustAboveOne, 1, 1, 1 },
        { double.PositiveInfinity, 1, 1, 1 },
        { double.NaN, 0, 0, 0 }
    };

    [Theory]
    [MemberData(nameof(IntegerConversions))]
    public void ScalarToIntegerConversions_ClampAndRound(double value, int floor, int ceiling, int rounded)
    {
        IntegerVector.FloorToInteger(value, -1, 1).ShouldBe(floor);
        IntegerVector.CeilToInteger(value, -1, 1).ShouldBe(ceiling);
        IntegerVector.RoundToInteger(value, -1, 1).ShouldBe(rounded);
    }

    // When zero is outside the bounds, NaN maps to the nearer endpoint.
    [Theory]
    [InlineData(1, 2, 1)]
    [InlineData(-2, -1, -1)]
    public void ScalarToIntegerConversions_ClampNaNReplacement(int minimum, int maximum, int expected)
    {
        IntegerVector.FloorToInteger(double.NaN, minimum, maximum).ShouldBe(expected);
        IntegerVector.CeilToInteger(double.NaN, minimum, maximum).ShouldBe(expected);
        IntegerVector.RoundToInteger(double.NaN, minimum, maximum).ShouldBe(expected);
    }
}
