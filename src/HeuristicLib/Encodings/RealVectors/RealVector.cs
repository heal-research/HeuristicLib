using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using HEAL.HeuristicLib.Encodings.BoolVectors;
using HEAL.HeuristicLib.Encodings.IntegerVectors;
using HEAL.HeuristicLib.Encodings.Vectors;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Encodings.RealVectors;

[CollectionBuilder(typeof(RealVectorBuilder), nameof(RealVectorBuilder.Create))]
[SuppressMessage("Blocker Code Smell", "S3877:Exceptions should not be thrown from unexpected methods")]
public sealed class RealVector : Vector<double>, IEquatable<RealVector>
{
    private const double IntegerBoundaryTolerance = 1e-12;

    public RealVector(params ImmutableArray<double> elements)
        : base(elements) { }

    public RealVector(IEnumerable<double> elements)
        : base(elements) { }

    public bool Equals(RealVector? other) =>
        other is not null && (ReferenceEquals(this, other) || HasSameElements(other));

    public override bool Equals(object? obj) => obj is RealVector other && Equals(other);

    public override int GetHashCode() => GetElementsHashCode();

    public double Dot(RealVector other)
    {
        var sum = 0.0;
        for (var i = 0; i < Elements.Length; i++)
        {
            sum += Elements[i] * other.Elements[i];
        }

        return sum;
    }

    public double Angle(RealVector other)
    {
        var length = Norm();
        var otherLength = other.Norm();
        var lengthProduct = length * otherLength;
        var cosine = Dot(other) / lengthProduct;

        // A length or their product outside the normal range loses the direction. Rescaling each vector keeps it.
        if (!double.IsNormal(lengthProduct) || double.IsSubnormal(length) || double.IsSubnormal(otherLength))
        {
            var magnitude = MaximumMagnitude();
            var otherMagnitude = other.MaximumMagnitude();
            if (magnitude > 0.0 && double.IsFinite(magnitude) && otherMagnitude > 0.0 && double.IsFinite(otherMagnitude))
            {
                cosine = ScaledCosine(other, -Math.ILogB(magnitude), -Math.ILogB(otherMagnitude));
            }
        }

        return Math.Acos(Math.Clamp(cosine, -1.0, 1.0));
    }

    public double Norm()
    {
        var sumOfSquares = Dot(this);
        if (double.IsNormal(sumOfSquares) || double.IsNaN(sumOfSquares))
        {
            return Math.Sqrt(sumOfSquares);
        }

        // The squares overflowed or underflowed. Scaling by a power of two keeps the significands of normal elements.
        var magnitude = MaximumMagnitude();
        if (magnitude == 0.0 || double.IsInfinity(magnitude))
        {
            return magnitude;
        }

        var exponent = Math.ILogB(magnitude);
        return Math.ScaleB(Math.Sqrt(ScaledSumOfSquares(-exponent)), exponent);
    }

    public RealVector Clamp(RealVector? min, RealVector? max) => Clamp(this, min, max);

    public double ClampAt(RealVector? min, RealVector? max, int dimension) => ClampAt(this, min, max, dimension);

    public RealVector Floor() => Floor(this);

    public double FloorAt(int dimension) => FloorAt(this, dimension);

    public RealVector Ceil() => Ceil(this);

    public double CeilAt(int dimension) => CeilAt(this, dimension);

    public RealVector Round() => Round(this);

    public double RoundAt(int dimension) => RoundAt(this, dimension);

    /// <inheritdoc cref="Truncate(RealVector)" />
    public RealVector Truncate() => Truncate(this);

    /// <inheritdoc cref="TruncateAt(RealVector, int)" />
    public double TruncateAt(int dimension) => TruncateAt(this, dimension);

    public IntegerVector FloorToIntegerVector(IntegerVector minimum, IntegerVector maximum) =>
        FloorToIntegerVector(this, minimum, maximum);

    public IntegerVector CeilToIntegerVector(IntegerVector minimum, IntegerVector maximum) =>
        CeilToIntegerVector(this, minimum, maximum);

    public IntegerVector RoundToIntegerVector(IntegerVector minimum, IntegerVector maximum) =>
        RoundToIntegerVector(this, minimum, maximum);

    public int FloorToIntegerAt(IntegerVector minimum, IntegerVector maximum, int dimension) =>
        FloorToIntegerAt(this, minimum, maximum, dimension);

    public int CeilToIntegerAt(IntegerVector minimum, IntegerVector maximum, int dimension) =>
        CeilToIntegerAt(this, minimum, maximum, dimension);

