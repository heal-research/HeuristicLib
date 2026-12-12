using HEAL.HeuristicLib.Encodings.Vectors;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Encodings.RealVectors;

public record BoundedRealVectorSearchSpace : SearchSpace<RealVector>
{
    public int Length { get; }
    public RealVector Minimum { get; }
    public RealVector Maximum { get; }

    public BoundedRealVectorSearchSpace(int length, double minimum, double maximum) : this(length, [minimum], [maximum]) { }

    public BoundedRealVectorSearchSpace(int length, RealVector minimum, RealVector maximum)
    {
        ThrowIfInvalidBounds(length, minimum, maximum);
        Length = length;
        Minimum = minimum;
        Maximum = maximum;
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

    public double GetMinimum(int dim) => Minimum.Count == 1 ? Minimum[0] : Minimum[dim];
    public double GetMaximum(int dim) => Maximum.Count == 1 ? Maximum[0] : Maximum[dim];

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

    private static void ThrowIfViolated(ArgumentException? violation)
    {
        if (violation is not null)
            throw violation;
    }

    // The bounds rules, shared by the checks and the guards: the first violation found, unthrown, or null.
    internal static ArgumentException? FindBoundsViolation(int length, RealVector minimum, RealVector maximum, bool requireFinite)
    {
        if (!Vector.AreBroadcastableTo(length, minimum))
            return new ArgumentException("The minimum must have length 1 or match the length.", nameof(minimum));
        if (!Vector.AreBroadcastableTo(length, maximum))
            return new ArgumentException("The maximum must have length 1 or match the length.", nameof(maximum));
        if (minimum.Contains(double.NaN))
            return new ArgumentException("The minimum must not be NaN.", nameof(minimum));
        if (maximum.Contains(double.NaN))
            return new ArgumentException("The maximum must not be NaN.", nameof(maximum));
        if (requireFinite && !minimum.All(double.IsFinite))
            return new ArgumentException("The minimum must be finite.", nameof(minimum));
        if (requireFinite && !maximum.All(double.IsFinite))
            return new ArgumentException("The maximum must be finite.", nameof(maximum));
        for (var i = 0; i < length; i++)
        {
            if (minimum[minimum.Count == 1 ? 0 : i] > maximum[maximum.Count == 1 ? 0 : i])
                return new ArgumentException($"The minimum exceeds the maximum at coordinate {i}.", nameof(minimum));
        }

        return null;
    }

    // The rule for sampling within this space: any override is a finite bound inside this space's bounds, and the
    // effective bounds are valid finite bounds. A bound left null is taken from this space and needs no containment
    // check. Returns the first violation found, unthrown, or null: the minimum override's, the maximum override's, then
    // the effective bounds'.
    internal ArgumentException? FindSamplingBoundsViolation(RealVector? minimum, RealVector? maximum)
    {
        if (minimum is not null && FindSamplingBoundViolation(minimum, nameof(minimum)) is string minimumViolation)
            return new ArgumentException(minimumViolation, nameof(minimum));
        if (maximum is not null && FindSamplingBoundViolation(maximum, nameof(maximum)) is string maximumViolation)
            return new ArgumentException(maximumViolation, nameof(maximum));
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
            var value = bound[bound.Count == 1 ? 0 : i];
            if (value < GetMinimum(i))
                return $"The {name} must not be below the search space minimum.";
            if (value > GetMaximum(i))
                return $"The {name} must not exceed the search space maximum.";
        }

        return null;
    }
}
