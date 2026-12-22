using HEAL.HeuristicLib.Encodings.IntegerVectors;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Tests.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Genotypes.Vectors;

public sealed class RealVectorTests
{
    // Clamp to [0, 1], leaving NaN and in-range values unchanged.
    [Theory]
    [InlineData(double.NegativeInfinity, 0.0)]
    [InlineData(Boundaries.JustBelowZero, 0.0)]
    [InlineData(0.0, 0.0)]
    [InlineData(Boundaries.JustAboveZero, Boundaries.JustAboveZero)]
    [InlineData(0.5, 0.5)]
    [InlineData(Boundaries.JustBelowOne, Boundaries.JustBelowOne)]
    [InlineData(1.0, 1.0)]
    [InlineData(Boundaries.JustAboveOne, 1.0)]
    [InlineData(double.PositiveInfinity, 1.0)]
    [InlineData(double.NaN, double.NaN)]
    public void Clamp_FollowsValuePartition(double value, double expected)
    {
        RealVector input = [0.5, value];

        var result = input.Clamp(0, 1);

        result.ShouldBe(RealVector.Create(0.5, expected));
        RealVector.ClampAt(value, 0, 1, 1).ShouldBe(expected);
        if (value is >= 0.0 and <= 1.0 || double.IsNaN(value))
            result.ShouldBeSameAs(input);
        else
            result.ShouldNotBeSameAs(input);
    }

    // From code: null bounds are unbounded; NaN bounds never compare; scalar or matching bounds broadcast, others throw.
    [Theory]
    [InlineData(null, null, 2.0)]
    [InlineData(0.0, null, 2.0)]
    [InlineData(null, 1.0, 1.0)]
    [InlineData(double.NaN, 3.0, 2.0)]
    [InlineData(0.0, double.NaN, 2.0)]
    [InlineData(double.NegativeInfinity, double.PositiveInfinity, 2.0)]
    [InlineData(double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity, double.NegativeInfinity, double.NegativeInfinity)]
    public void Clamp_FollowsOptionalBoundsPartition(double? lower, double? upper, double expected)
    {
        RealVector? min = lower is double lo ? RealVector.Create(lo) : null;
        RealVector? max = upper is double hi ? RealVector.Create(hi) : null;
        var input = RealVector.Create(2.0);
        input.Clamp(min, max).ShouldBe(RealVector.Create(expected));
        RealVector.ClampAt(2.0, min, max, 0).ShouldBe(expected);
    }

    // From ValidateBounds: null/scalar bounds accept any nonnegative scalar dimension; vectors must contain it; lower <= upper.
    [Theory]
    [InlineData(null, null, 0, false)]
    [InlineData(null, null, -1, true)]
    [InlineData(1, 1, 3, false)]
    [InlineData(3, 3, 0, false)]
    [InlineData(3, 3, 2, false)]
    [InlineData(3, 1, 3, true)]
    [InlineData(1, 3, 3, true)]
    [InlineData(0, 1, 0, true)]
    [InlineData(1, 0, 0, true)]
    public void ClampAt_FollowsBoundIndexPartition(int? minLength, int? maxLength, int dimension, bool throws)
    {
        var min = minLength is int lo ? RealVector.Repeat(0, lo) : null;
        var max = maxLength is int hi ? RealVector.Repeat(1, hi) : null;
        if (throws)
            Should.Throw<ArgumentOutOfRangeException>(() => RealVector.ClampAt(0.5, min, max, dimension));
        else
            RealVector.ClampAt(0.5, min, max, dimension).ShouldBe(0.5);
    }

    // From ValidateBounds: one-sided and two-sided bounds must broadcast to the input length.
    [Theory]
    [InlineData(2, null)]
    [InlineData(null, 2)]
    [InlineData(2, 1)]
    [InlineData(1, 2)]
    public void Clamp_FollowsBoundLengthPartition(int? minLength, int? maxLength)
    {
        var input = RealVector.Repeat(0.5, 3);
        var min = minLength is int lo ? RealVector.Repeat(0, lo) : null;
        var max = maxLength is int hi ? RealVector.Repeat(1, hi) : null;
        Should.Throw<ArgumentException>(() => input.Clamp(min, max));
        Should.Throw<ArgumentException>(() => input.ClampAt(min, max, 0));
    }

