using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Encodings.Vectors;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Encodings.IntegerVectors;

public record IntegerVectorSearchSpace : SearchSpace<IntegerVector>
{
    public IntegerVectorSearchSpace(int Length, IntegerVector Minimum, IntegerVector Maximum)
    {
        ThrowIfInvalidBounds(Length, Minimum, Maximum);
        this.Length = Length;
        this.Minimum = Minimum;
        this.Maximum = Maximum;
    }

    public int Length { get; }
    public IntegerVector Minimum { get; }
    public IntegerVector Maximum { get; }

    public override bool Contains(IntegerVector candidate)
    {
        if (candidate.Count != Length)
            return false;

        for (var i = 0; i < Length; i++)
        {
            var value = candidate[i];
            if (value < GetMinimum(i) || value > GetMaximum(i))
                return false;
        }

        return true;
    }

    public static implicit operator BoundedRealVectorSearchSpace(IntegerVectorSearchSpace integerVectorSpace) =>
        new(integerVectorSpace.Length, integerVectorSpace.Minimum, integerVectorSpace.Maximum);

    public int GetMinimum(int dim) => Minimum.Count == 1 ? Minimum[0] : Minimum[dim];
    public int GetMaximum(int dim) => Maximum.Count == 1 ? Maximum[0] : Maximum[dim];

    /// <summary>
    /// Returns whether bounds can describe a search space of the given length. Use it to branch on the answer; use
    /// <see cref="ThrowIfInvalidBounds"/> to reject invalid bounds.
    /// </summary>
    /// <remarks>
    /// Each bound has length 1, applying to every coordinate, or the given length, also for a length of zero. No minimum
    /// exceeds its maximum at an existing coordinate, so a zero-length space accepts bounds in either order. The
    /// constructor applies the same rule.
    /// </remarks>
    public static bool AreValidBounds(int length, IntegerVector minimum, IntegerVector maximum)
    {
        return FindBoundsViolation(length, minimum, maximum) is null;
    }

    /// <summary>
    /// Throws when bounds cannot describe a search space of the given length, by the rule of
    /// <see cref="AreValidBounds"/>. Use it in an operator overload that takes bounds directly rather than a search space,
    /// before drawing randomness.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// A bound has another length, or a minimum exceeds its maximum. The exception names the bound.
    /// </exception>
    public static void ThrowIfInvalidBounds(int length, IntegerVector minimum, IntegerVector maximum)
    {
        var violation = FindBoundsViolation(length, minimum, maximum);
        if (violation is not null)
            throw violation;
    }

    // The bounds rule, shared by the check and the guard: the first violation found, unthrown, or null.
    private static ArgumentException? FindBoundsViolation(int length, IntegerVector minimum, IntegerVector maximum)
    {
        if (!Vector.AreBroadcastableTo(length, minimum))
            return new ArgumentException("The minimum must have length 1 or match the length.", nameof(minimum));
        if (!Vector.AreBroadcastableTo(length, maximum))
            return new ArgumentException("The maximum must have length 1 or match the length.", nameof(maximum));
        for (var i = 0; i < length; i++)
        {
            if (minimum[minimum.Count == 1 ? 0 : i] > maximum[maximum.Count == 1 ? 0 : i])
                return new ArgumentException($"The minimum exceeds the maximum at coordinate {i}.", nameof(minimum));
        }

        return null;
    }
}
