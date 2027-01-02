using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>The type of the value that a formula or a part of it has in one row. The default is one <see cref="double"/>.</summary>
/// <param name="DType">The type of a single element.</param>
/// <param name="Shape">The shape of the value in one row, such as <c>[]</c> for a number and <c>[64]</c> for a vector.</param>
public readonly record struct ExpressionType(DType DType = DType.Float64, ArrayShape Shape = default)
{
    // A search copies and compares many types, so a category refers to its names instead of holding them. Nobody outside of the
    // library sees it, because it means nothing without the schema.
    private int FirstColumn { get; init; }

    /// <summary>Whether the elements are numbers, with which a formula can calculate.</summary>
    internal bool IsNumeric => DType is DType.Float64 or DType.Int32;

    /// <summary>Whether a formula can give the value. A category only chooses between others.</summary>
    internal bool IsResult => DType != DType.Category;

    /// <summary>Returns the type of a column. Two columns with the same list of categories have the same type.</summary>
    internal static ExpressionType Of(DataSchema schema, ColumnSchema column)
    {
        return new ExpressionType(column.DType, column.Shape) { FirstColumn = column.DType == DType.Category ? FindFirstColumn(schema, column.Categories) : 0 };
    }

    // On its own, because the lambda would allocate for every other column as well.
    private static int FindFirstColumn(DataSchema schema, ValueArray<string> categories)
    {
        return schema.Columns.Index().First(entry => entry.Item.Categories == categories).Index;
    }

    /// <summary>Returns the names of all categories that a value can have, or nothing for other types.</summary>
    /// <param name="schema">The schema from which the type comes.</param>
    internal ValueArray<string> GetCategories(DataSchema schema) => DType == DType.Category ? schema.Columns[FirstColumn].Categories : [];

    /// <summary>Returns the type as a symbol from outside of the library sees it.</summary>
    internal ExpressionType WithoutColumn() => this with { FirstColumn = 0 };

    /// <inheritdoc cref="WithoutColumn"/>
    internal static ReadOnlySpan<ExpressionType> WithoutColumns(ReadOnlySpan<ExpressionType> types)
    {
        foreach (var type in types)
        {
            if (type.FirstColumn != 0)
                return Array.ConvertAll(types.ToArray(), entry => entry.WithoutColumn());
        }

        return types;
    }

    /// <summary>Returns the element type, followed by the shape of an array, such as <c>Float64[64]</c>.</summary>
    public override string ToString() => Shape.Rank == 0 ? $"{DType}" : $"{DType}{Shape}";
}