    // From ValidateBounds: equal bounds are valid, lower > upper throws in ClampAt.
    [Theory]
    [InlineData(Boundaries.JustBelowOne, Boundaries.JustBelowOne)]
    [InlineData(1.0, 1.0)]
    [InlineData(Boundaries.JustAboveOne, 0.0)]
    public void ClampAt_FollowsBoundOrderPartition(double lower, double expected)
    {
        if (lower > 1.0)
            Should.Throw<ArgumentException>(() => RealVector.ClampAt(0.5, lower, 1.0, 0));
        else
            RealVector.ClampAt(0.5, lower, 1.0, 0).ShouldBe(expected);
    }

    [Fact]
    public void Clamp_FollowsPerDimensionBounds()
    {
        var input = RealVector.Create(-1.0, 2.0, 10.0);
        var min = RealVector.Create(0.0, 1.0, 2.0);
        var max = RealVector.Create(5.0, 3.0, 8.0);
        input.Clamp(min, max).ShouldBe(RealVector.Create(0.0, 2.0, 8.0));
        for (var i = 0; i < input.Count; i++)
            input.ClampAt(min, max, i).ShouldBe(new[] { 0.0, 2.0, 8.0 }[i]);
    }

    // For length two, -1 and 2 are the first invalid indices.
    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    public void AtMethods_RejectOutOfRangeDimensions(int dimension)
    {
        var input = RealVector.Create(1, 2);

        Should.Throw<ArgumentOutOfRangeException>(() => input.ClampAt(0, 10, dimension));
        Should.Throw<ArgumentOutOfRangeException>(() => input.FloorAt(dimension));
        Should.Throw<ArgumentOutOfRangeException>(() => input.CeilAt(dimension));
        Should.Throw<ArgumentOutOfRangeException>(() => input.RoundAt(dimension));
        Should.Throw<ArgumentOutOfRangeException>(() => input.TruncateAt(dimension));
        Should.Throw<ArgumentOutOfRangeException>(() => input.FloorToIntegerAt(0, 10, dimension));
        Should.Throw<ArgumentOutOfRangeException>(() => input.CeilToIntegerAt(0, 10, dimension));
        Should.Throw<ArgumentOutOfRangeException>(() => input.RoundToIntegerAt(0, 10, dimension));
    }

    [Fact]
    public void All_ReturnsWhetherEveryElementMatchesAndStopsAtFirstFailure()
    {
        var vector = RealVector.Create(1.0, 2.0, -1.0, 4.0);
        var visited = 0;

        var result = vector.All(value =>
        {
            visited++;
            return value >= 0;
        });

        result.ShouldBeFalse();
        visited.ShouldBe(3);
    }

    [Fact]
    public void All_EmptyVector_ReturnsTrue()
    {
        RealVector.Create().All(static _ => false).ShouldBeTrue();
    }

    [Fact]
    public void CreateUniform_CollapsesEqualAndReversedBoundsPerCoordinate()
    {
        var random = new SequenceRandomNumberGenerator(0.5);

        RealVector low = RealVector.Create(10, 20, 30);
        RealVector high = RealVector.Create(10, 15, 32);

        var result = RealVector.CreateUniform(3, low, high, random);

        result.ShouldBe(RealVector.Create(10, 20, 31));
    }

    [Fact]
    public void Contains_UsesElementEquality()
    {
        RealVector v = RealVector.Create(1.0, 2.0, 3.0);

        v.Contains(2.0).ShouldBeTrue();
        v.Contains(4.0).ShouldBeFalse();
    }

    // Addition broadcasts a scalar on either side, including against an empty vector.
    [Theory]
    [InlineData(new double[0], new[] { 2.0 }, new double[0])]
    [InlineData(new[] { 2.0 }, new double[0], new double[0])]
    [InlineData(new[] { 2.0 }, new[] { 10.0 }, new[] { 12.0 })]
    [InlineData(new[] { 2.0 }, new[] { 10.0, 20.0 }, new[] { 12.0, 22.0 })]
    [InlineData(new[] { 10.0, 20.0 }, new[] { 2.0 }, new[] { 12.0, 22.0 })]
    public void Add_BroadcastsScalars(double[] left, double[] right, double[] expected)
    {
        (RealVector.Create(left) + RealVector.Create(right)).ToArray().ShouldBe(expected);
    }

