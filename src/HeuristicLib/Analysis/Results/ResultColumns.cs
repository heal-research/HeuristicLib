using HEAL.HeuristicLib.Configuration;

namespace HEAL.HeuristicLib;

/// <summary>Creates the columns of a published table from functions that read a value from a row.</summary>
/// <remarks>The functions run on the thread that reads the table, also while the run continues.</remarks>
public sealed class ResultColumns<TRow>
{
    private readonly ObjectiveDirections problemObjective;

    internal ResultColumns(ObjectiveDirections problemObjective)
    {
        this.problemObjective = problemObjective;
    }

    public ResultColumn<TRow> Integer(string name, Func<TRow, long> read)
    {
        return new(new(name, ResultColumnType.Integer), rows => new ResultColumnData.Integers([.. rows.Select(read)]));
    }

    /// <param name="name">Unique within the table.</param>
    /// <param name="read">Reads the value of a row.</param>
    /// <param name="direction">Which direction is better, for an objective value.</param>
    public ResultColumn<TRow> Real(string name, Func<TRow, double> read, ObjectiveDirection? direction = null)
    {
        return new(new(name, ResultColumnType.Real, direction), rows => new ResultColumnData.Reals([.. rows.Select(read)]));
    }

    /// <param name="name">Unique within the table.</param>
    /// <param name="read">Reads the value of a row.</param>
    /// <param name="format">Tells a client how to read the text, such as <c>infix</c>.</param>
    public ResultColumn<TRow> Text(string name, Func<TRow, string> read, string? format = null)
    {
        return new(new(name, ResultColumnType.Text, Format: format), rows => new ResultColumnData.Texts([.. rows.Select(read)]));
    }

    /// <summary>A column of values with a stored form, such as candidates.</summary>
    /// <param name="name">Unique within the table.</param>
    /// <param name="read">Reads the value of a row.</param>
    /// <param name="converter">Stores a value, such as <see cref="PermutationConverter"/>.</param>
    /// <param name="format">Tells a client how to read the value. By default the name of its type, such as <c>Permutation</c>.</param>
    public ResultColumn<TRow> Structured<TValue>(string name, Func<TRow, TValue> read, IConfigurationValueConverter<TValue> converter,
        string? format = null)
    {
        // The name of a generic type ends with the number of its type arguments, such as ValueArray`1.
        return new(new(name, ResultColumnType.Structured, Format: format ?? typeof(TValue).Name.Split('`')[0]),
            rows => new ResultColumnData.Structured([.. rows.Select(row => converter.Encode(read(row)))]));
    }

    /// <summary>
    /// One column for each objective, with its direction. A single objective has the plain name, several have <c>name-1</c>,
    /// <c>name-2</c> and so on.
    /// </summary>
    /// <param name="name">The name, or its beginning if there are several objectives.</param>
    /// <param name="read">Reads the objective vector of a row.</param>
    /// <param name="objective">The directions of these vectors, if they are not those of the problem.</param>
    public IReadOnlyList<ResultColumn<TRow>> Objectives(string name, Func<TRow, ObjectiveVector> read,
        ObjectiveDirections? objective = null)
    {
        var directions = (objective ?? problemObjective).Directions;
        return directions
            .Select((direction, index) => Real(directions.Length == 1 ? name : $"{name}-{index + 1}", row => read(row)[index], direction))
            .ToArray();
    }
}

/// <summary>A column of a published table with the function that reads its values. <see cref="ResultColumns{TRow}"/> creates it.</summary>
public sealed class ResultColumn<TRow>
{
    private readonly Func<ValueArray<TRow>, ResultColumnData> read;

    internal ResultColumn(ResultColumn description, Func<ValueArray<TRow>, ResultColumnData> read)
    {
        Description = description;
        this.read = read;
    }

    internal ResultColumn Description { get; }

    internal ResultColumnData Read(ValueArray<TRow> rows) => read(rows);
}
