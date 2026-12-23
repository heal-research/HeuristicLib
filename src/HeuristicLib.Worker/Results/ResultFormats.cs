using System.Text.Json.Serialization;

namespace HEAL.HeuristicLib.Worker;

public enum ColumnType
{
    Integer,
    Real
}

/// <param name="Name">The name of the column, unique within its table.</param>
/// <param name="Type">The type of every value in the column.</param>
/// <param name="Objective">Which direction is better, for a column that holds an objective value.</param>
public sealed record ResultColumn(string Name, ColumnType Type, ObjectiveDirection? Objective = null);

/// <summary>What is known about a table before the run.</summary>
public sealed record TableDescription(string Name, ValueArray<ResultColumn> Columns);

/// <summary>A result that a client can read in one of two kinds. The <c>kind</c> field tells them apart.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(ResultTable), "table")]
[JsonDerivedType(typeof(ResultValue), "value")]
public abstract record Result(string Name);

/// <summary>Rows of numbers under typed columns, such as a quality curve.</summary>
public sealed record ResultTable(string Name, ValueArray<ResultColumn> Columns, ValueArray<ValueArray<object>> Rows) : Result(Name);

/// <summary>One item whose <see cref="Type"/> tells a client how to show it. Both values are null until the run has found one.</summary>
public sealed record ResultValue(
    string Name,
    string Type,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] object? Value,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] ValueArray<double>? Quality) : Result(Name)
{
    /// <summary>The name of the result with the best candidate, which every run has.</summary>
    public const string BestSolution = "best-solution";
}
