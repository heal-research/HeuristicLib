using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Tells where the values of the variables are if one row is a list of numbers without names.</summary>
internal sealed class PlainNumberLayout
{
    private PlainNumberLayout(long rowLength, ImmutableArray<long> offsets)
    {
        RowLength = rowLength;
        Offsets = offsets;
    }

    /// <summary>How many numbers one row has, also those that the expression does not read.</summary>
    internal long RowLength { get; }

    /// <summary>The position of the first number of each variable.</summary>
    internal ImmutableArray<long> Offsets { get; }

    /// <exception cref="InvalidOperationException">A column has another element type than <see cref="double"/>.</exception>
    internal static PlainNumberLayout Create(DataSchema columns, IReadOnlyList<VariableReference> variables)
    {
        var offsets = new long[variables.Count];
        var rowLength = 0L;
        foreach (var column in columns.Columns)
        {
            if (column.DType != DType.Float64)
            {
                throw new InvalidOperationException(
                    $"Column '{column.Name}' has elements of type {column.DType}, but plain numbers are Float64. Evaluate a table instead.");
            }

            for (var i = 0; i < offsets.Length; i++)
            {
                if (string.Equals(variables[i].Name, column.Name, StringComparison.Ordinal))
                    offsets[i] = rowLength;
            }

            rowLength += column.Shape.ElementCount;
        }

        return new PlainNumberLayout(rowLength, [.. offsets]);
    }
}
