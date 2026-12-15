using HEAL.HeuristicLib.Encodings.IntegerVectors;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Encodings.Vectors;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Tests.TestSupport;

namespace HEAL.HeuristicLib.Tests.Genotypes.Vectors;

public sealed class RealVectorTests
{

    // From code: v < min -> min, v > max -> max, otherwise unchanged (including NaN); bounds broadcast or index per dimension.
    public static TheoryData<double, double, bool> ClampValues => new()
    {
        { double.NegativeInfinity, 0.0, true },
        { double.NegativeInfinity, 0.0, false },
        { Boundaries.JustBelowZero, 0.0, true },
        { Boundaries.JustBelowZero, 0.0, false },
        { 0.0, 0.0, true },
        { 0.0, 0.0, false },
        { Boundaries.JustAboveZero, Boundaries.JustAboveZero, true },
        { Boundaries.JustAboveZero, Boundaries.JustAboveZero, false },
        { 0.5, 0.5, true },
        { 0.5, 0.5, false },
        { Boundaries.JustBelowOne, Boundaries.JustBelowOne, true },
        { Boundaries.JustBelowOne, Boundaries.JustBelowOne, false },
        { 1.0, 1.0, true },
        { 1.0, 1.0, false },
        { Boundaries.JustAboveOne, 1.0, true },
        { Boundaries.JustAboveOne, 1.0, false },
        { double.PositiveInfinity, 1.0, true },
        { double.PositiveInfinity, 1.0, false },
        { double.NaN, double.NaN, true },
        { double.NaN, double.NaN, false }
    };