    [Fact]
    public void Add_IncompatibleLengths_Throws()
    {
        Should.Throw<ArgumentException>(() => RealVector.Add([1, 2], [10, 20, 30]));
    }

    [Fact]
    public void ArithmeticOperators_ApplyElementwise()
    {
        RealVector a = [10, -9];
        RealVector b = [2, 4];

        (a + b).ToArray().ShouldBe([12, -5]);
        (a - b).ToArray().ShouldBe([8, -13]);
        (a * b).ToArray().ShouldBe([20, -36]);
        (a / b).ToArray().ShouldBe([5, -2.25]);
    }

    // A single element broadcasts on either side and keeps its place as the left or the right operand.
    [Fact]
    public void ArithmeticOperators_BroadcastASingleElementOnEitherSide()
    {
        RealVector single = [8];
        RealVector vector = [2, -4];

        (single - vector).ToArray().ShouldBe([6, 12]);
        (vector - single).ToArray().ShouldBe([-6, -12]);
        (single * vector).ToArray().ShouldBe([16, -32]);
        (vector * single).ToArray().ShouldBe([16, -32]);
        (single / vector).ToArray().ShouldBe([4, -2]);
        (vector / single).ToArray().ShouldBe([0.25, -0.5]);
    }

    [Fact]
    public void Multiply_MatrixAndVector_SumsEachRowTimesTheVector()
    {
        var matrix = new RealMatrix(new double[,] { { 1, 2, 3 }, { 4, 5, 6 } });

        (matrix * new RealVector(1, 10, 100)).ShouldBe(new RealVector(321, 654));
        (new RealMatrix(new double[2, 0]) * new RealVector()).ShouldBe(new RealVector(0, 0));
    }

    // Unlike the elementwise operations, the product does not broadcast a vector with one element.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    public void Multiply_MatrixAndVectorOfAnotherLength_Throws(int length)
    {
        Should.Throw<ArgumentException>(() => RealVector.Multiply(new RealMatrix(new double[2, 3]), RealVector.Repeat(1, length)));
    }

    [Fact]
    public void Clamp_HandlesNullInRangeOneSidedAndReversedBounds()
    {
        var input = RealVector.Create(-1.0, 2.0, 10.0);

        RealVector.Clamp(input, null, null).ShouldBeSameAs(input);
        RealVector.Clamp(input, -1.0, 10.0).ShouldBeSameAs(input);
        RealVector.Clamp(input, 0.0, null).ToArray().ShouldBe([0.0, 2.0, 10.0]);
        RealVector.Clamp(input, null, 5.0).ToArray().ShouldBe([-1.0, 2.0, 5.0]);
        // Unlike ClampAt, Clamp applies the lower bound and then the upper bound even when they are reversed.
        RealVector.Clamp(input, 5.0, 2.0).ToArray().ShouldBe([2.0, 2.0, 2.0]);
    }

    [Fact]
    public void Clamp_EmptyInput_AcceptsEmptyAndScalarBounds()
    {
        var input = RealVector.Create();

        var result = RealVector.Clamp(input, RealVector.Create(), 1.0);

        result.ShouldBeSameAs(input);
    }

    [Fact]
    public void Clamp_NonEmptyInput_RejectsEmptyBound()
    {
        var input = RealVector.Create(1.0, 2.0);

        Should.Throw<ArgumentException>(() => RealVector.Clamp(input, RealVector.Create(), 3.0));
    }

    // Truncation moves toward zero up to the next integer; integers, infinities and NaN stay unchanged.
    [Theory]
    [InlineData(2.7, 2.0)]
    [InlineData(-2.7, -2.0)]
    [InlineData(Boundaries.JustBelowOne, 0.0)]
    [InlineData(1.0, 1.0)]
    [InlineData(-1.0, -1.0)]
    [InlineData(double.PositiveInfinity, double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity, double.NegativeInfinity)]
    [InlineData(double.NaN, double.NaN)]
    public void Truncate_CutsOffTheDecimals(double value, double expected)
    {
        RealVector input = [0.0, value];

        input.Truncate().ToArray().ShouldBe([0.0, expected]);
        input.TruncateAt(1).ShouldBe(expected);
    }