    public int RoundToIntegerAt(IntegerVector minimum, IntegerVector maximum, int dimension) =>
        RoundToIntegerAt(this, minimum, maximum, dimension);

    public IntegerVector AsIntegerVector()
    {
        var iElements = new int[Elements.Length];
        for (int i = 0; i < Elements.Length; i++)
        {
            iElements[i] = (int)Math.Round(Elements[i]);
        }

        return IntegerVector.FromOwnedArray(iElements);
    }

    public static implicit operator RealVector(double value) => new(value);

    public static RealVector Create(params ImmutableArray<double> elements) => new(elements);

    public static RealVector Create(IEnumerable<double> elements) => new(elements);

    /// <summary>
    /// Creates a vector backed by <paramref name="elements"/> without copying it.
    /// The caller transfers ownership of the array and must not mutate it after this method returns.
    /// </summary>
    public static RealVector FromOwnedArray(double[] elements) => new(TakeOwnership(elements));

    public static RealVector Repeat(double value, int count)
    {
        var elements = new double[count];
        Array.Fill(elements, value);
        return FromOwnedArray(elements);
    }

    public static RealVector CreateNormal(int length, RealVector mean, RealVector std, IRandomNumberGenerator random) =>
        random.NextRealVectorNormal(mean, std, length);

    public static RealVector CreateUniform(int length, RealVector low, RealVector high, IRandomNumberGenerator random) =>
        random.NextRealVectorUniform(low, high, length);

    private double MaximumMagnitude()
    {
        var maximum = 0.0;
        foreach (var element in Elements)
        {
            maximum = Math.Max(maximum, Math.Abs(element));
        }

        return maximum;
    }

    private double ScaledSumOfSquares(int exponent)
    {
        var sum = 0.0;
        foreach (var element in Elements)
        {
            var scaled = Math.ScaleB(element, exponent);
            sum += scaled * scaled;
        }

        return sum;
    }

    private double ScaledCosine(RealVector other, int exponent, int otherExponent)
    {
        var dot = 0.0;
        for (var i = 0; i < Elements.Length; i++)
        {
            dot += Math.ScaleB(Elements[i], exponent) * Math.ScaleB(other.Elements[i], otherExponent);
        }

        return dot / (Math.Sqrt(ScaledSumOfSquares(exponent)) * Math.Sqrt(other.ScaledSumOfSquares(otherExponent)));
    }

    private double BroadcastAt(int dimension) => this[Count == 1 ? 0 : dimension];

    public static RealVector Add(RealVector a, RealVector b)
    {
        var result = new double[BroadcastLength(a, b)];
        var x = a.Elements.AsSpan();
        var y = b.Elements.AsSpan();
        if (x.Length == y.Length)
        {
            for (var i = 0; i < result.Length; i++)
                result[i] = x[i] + y[i];
        }
        else if (x.Length == 1)
        {
            for (var i = 0; i < result.Length; i++)
                result[i] = x[0] + y[i];
        }
        else
        {
            for (var i = 0; i < result.Length; i++)
                result[i] = x[i] + y[0];
        }

        return FromOwnedArray(result);
    }

    public static RealVector Subtract(RealVector a, RealVector b)
    {
        var result = new double[BroadcastLength(a, b)];
        var x = a.Elements.AsSpan();
        var y = b.Elements.AsSpan();
        if (x.Length == y.Length)
        {
            for (var i = 0; i < result.Length; i++)
                result[i] = x[i] - y[i];
        }
        else if (x.Length == 1)
        {
            for (var i = 0; i < result.Length; i++)
                result[i] = x[0] - y[i];
        }
        else
        {
            for (var i = 0; i < result.Length; i++)
                result[i] = x[i] - y[0];
        }

        return FromOwnedArray(result);
    }

    public static RealVector Multiply(RealVector a, RealVector b)
    {
        var result = new double[BroadcastLength(a, b)];
        var x = a.Elements.AsSpan();
        var y = b.Elements.AsSpan();
        if (x.Length == y.Length)
        {
            for (var i = 0; i < result.Length; i++)
                result[i] = x[i] * y[i];
        }
        else if (x.Length == 1)
        {
            for (var i = 0; i < result.Length; i++)
                result[i] = x[0] * y[i];
        }
        else
        {
            for (var i = 0; i < result.Length; i++)
                result[i] = x[i] * y[0];
        }

        return FromOwnedArray(result);
    }

