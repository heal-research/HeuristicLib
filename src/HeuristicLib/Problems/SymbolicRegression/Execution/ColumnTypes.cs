using HEAL.HeuristicLib.MachineLearning;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>The types of the columns that a formula can read.</summary>
/// <param name="schema">All columns. Those that a formula cannot read have no type.</param>
internal sealed class ColumnTypes(DataSchema schema)
{
    private readonly Dictionary<string, ExpressionType> typeByName = schema.Columns
        .Where(column => TypeRules.FindColumnProblem(schema, column.Name) is null)
        .ToDictionary(column => column.Name, column => ExpressionType.Of(schema, column), StringComparer.Ordinal);

    internal ExpressionType? Find(string name) => typeByName.TryGetValue(name, out var type) ? type : null;

    /// <inheritdoc cref="ExpressionType.GetCategories"/>
    internal ValueArray<string> GetCategories(ExpressionType type) => type.GetCategories(schema);
}
