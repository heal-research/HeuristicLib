using System.Diagnostics.CodeAnalysis;
using System.Numerics.Tensors;
using System.Runtime.CompilerServices;
using HEAL.HeuristicLib.BoolVectors;
using HEAL.HeuristicLib.IntegerVectors;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Representations;

namespace HEAL.HeuristicLib.RealVectors;

[CollectionBuilder(typeof(RealVector), nameof(Create))]
[SuppressMessage("Blocker Code Smell", "S3877:Exceptions should not be thrown from unexpected methods")]
public sealed class RealVector : Vector<double>, IEquatable<RealVector>
{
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
        var x = Elements.AsSpan();
        var y = other.Elements.AsSpan();
        var sum = 0.0;
        for (var i = 0; i < x.Length; i++)
        {
            sum += x[i] * y[i];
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

    /// <inheritdoc cref="Round(RealVector)" />
    public RealVector Round() => Round(this);

    /// <inheritdoc cref="RoundAt(RealVector, int)" />
    public double RoundAt(int dimension) => RoundAt(this, dimension);

    /// <inheritdoc cref="Truncate(RealVector)" />
    public RealVector Truncate() => Truncate(this);

    /// <inheritdoc cref="TruncateAt(RealVector, int)" />
    public double TruncateAt(int dimension) => TruncateAt(this, dimension);

    public IntegerVector FloorToIntegerVector(IntegerVector minimum, IntegerVector maximum) =>
        FloorToIntegerVector(this, minimum, maximum);

    public IntegerVector CeilToIntegerVector(IntegerVector minimum, IntegerVector maximum) =>
        CeilToIntegerVector(this, minimum, maximum);

    /// <inheritdoc cref="RoundToIntegerVector(RealVector, IntegerVector, IntegerVector)" />
    public IntegerVector RoundToIntegerVector(IntegerVector minimum, IntegerVector maximum) =>
        RoundToIntegerVector(this, minimum, maximum);

    public int FloorToIntegerAt(IntegerVector minimum, IntegerVector maximum, int dimension)
    {
        var (lower, upper) = GetIntegerBounds(minimum, maximum, Count, dimension);
        return IntegerVector.FloorToInteger(Elements[dimension], lower, upper);
    }

    public int CeilToIntegerAt(IntegerVector minimum, IntegerVector maximum, int dimension)
    {
        var (lower, upper) = GetIntegerBounds(minimum, maximum, Count, dimension);
        return IntegerVector.CeilToInteger(Elements[dimension], lower, upper);
    }

    /// <inheritdoc cref="IntegerVector.RoundToInteger(double, int, int)" />
    public int RoundToIntegerAt(IntegerVector minimum, IntegerVector maximum, int dimension)
    {
        var (lower, upper) = GetIntegerBounds(minimum, maximum, Count, dimension);
        return IntegerVector.RoundToInteger(Elements[dimension], lower, upper);
    }

    /// <summary>Converts every element to an integer by cutting off its decimals, so 2.7 becomes 2 and -1.5 becomes -1.</summary>
    /// <remarks>
    /// This matches a cast to <see cref="int"/>. Call <see cref="Round()"/> first to get the nearest integers, or
    /// <see cref="RoundToIntegerVector(IntegerVector, IntegerVector)"/> to also keep them within bounds.
    /// </remarks>
    public IntegerVector AsIntegerVector()
    {
        var iElements = new int[Elements.Length];
        for (int i = 0; i < Elements.Length; i++)
        {
            iElements[i] = (int)Elements[i];
        }

        return IntegerVector.FromOwnedArray(iElements);
    }

    public static implicit operator RealVector(double value) => new(value);

    // The priority makes Create([a, b]) choose this overload, which would otherwise tie with the ImmutableArray one.
    [OverloadResolutionPriority(1)]
    public static RealVector Create(params ReadOnlySpan<double> elements) => FromOwnedArray(elements.ToArray());

    /// <summary>Creates a vector backed by <paramref name="elements"/> without copying it.</summary>
    public static RealVector Create(ImmutableArray<double> elements) => new(elements);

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

    public static RealVector Add(RealVector a, RealVector b)
    {
        var result = new double[BroadcastLength(a, b)];
        var x = a.Elements.AsSpan();
        var y = b.Elements.AsSpan();
        if (x.Length == y.Length)
            TensorPrimitives.Add(x, y, result);
        else if (x.Length == 1)
            TensorPrimitives.Add(y, x[0], result);
        else
            TensorPrimitives.Add(x, y[0], result);

        return FromOwnedArray(result);
    }

    public static RealVector Subtract(RealVector a, RealVector b)
    {
        var result = new double[BroadcastLength(a, b)];
        var x = a.Elements.AsSpan();
        var y = b.Elements.AsSpan();
        if (x.Length == y.Length)
            TensorPrimitives.Subtract(x, y, result);
        else if (x.Length == 1)
            TensorPrimitives.Subtract(x[0], y, result);
        else
            TensorPrimitives.Subtract(x, y[0], result);

        return FromOwnedArray(result);
    }

    public static RealVector Multiply(RealVector a, RealVector b)
    {
        var result = new double[BroadcastLength(a, b)];
        var x = a.Elements.AsSpan();
        var y = b.Elements.AsSpan();
        if (x.Length == y.Length)
            TensorPrimitives.Multiply(x, y, result);
        else if (x.Length == 1)
            TensorPrimitives.Multiply(y, x[0], result);
        else
            TensorPrimitives.Multiply(x, y[0], result);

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
            TensorPrimitives.Divide(x, y, result);
        else if (x.Length == 1)
            TensorPrimitives.Divide(x[0], y, result);
        else
            TensorPrimitives.Divide(x, y[0], result);

        return FromOwnedArray(result);
    }

    public static RealVector operator +(RealVector a, RealVector b) => Add(a, b);
    public static RealVector operator -(RealVector a, RealVector b) => Subtract(a, b);
    public static RealVector operator *(RealVector a, RealVector b) => Multiply(a, b);
    public static RealVector operator *(RealMatrix matrix, RealVector vector) => Multiply(matrix, vector);
    public static RealVector operator /(RealVector a, RealVector b) => Divide(a, b);

    public static RealVector Sqrt(RealVector vector)
    {
        var result = new double[vector.Count];
        TensorPrimitives.Sqrt(vector.Elements.AsSpan(), result);
        return FromOwnedArray(result);
    }

    public static RealVector Log(RealVector vector)
    {
        var source = vector.Elements.AsSpan();
        var result = new double[source.Length];
        for (var i = 0; i < source.Length; i++)
            result[i] = Math.Log(source[i]);
        return FromOwnedArray(result);
    }

    public static RealVector Sin(RealVector vector)
    {
        var source = vector.Elements.AsSpan();
        var result = new double[source.Length];
        for (var i = 0; i < source.Length; i++)
            result[i] = Math.Sin(source[i]);
        return FromOwnedArray(result);
    }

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

    public static RealVector Floor(RealVector input)
    {
        var result = new double[input.Count];
        TensorPrimitives.Floor(input.Elements.AsSpan(), result);
        return FromOwnedArray(result);
    }

    public static double FloorAt(RealVector input, int dimension)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(dimension);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(dimension, input.Count);
        return Math.Floor(input[dimension]);
    }