    /// <summary>Computes the product of a matrix and a column vector. A vector with one element is not broadcast.</summary>
    /// <exception cref="ArgumentException">The vector does not have one element for each column of the matrix.</exception>
    public static RealVector Multiply(RealMatrix matrix, RealVector vector)
    {
        if (vector.Count != matrix.Columns)
            throw new ArgumentException($"A matrix with {matrix.Columns} columns cannot be multiplied by a vector with {vector.Count} elements.", nameof(vector));

        var values = vector.Elements.AsSpan();
        var result = new double[matrix.Rows];
        for (var i = 0; i < result.Length; i++)
        {
            var row = matrix.GetRow(i);
            var sum = 0.0;
            for (var j = 0; j < row.Length; j++)
                sum += row[j] * values[j];
            result[i] = sum;
        }

        return FromOwnedArray(result);
    }

    public static RealVector Divide(RealVector a, RealVector b)
    {
        var result = new double[BroadcastLength(a, b)];
        var x = a.Elements.AsSpan();
        var y = b.Elements.AsSpan();
        if (x.Length == y.Length)
        {
            for (var i = 0; i < result.Length; i++)
                result[i] = x[i] / y[i];
        }
        else if (x.Length == 1)
        {
            for (var i = 0; i < result.Length; i++)
                result[i] = x[0] / y[i];
        }
        else
        {
            for (var i = 0; i < result.Length; i++)
                result[i] = x[i] / y[0];
        }

        return FromOwnedArray(result);
    }

    public static RealVector operator +(RealVector a, RealVector b) => Add(a, b);
    public static RealVector operator -(RealVector a, RealVector b) => Subtract(a, b);
    public static RealVector operator *(RealVector a, RealVector b) => Multiply(a, b);
    public static RealVector operator *(RealMatrix matrix, RealVector vector) => Multiply(matrix, vector);
    public static RealVector operator /(RealVector a, RealVector b) => Divide(a, b);

    public static RealVector Sqrt(RealVector vector) => new(vector.Select(Math.Sqrt));

    public static RealVector Log(RealVector vector) => new(vector.Select(v => Math.Log(v)));

    public static RealVector Sin(RealVector vector) => new(vector.Select(Math.Sin));

    public static RealVector Clamp(RealVector input, RealVector? min, RealVector? max)
    {
        if (min is null && max is null)
            return input;

        ValidateBoundLengths(min, max, input.Count, nameof(min), nameof(max));

        double[]? result = null;
        for (var i = 0; i < input.Count; i++)
        {
            var value = input[i];
            var lower = min?.BroadcastAt(i) ?? double.NegativeInfinity;
            var upper = max?.BroadcastAt(i) ?? double.PositiveInfinity;
            if (!(value < lower || value > upper))
                continue;

            // Unlike ClampAt, apply the bounds in order even when they are reversed.
            var clamped = value < lower ? lower : value;
            result ??= input.Elements.ToArray();
            result[i] = clamped > upper ? upper : clamped;
        }

        return result is null ? input : FromOwnedArray(result);
    }

    public static double ClampAt(RealVector input, RealVector? min, RealVector? max, int dimension)
    {
        var (lower, upper) = GetClampBounds(min, max, input.Count, dimension);
        return Math.Clamp(input[dimension], lower, upper);
    }

    public static double ClampAt(double value, RealVector? min, RealVector? max, int dimension)
    {
        var (lower, upper) = GetClampBounds(min, max, null, dimension);
        return Math.Clamp(value, lower, upper);
    }

    public static RealVector Floor(RealVector input) => new(input.Select(Math.Floor));