    // At 0.5, rounding away from zero gives 1 while rounding to even gives 0.
    [Theory]
    [InlineData(0, 1, 2, 1)]
    [InlineData(1, -2, -1, -2)]
    [InlineData(2, 0, 1, 1)]
    public void AtMethods_RoundTheSelectedElement(int index, int floor, int ceiling, int rounded)
    {
        RealVector input = [1.2, -1.5, 0.5];

        input.FloorAt(index).ShouldBe(floor);
        input.CeilAt(index).ShouldBe(ceiling);
        input.RoundAt(index).ShouldBe(rounded);
        input.FloorToIntegerAt(-2, 2, index).ShouldBe(floor);
        input.CeilToIntegerAt(-2, 2, index).ShouldBe(ceiling);
        input.RoundToIntegerAt(-2, 2, index).ShouldBe(rounded);
    }

    [Fact]
    public void Rounding_AppliesToEveryElement()
    {
        RealVector input = [1.2, -1.5, 0.5];

        input.Floor().ToArray().ShouldBe([1.0, -2.0, 0.0]);
        input.Ceil().ToArray().ShouldBe([2.0, -1.0, 1.0]);
        input.Round().ToArray().ShouldBe([1.0, -2.0, 1.0]);
    }

    [Fact]
    public void RoundToIntegerVector_InstanceMethod_ConvertsWithBounds()
    {
        RealVector input = RealVector.Create(1.6, -2.8, 0.2);
        IntegerVector min = -2;
        IntegerVector max = 2;

        var result = input.RoundToIntegerVector(min, max);

        result.ToArray().ShouldBe(new[] { 2, -2, 0 });
    }

    // Clamp to [-1, 1]. Floor and ceiling tolerate deviations of 1e-12 from an integer.
    // Rounding breaks ties away from zero. NaN maps to zero before clamping.
    public static TheoryData<double, int, int, int> IntegerConversions => new()
    {
        { double.NegativeInfinity, -1, -1, -1 },
        { Math.BitDecrement(-1.0), -1, -1, -1 },
        { -1.0, -1, -1, -1 },
        { Math.BitIncrement(-1.0), -1, -1, -1 },
        { Math.BitDecrement(-0.5), -1, 0, -1 },
        { -0.5, -1, 0, -1 },
        { Math.BitIncrement(-0.5), -1, 0, 0 },
        { Math.BitDecrement(-1e-12), -1, 0, 0 },
        { -1e-12, 0, 0, 0 },
        { 0.0, 0, 0, 0 },
        { 1e-12, 0, 0, 0 },
        { Math.BitIncrement(1e-12), 0, 1, 0 },
        { Math.BitDecrement(0.5), 0, 1, 0 },
        { 0.5, 0, 1, 1 },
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
        RealVector.FloorToInteger(value, -1, 1).ShouldBe(floor);
        RealVector.CeilToInteger(value, -1, 1).ShouldBe(ceiling);
        RealVector.RoundToInteger(value, -1, 1).ShouldBe(rounded);
    }

    // When zero is outside the bounds, NaN maps to the nearer endpoint.
    [Theory]
    [InlineData(1, 2, 1)]
    [InlineData(-2, -1, -1)]
    public void ScalarToIntegerConversions_ClampNaNReplacement(int minimum, int maximum, int expected)
    {
        RealVector.FloorToInteger(double.NaN, minimum, maximum).ShouldBe(expected);
        RealVector.CeilToInteger(double.NaN, minimum, maximum).ShouldBe(expected);
        RealVector.RoundToInteger(double.NaN, minimum, maximum).ShouldBe(expected);
    }

