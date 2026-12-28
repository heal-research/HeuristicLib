using HEAL.HeuristicLib.Representations;

namespace HEAL.HeuristicLib.RealVectors;

public record BoundedRealVectorSearchSpace : SearchSpace<RealVector>
{
    public int Length { get; }
    public RealVector Minimum { get; }
    public RealVector Maximum { get; }
    internal bool HasFiniteBounds { get; }

    public BoundedRealVectorSearchSpace(int length, double minimum, double maximum) : this(length, [minimum], [maximum]) { }

    public BoundedRealVectorSearchSpace(int length, RealVector minimum, RealVector maximum)
    {
        ThrowIfInvalidBounds(length, minimum, maximum);
        Length = length;
        Minimum = minimum;
        Maximum = maximum;
        HasFiniteBounds = AreAllFinite(minimum) && AreAllFinite(maximum);
    }

    public override bool Contains(RealVector candidate)
    {
        if (candidate.Count != Length)
            return false;

        for (var i = 0; i < Length; i++)
        {
            var value = candidate[i];
            // Both comparisons must succeed so that NaN is outside the space.
            if (!(value >= GetMinimum(i) && value <= GetMaximum(i)))
                return false;
        }

        return true;
    }

    /// <remarks>
    /// Invariants are read during validation, never during a run.
    /// </remarks>
    public override ValueArray<ICandidateInvariant<RealVector>> Invariants =>
        [new RealVectorLength(Length), new RealVectorBounds(Minimum, Maximum)];

    public double GetMinimum(int dim) => Minimum.BroadcastAt(dim);
    public double GetMaximum(int dim) => Maximum.BroadcastAt(dim);

    /// <summary>
    /// Returns whether bounds can describe a search space of the given length. Use it to branch on the answer; use
    /// <see cref="ThrowIfInvalidBounds"/> to reject invalid bounds.
    /// </summary>
    /// <remarks>
    /// Each bound has length 1, applying to every coordinate, or the given length, also for a length of zero. No bound
    /// is <c>NaN</c>, and no minimum exceeds its maximum at an existing coordinate, so a zero-length space accepts bounds
    /// in either order. Infinite bounds are accepted. The constructor applies the same rule.
    /// </remarks>
    public static bool AreValidBounds(int length, RealVector minimum, RealVector maximum)
    {
        return FindBoundsViolation(length, minimum, maximum, requireFinite: false) is null;
    }

    /// <summary>
    /// Throws when bounds cannot describe a search space of the given length, by the rule of
    /// <see cref="AreValidBounds"/>. Use it in an operator overload that takes bounds directly rather than a search space,
    /// before drawing randomness.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// A bound has another length, contains <c>NaN</c>, or a minimum exceeds its maximum. The exception names the bound.
    /// </exception>
    public static void ThrowIfInvalidBounds(int length, RealVector minimum, RealVector maximum)
    {
        ThrowIfViolated(FindBoundsViolation(length, minimum, maximum, requireFinite: false));
    }

    /// <summary>
    /// Returns whether bounds are valid by the rule of <see cref="AreValidBounds"/> and also finite. Operators that
    /// sample within the bounds or scale by their width need finite bounds, while a search space may be unbounded.
    /// </summary>
    public static bool AreValidFiniteBounds(int length, RealVector minimum, RealVector maximum)
    {
        return FindBoundsViolation(length, minimum, maximum, requireFinite: true) is null;
    }

    /// <summary>
    /// Throws unless bounds are valid finite bounds, by the rule of <see cref="AreValidFiniteBounds"/>. Use it in an
    /// operator overload that takes bounds directly and needs them finite, before drawing randomness.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// A bound has another length, contains <c>NaN</c> or an infinity, or a minimum exceeds its maximum. The exception
    /// names the bound.
    /// </exception>
    public static void ThrowIfInvalidFiniteBounds(int length, RealVector minimum, RealVector maximum)
    {
        ThrowIfViolated(FindBoundsViolation(length, minimum, maximum, requireFinite: true));
    }

