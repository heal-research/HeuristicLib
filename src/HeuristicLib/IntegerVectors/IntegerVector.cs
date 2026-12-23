using System.Runtime.CompilerServices;
using HEAL.HeuristicLib.BoolVectors;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.Representations;

namespace HEAL.HeuristicLib.IntegerVectors;

[CollectionBuilder(typeof(IntegerVector), nameof(Create))]
public sealed class IntegerVector : Vector<int>, IEquatable<IntegerVector>
{
    private const double IntegerBoundaryTolerance = 1e-12;

    public IntegerVector(params ImmutableArray<int> elements)
        : base(elements)
    { }

    public IntegerVector(IEnumerable<int> elements)
        : base(elements)
    { }

    public bool Equals(IntegerVector? other) =>
        other is not null && (ReferenceEquals(this, other) || HasSameElements(other));

    public override bool Equals(object? obj) => obj is IntegerVector other && Equals(other);

    public override int GetHashCode() => GetElementsHashCode();

    public RealVector ToRealVector() => ToRealVector(this);

    public double ToRealAt(int dimension) => ToRealAt(this, dimension);

    public IntegerVector Clamp(IntegerVector? min, IntegerVector? max) => Clamp(this, min, max);

    public int ClampAt(IntegerVector? min, IntegerVector? max, int dimension) => ClampAt(this, min, max, dimension);

    public static implicit operator IntegerVector(int value) => new(value);

    public static implicit operator RealVector(IntegerVector integerVector) => ToRealVector(integerVector);

    // The priority makes Create([a, b]) choose this overload, which would otherwise tie with the ImmutableArray one.
    [OverloadResolutionPriority(1)]
    public static IntegerVector Create(params ReadOnlySpan<int> elements) => FromOwnedArray(elements.ToArray());

    /// <summary>Creates a vector backed by <paramref name="elements"/> without copying it.</summary>
    public static IntegerVector Create(ImmutableArray<int> elements) => new(elements);

    public static IntegerVector Create(IEnumerable<int> elements) => new(elements);

    /// <summary>
    /// Creates a vector backed by <paramref name="elements"/> without copying it.
    /// The caller transfers ownership of the array and must not mutate it after this method returns.
    /// </summary>
    public static IntegerVector FromOwnedArray(int[] elements) => new(TakeOwnership(elements));

    public static IntegerVector CreateUniform(int length, IntegerVector low, IntegerVector high, IRandomNumberGenerator random) =>
        random.NextIntegerVectorUniform(low, high, length);

    public static RealVector ToRealVector(IntegerVector input)
    {
        var result = new double[input.Count];
        for (var i = 0; i < input.Count; i++)
        {
            result[i] = input[i];
        }

        return RealVector.FromOwnedArray(result);
    }

