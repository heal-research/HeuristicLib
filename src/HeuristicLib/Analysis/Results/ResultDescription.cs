namespace HEAL.HeuristicLib;

/// <summary>What is known about a published result before the run starts.</summary>
/// <param name="Name">Unique among the results of a run.</param>
/// <param name="Columns">The columns in the order of <see cref="ResultPage.Columns"/>.</param>
public sealed record ResultDescription(string Name, ValueArray<ResultColumn> Columns);

/// <summary>Describes one column of a published result.</summary>
/// <param name="Name">Unique within its table.</param>
/// <param name="Type">Which <see cref="ResultColumnData"/> holds the values.</param>
/// <param name="Direction">Which direction is better, for a column that holds an objective value.</param>
/// <param name="Format">How to read a text or a structured value, such as <c>infix</c> or <c>Permutation</c>.</param>
public sealed record ResultColumn(string Name, ResultColumnType Type, ObjectiveDirection? Direction = null, string? Format = null);

public enum ResultColumnType
{
    Integer,
    Real,
    Text,

    /// <summary>A <see cref="Configuration.ConfigurationValue"/>, such as the sequence of numbers that stores a candidate.</summary>
    Structured
}
