using HEAL.HeuristicLib.Encodings.IntegerVectors;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Encodings.Vectors;

namespace HEAL.HeuristicLib.Tests.Genotypes.Vectors;

public sealed class IntegerVectorTests
{

    // From code: dimensions in [0, Count) are valid; negative and Count throw ArgumentOutOfRangeException.
    [Theory]
    [InlineData("ClampAt", -1)]
    [InlineData("ClampAt", 0)]
    [InlineData("ClampAt", 2)]
    [InlineData("ClampAt", 3)]
    [InlineData("ToRealAt", -1)]
    [InlineData("ToRealAt", 0)]
    [InlineData("ToRealAt", 2)]
    [InlineData("ToRealAt", 3)]
    public void AtMethods_FollowIndexPartition(string method, int dimension)
    {
        var input = IntegerVector.Create(1, 2, 3);
        double Apply() => method switch
        {
            "ClampAt" => input.ClampAt(0, 10, dimension),
            "ToRealAt" => input.ToRealAt(dimension),
            _ => throw new InvalidOperationException("Unknown method")
        };

        if (dimension is < 0 or >= 3)
            Should.Throw<ArgumentOutOfRangeException>(() => Apply());
        else
            Apply().ShouldBe(input[dimension]);
    }

    [Fact]
    public void ImplicitConversion_FromScalar_CreatesSingleElementVector()
    {
        IntegerVector v = 42;

        v.Count.ShouldBe(1);
        v[0].ShouldBe(42);
    }

    [Fact]
    public void ImplicitConversion_FromArray_CreatesVectorWithArrayValues()
    {
        IntegerVector v = IntegerVector.Create(1, 2, 3);

        v.Count.ShouldBe(3);
        v.ToArray().ShouldBe(new[] { 1, 2, 3 });
    }

    [Fact]
    public void ImplicitConversion_ToRealVector_ConvertsAllElementsToDouble()
    {
        IntegerVector input = IntegerVector.Create(1, -2, 3);

        RealVector result = input;

        result.ToArray().ShouldBe(new[] { 1.0, -2.0, 3.0 });
    }

    [Fact]
    public void ToRealVector_ConvertsAllElementsToDouble()
    {
        IntegerVector input = IntegerVector.Create(1, -2, 3);

        var result = input.ToRealVector();

        result.ToArray().ShouldBe(new[] { 1.0, -2.0, 3.0 });
    }

    [Fact]
    public void ToRealAt_ReturnsElementAsDouble()
    {
        IntegerVector input = IntegerVector.Create(1, -2, 3);

        input.ToRealAt(1).ShouldBe(-2.0);
    }

    [Fact]
    public void BroadcastLength_ScalarAndEmptyVector_ReturnsZero()
    {
        IntegerVector scalar = 1;
        var empty = IntegerVector.Create();

        Vector.BroadcastLength(scalar, empty).ShouldBe(0);
        Vector.BroadcastLength(empty, scalar).ShouldBe(0);
        (scalar + empty).ShouldBeEmpty();
        (empty + scalar).ShouldBeEmpty();
    }

    [Fact]
    public void Add_SameLength_AddsElementwise()
    {
        IntegerVector a = IntegerVector.Create(1, 2, 3);
        IntegerVector b = IntegerVector.Create(10, 20, 30);

        var result = IntegerVector.Add(a, b);

        result.ToArray().ShouldBe(new[] { 11, 22, 33 });
    }

    [Fact]
    public void Add_BroadcastsScalarLeft()
    {
        IntegerVector scalar = 2;
        IntegerVector vector = IntegerVector.Create(10, 20, 30);

        var result = IntegerVector.Add(scalar, vector);

        result.ToArray().ShouldBe(new[] { 12, 22, 32 });
    }

    [Fact]
    public void Add_BroadcastsScalarRight()
    {
        IntegerVector vector = IntegerVector.Create(10, 20, 30);
        IntegerVector scalar = 2;

        var result = IntegerVector.Add(vector, scalar);

        result.ToArray().ShouldBe(new[] { 12, 22, 32 });
    }