    [Theory]
    [MemberData(nameof(ClampValues))]
    public void Clamp_FollowsValuePartition(double value, double expected, bool scalar)
    {
        var min = scalar ? RealVector.Create(0.0) : RealVector.Repeat(0.0, 3);
        var max = scalar ? RealVector.Create(1.0) : RealVector.Repeat(1.0, 3);
        var input = RealVector.Repeat(value, 3);
        var result = RealVector.Clamp(input, min, max);
        result.ShouldBe(RealVector.Repeat(expected, 3));
        input.Clamp(min, max).ShouldBe(result);
        for (var dimension = 0; dimension < input.Count; dimension++)
        {
            RealVector.ClampAt(value, min, max, dimension).ShouldBe(expected);
            input.ClampAt(min, max, dimension).ShouldBe(expected);
        }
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

    // From code: dimensions in [0, Count) are valid; negative and Count throw ArgumentOutOfRangeException.
    [Theory]
    [InlineData("ClampAt", -1)]
    [InlineData("ClampAt", 0)]
    [InlineData("ClampAt", 2)]
    [InlineData("ClampAt", 3)]
    [InlineData("FloorAt", -1)]
    [InlineData("FloorAt", 0)]
    [InlineData("FloorAt", 2)]
    [InlineData("FloorAt", 3)]
    [InlineData("CeilAt", -1)]
    [InlineData("CeilAt", 0)]
    [InlineData("CeilAt", 2)]
    [InlineData("CeilAt", 3)]
    [InlineData("RoundAt", -1)]
    [InlineData("RoundAt", 0)]
    [InlineData("RoundAt", 2)]
    [InlineData("RoundAt", 3)]
    [InlineData("FloorToIntegerAt", -1)]
    [InlineData("FloorToIntegerAt", 0)]
    [InlineData("FloorToIntegerAt", 2)]
    [InlineData("FloorToIntegerAt", 3)]
    [InlineData("CeilToIntegerAt", -1)]
    [InlineData("CeilToIntegerAt", 0)]
    [InlineData("CeilToIntegerAt", 2)]
    [InlineData("CeilToIntegerAt", 3)]
    [InlineData("RoundToIntegerAt", -1)]
    [InlineData("RoundToIntegerAt", 0)]
    [InlineData("RoundToIntegerAt", 2)]
    [InlineData("RoundToIntegerAt", 3)]
    public void AtMethods_FollowIndexPartition(string method, int dimension)
    {
        var input = RealVector.Create(1, 2, 3);
        double Apply() => method switch
        {
            "ClampAt" => input.ClampAt(0, 10, dimension),
            "FloorAt" => input.FloorAt(dimension),
            "CeilAt" => input.CeilAt(dimension),
            "RoundAt" => input.RoundAt(dimension),
            "FloorToIntegerAt" => input.FloorToIntegerAt(0, 10, dimension),
            "CeilToIntegerAt" => input.CeilToIntegerAt(0, 10, dimension),
            "RoundToIntegerAt" => input.RoundToIntegerAt(0, 10, dimension),
            _ => throw new InvalidOperationException("Unknown method")
        };

        if (dimension is < 0 or >= 3)
            Should.Throw<ArgumentOutOfRangeException>(() => Apply());
        else
            Apply().ShouldBe(input[dimension]);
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
        var random = new StubRandomNumberGenerator([0.5]);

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

    [Fact]
    public void Add_SameLength_AddsElementwise()
    {
        RealVector a = RealVector.Create(1.0, 2.0, 3.0);
        RealVector b = RealVector.Create(10.0, 20.0, 30.0);

        var result = RealVector.Add(a, b);

        result.ToArray().ShouldBe(new[] { 11.0, 22.0, 33.0 });
    }

    [Fact]
    public void Add_BroadcastsScalarLeft()
    {
        RealVector scalar = 2.0;
        RealVector vector = RealVector.Create(10.0, 20.0, 30.0);

        var result = RealVector.Add(scalar, vector);

        result.ToArray().ShouldBe(new[] { 12.0, 22.0, 32.0 });
    }

    [Fact]
    public void Add_BroadcastsScalarRight()
    {
        RealVector vector = RealVector.Create(10.0, 20.0, 30.0);
        RealVector scalar = 2.0;

        var result = RealVector.Add(vector, scalar);

        result.ToArray().ShouldBe(new[] { 12.0, 22.0, 32.0 });
    }

    [Fact]
    public void Add_IncompatibleLengths_Throws()
    {
        RealVector a = RealVector.Create(1.0, 2.0);
        RealVector b = RealVector.Create(10.0, 20.0, 30.0);

        Should.Throw<ArgumentException>(() => RealVector.Add(a, b));
    }

    [Fact]
    public void Subtract_SameLength_SubtractsElementwise()
    {
        RealVector a = RealVector.Create(10.0, 20.0, 30.0);
        RealVector b = RealVector.Create(1.0, 2.0, 3.0);

        var result = RealVector.Subtract(a, b);

        result.ToArray().ShouldBe(new[] { 9.0, 18.0, 27.0 });
    }

    [Fact]
    public void Multiply_SameLength_MultipliesElementwise()
    {
        RealVector a = RealVector.Create(2.0, 3.0, 4.0);
        RealVector b = RealVector.Create(10.0, 20.0, 30.0);

        var result = RealVector.Multiply(a, b);

        result.ToArray().ShouldBe(new[] { 20.0, 60.0, 120.0 });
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
    public void Divide_SameLength_DividesElementwise()
    {
        RealVector a = RealVector.Create(10.0, 20.0, 30.0);
        RealVector b = RealVector.Create(2.0, 4.0, 5.0);

        var result = RealVector.Divide(a, b);

        result.ToArray().ShouldBe(new[] { 5.0, 5.0, 6.0 });
    }

    [Fact]
    public void Operators_DelegateToArithmeticMethods()
    {
        RealVector a = RealVector.Create(10.0, 20.0, 30.0);
        RealVector b = RealVector.Create(2.0, 4.0, 5.0);

        (a + b).ToArray().ShouldBe(new[] { 12.0, 24.0, 35.0 });
        (a - b).ToArray().ShouldBe(new[] { 8.0, 16.0, 25.0 });
        (a * b).ToArray().ShouldBe(new[] { 20.0, 80.0, 150.0 });
        (a / b).ToArray().ShouldBe(new[] { 5.0, 5.0, 6.0 });
    }

    [Fact]
    public void BroadcastLength_ScalarAndEmptyVector_ReturnsZero()
    {
        RealVector scalar = 1.0;
        var empty = RealVector.Create();

        Vector.BroadcastLength(scalar, empty).ShouldBe(0);
        Vector.BroadcastLength(empty, scalar).ShouldBe(0);
        (scalar + empty).ShouldBeEmpty();
        (empty + scalar).ShouldBeEmpty();
    }

    [Fact]
    public void Clamp_BothBoundsNull_ReturnsSameInstance()
    {
        RealVector input = RealVector.Create(1.0, 2.0, 3.0);

        var result = RealVector.Clamp(input, null, null);

        result.ShouldBeSameAs(input);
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

    [Theory]
    [InlineData("Floor", 0, 1.0, -2.0, 0.0)]
    [InlineData("Ceil", 1, 2.0, -1.0, 1.0)]
    [InlineData("Round", 2, 1.0, -2.0, 1.0)]
    public void Rounding_UsesTheSameRuleForTheVectorAndTheSelectedElement(
        string operation, int index, double first, double second, double third)
    {
        var input = RealVector.Create(1.2, -1.8, 0.5);

        var (vector, element) = operation switch
        {
            "Floor" => (input.Floor(), input.FloorAt(index)),
            "Ceil" => (input.Ceil(), input.CeilAt(index)),
            "Round" => (input.Round(), input.RoundAt(index)),
            _ => throw new ArgumentOutOfRangeException(nameof(operation)),
        };

        double[] expected = [first, second, third];
        vector.ToArray().ShouldBe(expected);
        element.ShouldBe(expected[index]);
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

    [Fact]
    public void ScalarToIntegerConversions_RespectBounds()
    {
        RealVector.RoundToInteger(1.6, -2, 2).ShouldBe(2);
        RealVector.FloorToInteger(1.6, -2, 2).ShouldBe(1);
        RealVector.CeilToInteger(-1.8, -2, 2).ShouldBe(-1);
    }

    [Theory]
    [InlineData(-10.0, 0)]
    [InlineData(0.0, 0)]
    [InlineData(0.1, 0)]
    [InlineData(1.9, 1)]
    [InlineData(2.0, 2)]
    [InlineData(3.9, 3)]
    [InlineData(4.0, 4)]
    [InlineData(10.0, 10)]
    [InlineData(99.0, 10)]
    public void FloorToInteger_ClampsAndFloorsWithinBounds(double value, int expected)
    {
        RealVector.FloorToInteger(value, 0, 10).ShouldBe(expected);
    }

    [Theory]
    [InlineData(-10.0, 0)]
    [InlineData(0.0, 0)]
    [InlineData(0.1, 1)]
    [InlineData(1.9, 2)]
    [InlineData(2.0, 2)]
    [InlineData(2.1, 3)]
    [InlineData(9.9, 10)]
    [InlineData(10.0, 10)]
    [InlineData(99.0, 10)]
    public void CeilToInteger_ClampsAndCeilsWithinBounds(double value, int expected)
    {
        RealVector.CeilToInteger(value, 0, 10).ShouldBe(expected);
    }

    [Theory]
    [InlineData(-10.0, 0)]
    [InlineData(0.0, 0)]
    [InlineData(0.49, 0)]
    [InlineData(0.5, 1)]
    [InlineData(1.49, 1)]
    [InlineData(1.5, 2)]
    [InlineData(9.49, 9)]
    [InlineData(9.5, 10)]
    [InlineData(10.0, 10)]
    [InlineData(99.0, 10)]
    [InlineData(double.NaN, 0)]
    [InlineData(double.PositiveInfinity, 10)]
    [InlineData(double.NegativeInfinity, 0)]
    public void RoundToInteger_ClampsAndRoundsWithinBounds(double value, int expected)
    {
        RealVector.RoundToInteger(value, 0, 10).ShouldBe(expected);
    }

    [Theory]
    [InlineData(-5, 10, 0)]
    [InlineData(5, 10, 5)]
    [InlineData(-10, -5, -5)]
    public void RoundToInteger_ClampsNaNReplacementToBounds(int minimum, int maximum, int expected)
    {
        RealVector.RoundToInteger(double.NaN, minimum, maximum).ShouldBe(expected);
    }

    [Fact]
    public void ScalarToIntegerConversions_TolerateBoundaryNoise()
    {
        RealVector.FloorToInteger(1.0 - 1e-13, -2, 2).ShouldBe(1);
        RealVector.CeilToInteger(1.0 + 1e-13, -2, 2).ShouldBe(1);
        RealVector.CeilToInteger(1.0 + 1e-10, -2, 2).ShouldBe(2);
        RealVector.FloorToInteger(1.0 - 1e-10, -2, 2).ShouldBe(0);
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

    [Fact]
    public void ComparisonOperators_SameLength_WorkElementwise()
    {
        RealVector a = RealVector.Create(1.0, 5.0, 3.0);
        RealVector b = RealVector.Create(2.0, 5.0, 1.0);

        (a > b).ToArray().ShouldBe(new[] { false, false, true });
        (a < b).ToArray().ShouldBe(new[] { true, false, false });
        (a >= b).ToArray().ShouldBe(new[] { false, true, true });
        (a <= b).ToArray().ShouldBe(new[] { true, true, false });
    }

    [Fact]
    public void ComparisonOperators_BroadcastScalar_WorkElementwise()
    {
        RealVector a = RealVector.Create(1.0, 5.0, 3.0);
        RealVector scalar = 3.0;

        (a > scalar).ToArray().ShouldBe(new[] { false, true, false });
        (a < scalar).ToArray().ShouldBe(new[] { true, false, false });
        (a >= scalar).ToArray().ShouldBe(new[] { false, true, true });
        (a <= scalar).ToArray().ShouldBe(new[] { true, false, true });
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

    [Fact]
    public void AsIntegerVector_RoundsElements()
    {
        RealVector v = RealVector.Create(1.2, 1.5, 2.6, -1.5);

        var result = v.AsIntegerVector();

        result.ToArray().ShouldBe(new[] { 1, 2, 3, -2 });
    }

    [Fact]
    public void CreateNormal_ReturnsVectorOfRequestedLength()
    {
        var rng = new StubRandomNumberGenerator(
            nextDoubleSequence: new[] { 0.5, 0.25, 0.6, 0.75, 0.7, 0.1 });

        RealVector mean = 0.0;
        RealVector std = 1.0;

        var result = RealVector.CreateNormal(3, mean, std, rng);

        result.Count.ShouldBe(3);
    }

    [Fact]
    public void CreateNormal_BroadcastsScalarMeanAndStd()
    {
        var rng = new StubRandomNumberGenerator(
            nextDoubleSequence: new[] { 0.5, 0.25, 0.6, 0.75 });

        RealVector mean = 10.0;
        RealVector std = 2.0;

        var result = RealVector.CreateNormal(2, mean, std, rng);

        result.Count.ShouldBe(2);
    }

    [Fact]
    public void CreateNormal_ThrowsAfter50InvalidAttempts_ForSingleDimension()
    {
        var invalid = Enumerable.Repeat(0.0, 50).ToArray();
        var rng = new StubRandomNumberGenerator(nextDoubleSequence: invalid);

        RealVector mean = 0.0;
        RealVector std = 1.0;

        Should.Throw<InvalidOperationException>(() => RealVector.CreateNormal(1, mean, std, rng));
    }

    [Fact]
    public void Sqrt_ReturnsElementwiseSquareRoot()
    {
        RealVector input = RealVector.Create(0.0, 1.0, 4.0, 9.0);

        var result = RealVector.Sqrt(input);

        result.ToArray().ShouldBe(new[] { 0.0, 1.0, 2.0, 3.0 });
    }

    [Fact]
    public void Sqrt_OfNegativeValue_ReturnsNaNForThatElement()
    {
        RealVector input = RealVector.Create(4.0, -1.0, 9.0);

        var result = RealVector.Sqrt(input).ToArray();

        result[0].ShouldBe(2.0);
        double.IsNaN(result[1]).ShouldBeTrue();
        result[2].ShouldBe(3.0);
    }

    [Fact]
    public void Log_ReturnsElementwiseNaturalLogarithm()
    {
        RealVector input = RealVector.Create(1.0, Math.E, Math.E * Math.E);

        var result = RealVector.Log(input);

        result[0].ShouldBe(0.0, 1e-12);
        result[1].ShouldBe(1.0, 1e-12);
        result[2].ShouldBe(2.0, 1e-12);
    }

    [Fact]
    public void Log_OfZeroAndNegativeValue_FollowsMathLogSemantics()
    {
        RealVector input = RealVector.Create(0.0, -1.0, 1.0);

        var result = RealVector.Log(input).ToArray();

        double.IsNegativeInfinity(result[0]).ShouldBeTrue();
        double.IsNaN(result[1]).ShouldBeTrue();
        result[2].ShouldBe(0.0, 1e-12);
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

    private sealed class StubRandomNumberGenerator : IRandomNumberGenerator
    {
        private readonly Queue<double> doubles;

        public StubRandomNumberGenerator(IEnumerable<double> nextDoubleSequence)
        {
            doubles = new Queue<double>(nextDoubleSequence);
        }

        public double NextDouble()
        {
            if (doubles.Count == 0)
            {
                throw new InvalidOperationException("No more test doubles available.");
            }

            return doubles.Dequeue();
        }

        public ulong NextUInt64() => throw new NotSupportedException();

        public IRandomNumberGenerator Fork(ulong forkKey) => throw new NotSupportedException();

        // Add the remaining interface members as needed for your codebase,
        // typically throwing NotSupportedException if the tests do not use them.
    }
}
