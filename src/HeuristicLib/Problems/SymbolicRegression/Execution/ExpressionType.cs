using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>The type of the value that a formula or a part of it has in one row. The default is one <see cref="double"/>.</summary>
/// <param name="DType">The type of a single element.</param>
/// <param name="Shape">The shape of the value in one row, such as <c>[]</c> for a number and <c>[64]</c> for a vector.</param>
public readonly record struct ExpressionType(DType DType = DType.Float64, ArrayShape Shape = default)
{
    /// <summary>Returns the element type, followed by the shape of an array, such as <c>Float64[64]</c>.</summary>
    public override string ToString() => Shape.Rank == 0 ? $"{DType}" : $"{DType}{Shape}";
}