    private static void ThrowIfViolated((string Message, string ParamName)? violation)
    {
        if (violation is (var message, var paramName))
            throw new ArgumentException(message, paramName);
    }

    // The bounds rules, shared by the checks and the guards: the first violation found or null.
    private static (string Message, string ParamName)? FindBoundsViolation(int length, RealVector minimum, RealVector maximum, bool requireFinite)
    {
        if (!Vector.AreBroadcastableTo(length, minimum))
            return ("The minimum must have length 1 or match the length.", nameof(minimum));
        if (!Vector.AreBroadcastableTo(length, maximum))
            return ("The maximum must have length 1 or match the length.", nameof(maximum));

        var minSpan = minimum.AsSpan();
        var maxSpan = maximum.AsSpan();
        var minNonFinite = false;
        for (var i = 0; i < minSpan.Length; i++)
        {
            var value = minSpan[i];
            if (double.IsNaN(value))
                return ("The minimum must not be NaN.", nameof(minimum));
            if (requireFinite && !double.IsFinite(value))
                minNonFinite = true;
        }

        var maxNonFinite = false;
        for (var i = 0; i < maxSpan.Length; i++)
        {
            var value = maxSpan[i];
            if (double.IsNaN(value))
                return ("The maximum must not be NaN.", nameof(maximum));
            if (requireFinite && !double.IsFinite(value))
                maxNonFinite = true;
        }

        if (minNonFinite)
            return ("The minimum must be finite.", nameof(minimum));
        if (maxNonFinite)
            return ("The maximum must be finite.", nameof(maximum));

        for (var i = 0; i < length; i++)
        {
            var minVal = minSpan.Length == 1 ? minSpan[0] : minSpan[i];
            var maxVal = maxSpan.Length == 1 ? maxSpan[0] : maxSpan[i];
            if (minVal > maxVal)
                return ($"The minimum exceeds the maximum at coordinate {i}.", nameof(minimum));
        }

        return null;
    }

    private static bool AreAllFinite(RealVector vector)
    {
        var span = vector.AsSpan();
        for (var i = 0; i < span.Length; i++)
        {
            if (!double.IsFinite(span[i]))
                return false;
        }

        return true;
    }

    // The rule for sampling within this space: any override is a finite bound inside this space's bounds, and the
    // effective bounds are valid finite bounds. A bound left null is taken from this space and needs no containment
    // check. Returns the first violation found or null: the minimum override's, the maximum override's, then
    // the effective bounds'.
    internal (string Message, string ParamName)? FindSamplingBoundsViolation(RealVector? minimum, RealVector? maximum)
    {
        if (minimum is null && maximum is null)
        {
            if (HasFiniteBounds)
                return null;
            return FindBoundsViolation(Length, Minimum, Maximum, requireFinite: true);
        }

        if (minimum is not null && FindSamplingBoundViolation(minimum, nameof(minimum)) is string minimumViolation)
            return (minimumViolation, nameof(minimum));
        if (maximum is not null && FindSamplingBoundViolation(maximum, nameof(maximum)) is string maximumViolation)
            return (maximumViolation, nameof(maximum));
        return FindBoundsViolation(Length, minimum ?? Minimum, maximum ?? Maximum, requireFinite: true);
    }

    // The part of the sampling rule one override meets on its own, so that each override can be reported by itself.
    // Returns the message of the first violation found, or null.
    internal string? FindSamplingBoundViolation(RealVector bound, string name)
    {
        if (!Vector.AreBroadcastableTo(Length, bound))
            return $"The {name} must have length 1 or match the length.";
        if (!bound.All(double.IsFinite))
            return $"The {name} must be finite.";
        for (var i = 0; i < Length; i++)
        {
            var value = bound.BroadcastAt(i);
            if (value < GetMinimum(i))
                return $"The {name} must not be below the search space minimum.";
            if (value > GetMaximum(i))
                return $"The {name} must not exceed the search space maximum.";
        }

        return null;
    }
}