    public static double ToRealAt(IntegerVector input, int dimension)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(dimension);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(dimension, input.Count);
        return input[dimension];
    }

    /// <summary>Converts a value to the largest integer not above it, within the bounds.</summary>
    /// <remarks>
    /// A value at most 1e-12 below an integer counts as that integer, so that rounding errors do not lose a step.
    /// <c>NaN</c> becomes zero, which is then clamped, and a value outside the bounds becomes the nearer bound.
    /// </remarks>
    public static int FloorToInteger(double value, int minimum, int maximum)
    {
        return ToInteger(value, minimum, maximum, MidpointRounding.ToNegativeInfinity);
    }

    /// <summary>Converts a value to the smallest integer not below it, within the bounds.</summary>
    /// <remarks>
    /// A value at most 1e-12 above an integer counts as that integer, so that rounding errors do not add a step.
    /// <c>NaN</c> becomes zero, which is then clamped, and a value outside the bounds becomes the nearer bound.
    /// </remarks>
    public static int CeilToInteger(double value, int minimum, int maximum)
    {
        return ToInteger(value, minimum, maximum, MidpointRounding.ToPositiveInfinity);
    }

    /// <summary>
    /// Converts a value to the nearest integer within the bounds and a half to the nearest even one, so 0.5 becomes 0 and
    /// 1.5 becomes 2.
    /// </summary>
    /// <remarks>
    /// <c>NaN</c> becomes zero, which is then clamped, and a value outside the bounds becomes the nearer bound.
    /// </remarks>
    public static int RoundToInteger(double value, int minimum, int maximum)
    {
        return ToInteger(value, minimum, maximum, MidpointRounding.ToEven);
    }

    internal static int ToInteger(double value, int minimum, int maximum, MidpointRounding rounding)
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

    public static IntegerVector Add(IntegerVector a, IntegerVector b)
    {
        var length = BroadcastLength(a, b);
        var result = new int[length];
        for (var i = 0; i < length; i++)
        {
            result[i] = a.BroadcastAt(i) + b.BroadcastAt(i);
        }

        return FromOwnedArray(result);
    }

    public static IntegerVector Subtract(IntegerVector a, IntegerVector b)
    {
        var length = BroadcastLength(a, b);
        var result = new int[length];
        for (var i = 0; i < length; i++)
        {
            result[i] = a.BroadcastAt(i) - b.BroadcastAt(i);
        }

        return FromOwnedArray(result);
    }

    public static IntegerVector Multiply(IntegerVector a, IntegerVector b)
    {
        var length = BroadcastLength(a, b);
        var result = new int[length];
        for (var i = 0; i < length; i++)
        {
            result[i] = a.BroadcastAt(i) * b.BroadcastAt(i);
        }

        return FromOwnedArray(result);
    }

    public static IntegerVector Divide(IntegerVector a, IntegerVector b)
    {
        var length = BroadcastLength(a, b);
        var result = new int[length];
        for (var i = 0; i < length; i++)
        {
            result[i] = a.BroadcastAt(i) / b.BroadcastAt(i);
        }

        return FromOwnedArray(result);
    }

    public static IntegerVector Clamp(IntegerVector input, IntegerVector? min, IntegerVector? max)
    {
        if (min is null && max is null)
            return input;

        ValidateBounds(min, max, input.Count);

        int[]? result = null;
        for (var i = 0; i < input.Count; i++)
        {
            var clamped = ClampAtUnchecked(input[i], min, max, i);
            if (clamped == input[i])
                continue;

            result ??= input.Elements.ToArray();
            result[i] = clamped;
        }

        return result is null ? input : FromOwnedArray(result);
    }

    public static int ClampAt(IntegerVector input, IntegerVector? min, IntegerVector? max, int dimension)
    {
        ValidateBounds(min, max, input.Count, dimension);
        return ClampAtUnchecked(input[dimension], min, max, dimension);
    }

    public static int ClampAt(int value, IntegerVector? min, IntegerVector? max, int dimension)
    {
        ValidateBounds(min, max, dimension: dimension);
        return ClampAtUnchecked(value, min, max, dimension);
    }

    private static int ClampAtUnchecked(int value, IntegerVector? min, IntegerVector? max, int dimension)
    {
        var lower = min?.BroadcastAt(dimension) ?? int.MinValue;
        var upper = max?.BroadcastAt(dimension) ?? int.MaxValue;
        return Math.Clamp(value, lower, upper);
    }

    public static IntegerVector operator +(IntegerVector a, IntegerVector b) => Add(a, b);

    public static IntegerVector operator -(IntegerVector a, IntegerVector b) => Subtract(a, b);

    public static IntegerVector operator *(IntegerVector a, IntegerVector b) => Multiply(a, b);

    public static IntegerVector operator /(IntegerVector a, IntegerVector b) => Divide(a, b);

    public static BoolVector operator >(IntegerVector a, IntegerVector b)
    {
        var length = BroadcastLength(a, b);
        var result = new bool[length];

        for (var i = 0; i < length; i++)
        {
            result[i] = a.BroadcastAt(i) > b.BroadcastAt(i);
        }

        return BoolVector.FromOwnedArray(result);
    }

    public static BoolVector operator <(IntegerVector a, IntegerVector b)
    {
        var length = BroadcastLength(a, b);
        var result = new bool[length];

        for (var i = 0; i < length; i++)
        {
            result[i] = a.BroadcastAt(i) < b.BroadcastAt(i);
        }

        return BoolVector.FromOwnedArray(result);
    }

    public static BoolVector operator >=(IntegerVector a, IntegerVector b)
    {
        var length = BroadcastLength(a, b);
        var result = new bool[length];

        for (var i = 0; i < length; i++)
        {
            result[i] = a.BroadcastAt(i) >= b.BroadcastAt(i);
        }

        return BoolVector.FromOwnedArray(result);
    }

    public static BoolVector operator <=(IntegerVector a, IntegerVector b)
    {
        var length = BroadcastLength(a, b);
        var result = new bool[length];

        for (var i = 0; i < length; i++)
        {
            result[i] = a.BroadcastAt(i) <= b.BroadcastAt(i);
        }

        return BoolVector.FromOwnedArray(result);
    }

    public static bool operator ==(IntegerVector? a, IntegerVector? b) => Equals(a, b);
    public static bool operator !=(IntegerVector? a, IntegerVector? b) => !Equals(a, b);

    private static void ValidateBounds(IntegerVector? minimum, IntegerVector? maximum, int? length = null, int? dimension = null)
    {
        if (length is not null)
        {
            if (minimum is not null && maximum is not null)
            {
                if (!AreBroadcastableTo(length.Value, minimum, maximum))
                    throw new ArgumentException($"Bounds must be of length 1 or match input length ({length}).");
            }
            else if (minimum is not null && !AreBroadcastableTo(length.Value, minimum))
            {
                throw new ArgumentException($"Min vector must be of length 1 or match input length ({length}).", nameof(minimum));
            }
            else if (maximum is not null && !AreBroadcastableTo(length.Value, maximum))
            {
                throw new ArgumentException($"Max vector must be of length 1 or match input length ({length}).", nameof(maximum));
            }
        }

        if (dimension is not null)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(dimension.Value);
            if (length is not null)
                ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(dimension.Value, length.Value);
            if (minimum is not null && minimum.Count != 1 && dimension >= minimum.Count)
                throw new ArgumentOutOfRangeException(nameof(dimension), "Dimension must be within the minimum bounds vector or minimum must be scalar.");
            if (maximum is not null && maximum.Count != 1 && dimension >= maximum.Count)
                throw new ArgumentOutOfRangeException(nameof(dimension), "Dimension must be within the maximum bounds vector or maximum must be scalar.");
        }

        if (minimum is null || maximum is null)
            return;

        var broadcastLength = dimension is not null ? 1 : BroadcastLength(minimum, maximum);
        for (var i = 0; i < broadcastLength; i++)
        {
            var index = dimension ?? i;
            if (minimum.BroadcastAt(index) > maximum.BroadcastAt(index))
                throw new ArgumentException("Minimum values must be less than or equal to maximum values.");
        }
    }
}
