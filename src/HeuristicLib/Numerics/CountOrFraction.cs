using System.Globalization;

namespace HEAL.HeuristicLib.Numerics;

/// <summary>
/// Holds either an integer count or a fractional value. An <see cref="int"/> converts to a count and a
/// <see cref="double"/> to a fraction, so <c>1</c> and <c>1.0</c> are distinct values.
/// </summary>
/// <remarks>
/// The type gives neither case a meaning or a valid range. Each setting that takes it documents what a count and a
/// fraction mean there. This hand-written value stands in for a future C# union type (issue #15). The default value
/// is a count of zero.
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