    public static double FloorAt(RealVector input, int dimension)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(dimension);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(dimension, input.Count);
        return Math.Floor(input[dimension]);
    }

    public static RealVector Ceil(RealVector input) => new(input.Select(Math.Ceiling));

    public static double CeilAt(RealVector input, int dimension)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(dimension);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(dimension, input.Count);
        return Math.Ceiling(input[dimension]);
    }

    public static RealVector Round(RealVector input) => new(input.Select(v => Math.Round(v, MidpointRounding.AwayFromZero)));

    public static double RoundAt(RealVector input, int dimension)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(dimension);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(dimension, input.Count);
        return Math.Round(input[dimension], MidpointRounding.AwayFromZero);
    }

    /// <summary>Cuts off the decimals of every element, so 2.7 becomes 2 and -2.7 becomes -2.</summary>
    /// <remarks>Infinite and NaN elements stay unchanged.</remarks>
    public static RealVector Truncate(RealVector input) => new(input.Select(Math.Truncate));

    /// <summary>Cuts off the decimals of one element, so 2.7 becomes 2 and -2.7 becomes -2.</summary>
    /// <remarks>An infinite or NaN element stays unchanged.</remarks>
    public static double TruncateAt(RealVector input, int dimension)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(dimension);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(dimension, input.Count);
        return Math.Truncate(input[dimension]);
    }

    public static IntegerVector FloorToIntegerVector(RealVector input, IntegerVector minimum, IntegerVector maximum)
    {
        return ToIntegerVector(input, minimum, maximum, MidpointRounding.ToNegativeInfinity);
    }

    public static IntegerVector CeilToIntegerVector(RealVector input, IntegerVector minimum, IntegerVector maximum)
    {
        return ToIntegerVector(input, minimum, maximum, MidpointRounding.ToPositiveInfinity);
    }

    public static IntegerVector RoundToIntegerVector(RealVector input, IntegerVector minimum, IntegerVector maximum)
    {
        return ToIntegerVector(input, minimum, maximum, MidpointRounding.AwayFromZero);
    }

    public static int FloorToIntegerAt(double value, IntegerVector minimum, IntegerVector maximum, int dimension)
    {
        var (lower, upper) = GetIntegerBounds(minimum, maximum, dimension);
        return FloorToInteger(value, lower, upper);
    }

    public static int FloorToIntegerAt(RealVector input, IntegerVector minimum, IntegerVector maximum, int dimension)
    {
        var (lower, upper) = GetIntegerBounds(minimum, maximum, dimension, input.Count);
        return FloorToInteger(input[dimension], lower, upper);
    }

    public static int CeilToIntegerAt(double value, IntegerVector minimum, IntegerVector maximum, int dimension)
    {
        var (lower, upper) = GetIntegerBounds(minimum, maximum, dimension);
        return CeilToInteger(value, lower, upper);
    }

    public static int CeilToIntegerAt(RealVector input, IntegerVector minimum, IntegerVector maximum, int dimension)
    {
        var (lower, upper) = GetIntegerBounds(minimum, maximum, dimension, input.Count);
        return CeilToInteger(input[dimension], lower, upper);
    }

    public static int RoundToIntegerAt(double value, IntegerVector minimum, IntegerVector maximum, int dimension)
    {
        var (lower, upper) = GetIntegerBounds(minimum, maximum, dimension);
        return RoundToInteger(value, lower, upper);
    }

    public static int RoundToIntegerAt(RealVector input, IntegerVector minimum, IntegerVector maximum, int dimension)
    {
        var (lower, upper) = GetIntegerBounds(minimum, maximum, dimension, input.Count);
        return RoundToInteger(input[dimension], lower, upper);
    }

    public static int FloorToInteger(double value, int minimum, int maximum)
    {
        return ToInteger(value, minimum, maximum, MidpointRounding.ToNegativeInfinity);
    }

    public static int CeilToInteger(double value, int minimum, int maximum)
    {
        return ToInteger(value, minimum, maximum, MidpointRounding.ToPositiveInfinity);
    }

    public static int RoundToInteger(double value, int minimum, int maximum)
    {
        return ToInteger(value, minimum, maximum, MidpointRounding.AwayFromZero);
    }

    private static IntegerVector ToIntegerVector(
        RealVector input, IntegerVector minimum, IntegerVector maximum, MidpointRounding rounding)
    {
        ValidateIntegerBoundLengths(minimum, maximum, input.Count);

        var boundCount = BroadcastLength(minimum, maximum);
        for (var i = 0; i < boundCount; i++)
        {
            ValidateIntegerBoundOrder(IntegerBoundAt(minimum, i), IntegerBoundAt(maximum, i));
        }

        var result = new int[input.Count];
        for (var i = 0; i < input.Count; i++)
        {
            result[i] = ToInteger(input[i], IntegerBoundAt(minimum, i), IntegerBoundAt(maximum, i), rounding);
        }

        return IntegerVector.FromOwnedArray(result);
    }

    private static int ToInteger(double value, int minimum, int maximum, MidpointRounding rounding)
    {
        if (double.IsNaN(value))
            return Math.Clamp(0, minimum, maximum);
        if (value <= minimum)
            return minimum;
        if (value >= maximum)
            return maximum;

        var rounded = rounding switch
        {
            MidpointRounding.ToNegativeInfinity => Math.Floor(value + IntegerBoundaryTolerance),
            MidpointRounding.ToPositiveInfinity => Math.Ceiling(value - IntegerBoundaryTolerance),
            _ => Math.Round(value, rounding)
        };
        return (int)Math.Clamp(rounded, minimum, maximum);
    }

    private static void ValidateBoundLengths(RealVector? minimum, RealVector? maximum, int length,
        string minimumName, string maximumName)
    {
        if (minimum is not null && maximum is not null)
        {
            if (!AreBroadcastableTo(length, minimum, maximum))
                throw new ArgumentException($"Bounds must be of length 1 or match input length ({length}).");
        }
        else if (minimum is not null && !AreBroadcastableTo(length, minimum))
        {
            throw new ArgumentException($"Min vector must be of length 1 or match input length ({length}).", minimumName);
        }
        else if (maximum is not null && !AreBroadcastableTo(length, maximum))
        {
            throw new ArgumentException($"Max vector must be of length 1 or match input length ({length}).", maximumName);
        }
    }

    private static (double Lower, double Upper) GetClampBounds(
        RealVector? minimum, RealVector? maximum, int? length, int dimension)
    {
        if (length is not null)
            ValidateBoundLengths(minimum, maximum, length.Value, nameof(minimum), nameof(maximum));

        ValidateDimension(minimum, maximum, length, dimension);
        var lower = minimum?.BroadcastAt(dimension) ?? double.NegativeInfinity;
        var upper = maximum?.BroadcastAt(dimension) ?? double.PositiveInfinity;
        if (lower > upper)
            throw new ArgumentException("Minimum values must be less than or equal to maximum values.");

        return (lower, upper);
    }

    private static void ValidateDimension(Vector? minimum, Vector? maximum, int? length, int dimension)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(dimension);
        if (length is not null)
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(dimension, length.Value);
        if (minimum is not null && minimum.Count != 1 && dimension >= minimum.Count)
            throw new ArgumentOutOfRangeException(nameof(dimension), "Dimension must be within the minimum bounds vector or minimum must be scalar.");
        if (maximum is not null && maximum.Count != 1 && dimension >= maximum.Count)
            throw new ArgumentOutOfRangeException(nameof(dimension), "Dimension must be within the maximum bounds vector or maximum must be scalar.");
    }

    private static (int Lower, int Upper) GetIntegerBounds(
        IntegerVector minimum, IntegerVector maximum, int dimension, int? length = null)
    {
        if (length is not null)
            ValidateIntegerBoundLengths(minimum, maximum, length.Value);

        ValidateDimension(minimum, maximum, length, dimension);
        var lower = IntegerBoundAt(minimum, dimension);
        var upper = IntegerBoundAt(maximum, dimension);
        ValidateIntegerBoundOrder(lower, upper);
        return (lower, upper);
    }

    private static void ValidateIntegerBoundLengths(IntegerVector minimum, IntegerVector maximum, int length)
    {
        if (!AreBroadcastableTo(length, minimum, maximum))
            throw new ArgumentException("Bounds must be of length 1 or match input length.");
    }

    private static int IntegerBoundAt(IntegerVector bound, int dimension) => bound[bound.Count == 1 ? 0 : dimension];

    private static void ValidateIntegerBoundOrder(int lower, int upper)
    {
        if (lower > upper)
            throw new ArgumentException("Minimum values must be less than or equal to maximum values.");
    }

    public static BoolVector operator >(RealVector a, RealVector b)
    {
        var length = BroadcastLength(a, b);
        var result = new bool[length];

        for (var i = 0; i < length; i++)
        {
            result[i] = a.BroadcastAt(i) > b.BroadcastAt(i);
        }

        return BoolVector.FromOwnedArray(result);
    }

    public static BoolVector operator <(RealVector a, RealVector b)
    {
        var length = BroadcastLength(a, b);
        var result = new bool[length];

        for (var i = 0; i < length; i++)
        {
            result[i] = a.BroadcastAt(i) < b.BroadcastAt(i);
        }

        return BoolVector.FromOwnedArray(result);
    }

    public static BoolVector operator >=(RealVector a, RealVector b)
    {
        var length = BroadcastLength(a, b);
        var result = new bool[length];

        for (var i = 0; i < length; i++)
        {
            result[i] = a.BroadcastAt(i) >= b.BroadcastAt(i);
        }

        return BoolVector.FromOwnedArray(result);
    }

    public static BoolVector operator <=(RealVector a, RealVector b)
    {
        var length = BroadcastLength(a, b);
        var result = new bool[length];

        for (var i = 0; i < length; i++)
        {
            result[i] = a.BroadcastAt(i) <= b.BroadcastAt(i);
        }

        return BoolVector.FromOwnedArray(result);
    }

    public static bool operator ==(RealVector? a, RealVector? b) => Equals(a, b);
    public static bool operator !=(RealVector? a, RealVector? b) => !Equals(a, b);
}
