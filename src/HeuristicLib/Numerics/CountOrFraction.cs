using System.Globalization;

namespace HEAL.HeuristicLib.Numerics;

/// <summary>
/// Holds either an integer count or a fractional value. An <see cref="int"/> converts to a count and a
/// <see cref="double"/> to a fraction, so <c>1</c> and <c>1.0</c> are distinct values.
/// </summary>
/// <remarks>
/// The type gives neither case a meaning or a valid range. Each setting that takes it documents what a count and a
/// fraction mean there. A setting whose fraction is a share of a known count uses <see cref="ToCount"/>. This
/// hand-written value stands in for a future C# union type (issue #15). The default value is a count of zero.
/// </remarks>
public readonly record struct CountOrFraction
{
    private readonly int count;
    private readonly double fraction;

    private CountOrFraction(int count)
    {
        this.count = count;
    }

    private CountOrFraction(double fraction)
    {
        this.fraction = fraction;
        IsFraction = true;
    }

    /// <summary>Gets whether this value is a fraction.</summary>
    public bool IsFraction { get; }

    /// <summary>Gets whether this value is a count.</summary>
    public bool IsCount => !IsFraction;

    /// <summary>Gets the count, or <see langword="null"/> when this value is a fraction.</summary>
    public int? Count => IsFraction ? null : count;

    /// <summary>Gets the fraction, or <see langword="null"/> when this value is a count.</summary>
    public double? Fraction => IsFraction ? fraction : null;

    /// <summary>Creates a count. The value is not validated; the consuming setting defines the valid range.</summary>
    public static CountOrFraction FromCount(int count) => new(count);

    /// <summary>Creates a fraction. The value is not validated; the consuming setting defines the valid range.</summary>
    public static CountOrFraction FromFraction(double fraction) => new(fraction);

    /// <summary>
    /// Returns the count this value stands for when a fraction is a share of <paramref name="referenceCount"/>. A count is
    /// returned unchanged. A share is rounded up, so every positive fraction gives at least one.
    /// </summary>
    /// <remarks>
    /// Rounding up ignores a relative error of 1e-12, so <c>0.07</c> of 100 is 7 although the product in binary lies above
    /// 7. A fraction of zero, a negative one and <c>NaN</c> give zero, and so does every fraction of zero elements. A fraction
    /// above <c>1.0</c> gives a multiple of <paramref name="referenceCount"/>. A share above <see cref="int.MaxValue"/>,
    /// such as an infinite one, gives <see cref="int.MaxValue"/>. The result is not limited to
    /// <paramref name="referenceCount"/>, and a negative count stays negative. A setting that is not zero for some reference
    /// count is not zero for a reference count of one either, so validation can check for that without the actual count.
    /// </remarks>
    /// <param name="referenceCount">The number of elements that the fraction <c>1.0</c> stands for.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="referenceCount"/> is negative.</exception>
    public int ToCount(int referenceCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(referenceCount);
        if (IsCount)
            return count;

        // The comparison is false for NaN.
        if (!(fraction > 0) || referenceCount == 0)
            return 0;

        const double roundingTolerance = 1e-12;
        var share = Math.Ceiling(fraction * referenceCount * (1 - roundingTolerance));
        return (int)Math.Clamp(share, 1, int.MaxValue);
    }

    public static implicit operator CountOrFraction(int count) => FromCount(count);

    public static implicit operator CountOrFraction(double fraction) => FromFraction(fraction);

    /// <summary>
    /// Formats a count as an integer and a fraction as a floating-point number, so <c>1</c> and <c>1.0</c> stay distinct.
    /// </summary>
    public override string ToString()
    {
        if (!IsFraction)
            return count.ToString(CultureInfo.InvariantCulture);

        var text = fraction.ToString("R", CultureInfo.InvariantCulture);
        return double.IsFinite(fraction) && !text.Contains('.') && !text.Contains('E') ? text + ".0" : text;
    }
}