    [Fact]
    public void Add_IncompatibleLengths_Throws()
    {
        IntegerVector a = IntegerVector.Create(1, 2);
        IntegerVector b = IntegerVector.Create(10, 20, 30);

        Should.Throw<ArgumentException>(() => IntegerVector.Add(a, b));
    }

    [Fact]
    public void Subtract_SameLength_SubtractsElementwise()
    {
        IntegerVector a = IntegerVector.Create(10, 20, 30);
        IntegerVector b = IntegerVector.Create(1, 2, 3);

        var result = IntegerVector.Subtract(a, b);

        result.ToArray().ShouldBe(new[] { 9, 18, 27 });
    }

    [Fact]
    public void Multiply_SameLength_MultipliesElementwise()
    {
        IntegerVector a = IntegerVector.Create(2, 3, 4);
        IntegerVector b = IntegerVector.Create(10, 20, 30);

        var result = IntegerVector.Multiply(a, b);

        result.ToArray().ShouldBe(new[] { 20, 60, 120 });
    }

    [Fact]
    public void Divide_SameLength_DividesElementwise()
    {
        IntegerVector a = IntegerVector.Create(10, 20, 30);
        IntegerVector b = IntegerVector.Create(2, 4, 5);

        var result = IntegerVector.Divide(a, b);

        result.ToArray().ShouldBe(new[] { 5, 5, 6 });
    }

    [Fact]
    public void Operators_DelegateToArithmeticMethods()
    {
        IntegerVector a = IntegerVector.Create(10, 20, 30);
        IntegerVector b = IntegerVector.Create(2, 4, 5);

        (a + b).ToArray().ShouldBe(new[] { 12, 24, 35 });
        (a - b).ToArray().ShouldBe(new[] { 8, 16, 25 });
        (a * b).ToArray().ShouldBe(new[] { 20, 80, 150 });
        (a / b).ToArray().ShouldBe(new[] { 5, 5, 6 });
    }

