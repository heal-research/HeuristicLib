using System.Numerics;

namespace HEAL.HeuristicLib.Numerics;

/// <summary>
/// One operand of an operation, which is either a single value or a span of values.
/// </summary>
/// <remarks>
/// A single value arises when a constant subexpression folded, so an expression evaluated over many rows still
/// carries operands that are the same in every row. Keeping the two apart lets an operation use the broadcast form
/// that avoids expanding one value into a whole span.
/// </remarks>
internal readonly ref struct Operand
{
    private readonly ReadOnlySpan<double> vector;
    private readonly double scalar;

    private Operand(double scalar)
    {
        this.scalar = scalar;
        vector = default;
        IsScalar = true;
    }

    private Operand(ReadOnlySpan<double> vector)
    {
        this.vector = vector;
        scalar = default;
        IsScalar = false;
    }

    public bool IsScalar { get; }

    public double Scalar => scalar;

    public ReadOnlySpan<double> Span => vector;

    public double this[int index] => IsScalar ? scalar : vector[index];

    /// <summary>Returns the values of the rows from an index on, which are equal for a single value.</summary>
    public Vector<double> GetVector(int index)
    {
        return IsScalar ? new Vector<double>(scalar) : new Vector<double>(vector.Slice(index));
    }

    public static Operand FromScalar(double value) => new(value);

    public static Operand FromSpan(ReadOnlySpan<double> values) => new(values);
}