    public static RealVector Ceil(RealVector input)
    {
        var result = new double[input.Count];
        TensorPrimitives.Ceiling(input.Elements.AsSpan(), result);
        return FromOwnedArray(result);
    }

    public static double CeilAt(RealVector input, int dimension)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(dimension);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(dimension, input.Count);
        return Math.Ceiling(input[dimension]);
    }

    /// <summary>Rounds every element to the nearest integer and halves to the nearest even one, so 0.5 becomes 0 and 1.5 becomes 2.</summary>
    /// <remarks>Infinite and NaN elements stay unchanged.</remarks>
    public static RealVector Round(RealVector input)
    {
        var source = input.Elements.AsSpan();
        var result = new double[source.Length];
        for (var i = 0; i < source.Length; i++)
            result[i] = Math.Round(source[i]);
        return FromOwnedArray(result);
    }

    /// <summary>Rounds one element to the nearest integer and a half to the nearest even one, so 0.5 becomes 0 and 1.5 becomes 2.</summary>
    /// <remarks>An infinite or NaN element stays unchanged.</remarks>
    public static double RoundAt(RealVector input, int dimension)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(dimension);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(dimension, input.Count);
        return Math.Round(input[dimension]);
    }

    /// <summary>Cuts off the decimals of every element, so 2.7 becomes 2 and -2.7 becomes -2.</summary>
    /// <remarks>Infinite and NaN elements stay unchanged.</remarks>
    public static RealVector Truncate(RealVector input)
    {
        var result = new double[input.Count];
        TensorPrimitives.Truncate(input.Elements.AsSpan(), result);
        return FromOwnedArray(result);
    }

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

    /// <summary>
    /// Converts every element to the nearest integer within the bounds and halves to the nearest even one, so 0.5 becomes 0
    /// and 1.5 becomes 2.
    /// </summary>
    /// <remarks>
    /// <c>NaN</c> becomes zero, which is then clamped, and an element outside the bounds becomes the nearer bound.
    /// </remarks>
    public static IntegerVector RoundToIntegerVector(RealVector input, IntegerVector minimum, IntegerVector maximum)
    {
        return ToIntegerVector(input, minimum, maximum, MidpointRounding.ToEven);
    }

    private static IntegerVector ToIntegerVector(
        RealVector input, IntegerVector minimum, IntegerVector maximum, MidpointRounding rounding)
    {
        ValidateIntegerBoundLengths(minimum, maximum, input.Count);

        var boundCount = BroadcastLength(minimum, maximum);
        for (var i = 0; i < boundCount; i++)
        {
            ValidateIntegerBoundOrder(minimum.BroadcastAt(i), maximum.BroadcastAt(i));
        }

        var result = new int[input.Count];
        for (var i = 0; i < input.Count; i++)
        {
            result[i] = IntegerVector.ToInteger(input[i], minimum.BroadcastAt(i), maximum.BroadcastAt(i), rounding);
        }

        return IntegerVector.FromOwnedArray(result);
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
        IntegerVector minimum, IntegerVector maximum, int length, int dimension)
    {
        ValidateIntegerBoundLengths(minimum, maximum, length);
        ValidateDimension(minimum, maximum, length, dimension);
        var lower = minimum.BroadcastAt(dimension);
        var upper = maximum.BroadcastAt(dimension);
        ValidateIntegerBoundOrder(lower, upper);
        return (lower, upper);
    }

    private static void ValidateIntegerBoundLengths(IntegerVector minimum, IntegerVector maximum, int length)
    {
        if (!AreBroadcastableTo(length, minimum, maximum))
            throw new ArgumentException("Bounds must be of length 1 or match input length.");
    }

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