    [Fact]
    public void Clamp_ScalarBounds_ClampsValues()
    {
        IntegerVector input = IntegerVector.Create(-1, 2, 10);
        IntegerVector min = 0;
        IntegerVector max = 5;

        var result = IntegerVector.Clamp(input, min, max);

        result.ToArray().ShouldBe(new[] { 0, 2, 5 });
        result.ShouldNotBeSameAs(input);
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

    [Fact]
    public void GreaterThan_SameLength_WorksElementwise()
    {
        IntegerVector a = IntegerVector.Create(1, 5, 3);
        IntegerVector b = IntegerVector.Create(2, 5, 1);

        (a > b).ToArray().ShouldBe(new[] { false, false, true });
    }

    [Fact]
    public void LessThan_SameLength_WorksElementwise()
    {
        IntegerVector a = IntegerVector.Create(1, 5, 3);
        IntegerVector b = IntegerVector.Create(2, 5, 4);

        (a < b).ToArray().ShouldBe(new[] { true, false, true });
    }

    [Fact]
    public void GreaterThanOrEqual_SameLength_WorksElementwise()
    {
        IntegerVector a = IntegerVector.Create(1, 5, 3);
        IntegerVector b = IntegerVector.Create(2, 5, 1);

        (a >= b).ToArray().ShouldBe(new[] { false, true, true });
    }

    [Fact]
    public void LessThanOrEqual_SameLength_WorksElementwise()
    {
        IntegerVector a = IntegerVector.Create(1, 5, 3);
        IntegerVector b = IntegerVector.Create(2, 5, 3);

        (a <= b).ToArray().ShouldBe(new[] { true, true, true });
    }

    [Fact]
    public void ComparisonOperators_BroadcastScalarLeft()
    {
        IntegerVector scalar = 3;
        IntegerVector vector = IntegerVector.Create(1, 3, 5);

        (scalar > vector).ToArray().ShouldBe(new[] { true, false, false });
        (scalar < vector).ToArray().ShouldBe(new[] { false, false, true });
        (scalar >= vector).ToArray().ShouldBe(new[] { true, true, false });
        (scalar <= vector).ToArray().ShouldBe(new[] { false, true, true });
    }

    [Fact]
    public void ComparisonOperators_BroadcastScalarRight()
    {
        IntegerVector vector = IntegerVector.Create(1, 3, 5);
        IntegerVector scalar = 3;

        (vector > scalar).ToArray().ShouldBe(new[] { false, false, true });
        (vector < scalar).ToArray().ShouldBe(new[] { true, false, false });
        (vector >= scalar).ToArray().ShouldBe(new[] { false, true, true });
        (vector <= scalar).ToArray().ShouldBe(new[] { true, true, false });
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
    public void CreateUniform_ReturnsVectorOfRequestedLength()
    {
        var rng = new StubRandomNumberGenerator(0.1, 0.2, 0.3);

        IntegerVector low = 0;
        IntegerVector high = 10;

        var result = IntegerVector.CreateUniform(3, low, high, rng);

        result.Count.ShouldBe(3);
    }

    [Fact]
    public void CreateUniform_MapsUniformDrawsIntoScalarBounds()
    {
        var rng = new StubRandomNumberGenerator(0.9, 0.5, 0.1);

        IntegerVector low = 10;
        IntegerVector high = 12;

        var result = IntegerVector.CreateUniform(3, low, high, rng);

        result.ToArray().ShouldBe(new[] { 12, 11, 10 });
    }

    [Fact]
    public void CreateUniform_UsesElementwiseBounds()
    {
        var rng = new StubRandomNumberGenerator(0.9, 0.9, 0.9);

        IntegerVector low = IntegerVector.Create(10, 20, 30);
        IntegerVector high = IntegerVector.Create(12, 22, 32);

        var result = IntegerVector.CreateUniform(3, low, high, rng);

        result.ToArray().ShouldBe(new[] { 12, 22, 32 });
    }

    [Fact]
    public void CreateUniform_CollapsesEqualAndReversedBoundsPerCoordinate()
    {
        var rng = new StubRandomNumberGenerator(0.5);

        IntegerVector low = IntegerVector.Create(10, 20, 30);
        IntegerVector high = IntegerVector.Create(10, 15, 32);

        var result = IntegerVector.CreateUniform(3, low, high, rng);

        result.ToArray().ShouldBe(new[] { 10, 20, 31 });
    }

    [Fact]
    public void CreateUniform_LowLengthMismatch_ThrowsArgumentException()
    {
        var rng = new StubRandomNumberGenerator(0.1, 0.2, 0.3);

        IntegerVector low = IntegerVector.Create(0, 1);
        IntegerVector high = 10;

        Should.Throw<ArgumentException>(() => IntegerVector.CreateUniform(3, low, high, rng));
    }

    [Fact]
    public void CreateUniform_HighLengthMismatch_ThrowsArgumentException()
    {
        var rng = new StubRandomNumberGenerator(0.1, 0.2, 0.3);

        IntegerVector low = 0;
        IntegerVector high = IntegerVector.Create(10, 11);

        Should.Throw<ArgumentException>(() => IntegerVector.CreateUniform(3, low, high, rng));
    }

    private sealed class StubRandomNumberGenerator : IRandomNumberGenerator
    {
        private readonly Queue<double> doubles;

        public int NextDoubleCallCount { get; private set; }

        public StubRandomNumberGenerator(params double[] nextDoubles)
        {
            doubles = new Queue<double>(nextDoubles);
        }

        public int NextInt() => throw new NotSupportedException();

        public IRandomNumberGenerator Fork(ulong forkKey) => throw new NotSupportedException();

        public double NextDouble()
        {
            NextDoubleCallCount++;

            if (doubles.Count == 0)
            {
                throw new InvalidOperationException("No more test doubles available.");
            }

            return doubles.Dequeue();
        }
    }
}