    [Fact]
    public void RoundToIntegerAt_UsesDimensionBounds()
    {
        IntegerVector min = IntegerVector.Create(-2, -1, -5);
        IntegerVector max = IntegerVector.Create(2, 3, 0);

        RealVector.RoundToIntegerAt(1.6, min, max, 0).ShouldBe(2);
        RealVector.RoundToIntegerAt(-2.8, min, max, 1).ShouldBe(-1);
        RealVector.RoundToIntegerAt(0.2, min, max, 2).ShouldBe(0);
    }

    [Fact]
    public void FloorAndCeilToIntegerAt_UseDimensionBounds()
    {
        IntegerVector min = IntegerVector.Create(0, 10, 100);
        IntegerVector max = IntegerVector.Create(10, 20, 110);

        RealVector.FloorToIntegerAt(1.9, min, max, 0).ShouldBe(1);
        RealVector.FloorToIntegerAt(17.6, min, max, 1).ShouldBe(17);
        RealVector.FloorToIntegerAt(108.4, min, max, 2).ShouldBe(108);

        RealVector.CeilToIntegerAt(1.9, min, max, 0).ShouldBe(2);
        RealVector.CeilToIntegerAt(17.6, min, max, 1).ShouldBe(18);
        RealVector.CeilToIntegerAt(108.4, min, max, 2).ShouldBe(109);
    }

    [Fact]
    public void RoundToIntegerVector_UsesPerDimensionBounds()
    {
        RealVector input = RealVector.Create(3.1, 17.6, 108.4);
        IntegerVector min = IntegerVector.Create(0, 10, 100);
        IntegerVector max = IntegerVector.Create(10, 20, 110);

        var rounded = RealVector.RoundToIntegerVector(input, min, max);

        rounded.ToArray().ShouldBe(new[] { 3, 18, 108 });
    }

    // Each shape compares less, equal and greater elements, in that order.
    [Theory]
    [InlineData(new double[] { 1, 3, 5 }, new double[] { 2, 3, 4 })]
    [InlineData(new double[] { 3 }, new double[] { 4, 3, 2 })]
    [InlineData(new double[] { 2, 3, 4 }, new double[] { 3 })]
    public void ComparisonOperators_RespectOrderAndEquality(double[] left, double[] right)
    {
        var a = RealVector.Create(left);
        var b = RealVector.Create(right);

        (a > b).ToArray().ShouldBe([false, false, true]);
        (a < b).ToArray().ShouldBe([true, false, false]);
        (a >= b).ToArray().ShouldBe([false, true, true]);
        (a <= b).ToArray().ShouldBe([true, true, false]);
    }

    [Fact]
    public void ComparisonOperators_IncompatibleLengths_Throw()
    {
        RealVector a = RealVector.Create(1.0, 2.0);
        RealVector b = RealVector.Create(1.0, 2.0, 3.0);

        Should.Throw<ArgumentException>(() => a > b);
        Should.Throw<ArgumentException>(() => a < b);
        Should.Throw<ArgumentException>(() => a >= b);
        Should.Throw<ArgumentException>(() => a <= b);
    }

    [Fact]
    public void Repeat_CreatesVectorWithRepeatedValue()
    {
        var result = RealVector.Repeat(2.5, 4);

        result.ToArray().ShouldBe(new[] { 2.5, 2.5, 2.5, 2.5 });
    }

    [Fact]
    public void Dot_ComputesDotProduct()
    {
        RealVector a = RealVector.Create(1.0, 2.0, 3.0);
        RealVector b = RealVector.Create(4.0, 5.0, 6.0);

        a.Dot(b).ShouldBe(32.0, 1e-12);
    }

    [Fact]
    public void Norm_ComputesEuclideanNorm()
    {
        RealVector v = RealVector.Create(3.0, 4.0);

        v.Norm().ShouldBe(5.0, 1e-12);
    }

    [Fact]
    public void Angle_ComputesAngleBetweenVectors()
    {
        RealVector x = RealVector.Create(1.0, 0.0);
        RealVector y = RealVector.Create(0.0, 1.0);

        x.Angle(y).ShouldBe(Math.PI / 2.0, 1e-12);
    }

    // exponent: the squares overflow at 1000 and underflow at -1070, while the length is representable
    [Theory]
    [InlineData(1000)]
    [InlineData(-1070)]
    public void Norm_RescalesWhenSquaresLeaveTheDoubleRange(int exponent)
    {
        RealVector v = [Math.ScaleB(3.0, exponent), Math.ScaleB(4.0, exponent)];

        v.Norm().ShouldBe(Math.ScaleB(5.0, exponent));
    }

    [Fact]
    public void Norm_KeepsZeroAndNonfiniteLengths()
    {
        RealVector zero = [0.0, 0.0];
        RealVector infinite = [double.NegativeInfinity, 1.0];
        RealVector undefined = [double.PositiveInfinity, double.NaN];

        zero.Norm().ShouldBe(0.0);
        infinite.Norm().ShouldBe(double.PositiveInfinity);
        undefined.Norm().ShouldBe(double.NaN);
    }

    // magnitude: the squared lengths overflow at MaxValue and underflow at Epsilon
    [Theory]
    [InlineData(double.MaxValue)]
    [InlineData(double.Epsilon)]
    public void Angle_RescalesWhenLengthsLeaveTheNormalRange(double magnitude)
    {
        RealVector axis = [magnitude, 0.0];
        RealVector opposite = [-magnitude, 0.0];
        RealVector diagonal = [magnitude, magnitude];

        axis.Angle(opposite).ShouldBe(Math.PI);
        axis.Angle(diagonal).ShouldBe(Math.PI / 4.0, 1e-15);
    }

    [Fact]
    public void Angle_RescalesASubnormalLengthEvenWhenTheLengthProductIsNormal()
    {
        // The diagonal's length rounds to Epsilon, so the normal product with MaxValue would report parallel vectors.
        RealVector diagonal = [double.Epsilon, double.Epsilon];
        RealVector axis = [double.MaxValue, 0.0];

        diagonal.Angle(axis).ShouldBe(Math.PI / 4.0, 1e-15);
    }

    [Fact]
    public void Angle_IsUndefinedForZeroAndInfiniteVectors()
    {
        RealVector axis = [1.0, 0.0];
        RealVector zero = [0.0, 0.0];
        RealVector infinite = [double.PositiveInfinity, 0.0];

        zero.Angle(axis).ShouldBe(double.NaN);
        infinite.Angle(axis).ShouldBe(double.NaN);
    }

    [Fact]
    public void AsIntegerVector_RoundsElements()
    {
        RealVector v = RealVector.Create(1.2, 1.5, 2.6, -1.5);

        var result = v.AsIntegerVector();

        result.ToArray().ShouldBe(new[] { 1, 2, 3, -2 });
    }

    [Fact]
    public void CreateNormal_BroadcastsScalarMeanAndStandardDeviation()
    {
        // The polar draws give zero and sqrt(2 ln 4) standard deviations.
        var random = new SequenceRandomNumberGenerator(0.5, 0.75, 0.75, 0.5);

        var result = RealVector.CreateNormal(2, 10.0, 2.0, random);

        result.Count.ShouldBe(2);
        result[0].ShouldBe(10.0);
        result[1].ShouldBe(10.0 + 2 * Math.Sqrt(2 * Math.Log(4)), 1e-12);
    }

    [Fact]
    public void Sqrt_ReturnsElementwiseSquareRootsIncludingNaNForNegativeInputs()
    {
        RealVector.Sqrt([0.0, -1.0, 4.0]).ToArray().ShouldBe([0.0, double.NaN, 2.0]);
    }

    [Fact]
    public void Log_ReturnsElementwiseNaturalLogarithmsIncludingNonpositiveInputs()
    {
        var result = RealVector.Log([-1.0, 0.0, 1.0, Math.E]);

        result[0].ShouldBe(double.NaN);
        result[1].ShouldBe(double.NegativeInfinity);
        result[2].ShouldBe(0.0);
        result[3].ShouldBe(1.0, 1e-12);
    }

    [Fact]
    public void Sin_ReturnsElementwiseSine()
    {
        RealVector input = RealVector.Create(0.0, Math.PI / 2.0, Math.PI);

        var result = RealVector.Sin(input);

        result[0].ShouldBe(0.0, 1e-12);
        result[1].ShouldBe(1.0, 1e-12);
        result[2].ShouldBe(0.0, 1e-12);
    }
}
