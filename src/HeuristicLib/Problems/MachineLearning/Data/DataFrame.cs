using System.Diagnostics.CodeAnalysis;
using System.Numerics.Tensors;

namespace HEAL.HeuristicLib.MachineLearning;

public sealed partial class DataFrame
{
    private readonly ImmutableArray<Series> columns;
    private readonly Dictionary<string, int> columnIndexByName;

    public DataFrame(IEnumerable<Series> columns)
    {
        this.columns = columns.ToImmutableArray();
        columnIndexByName = new Dictionary<string, int>(this.columns.Length, StringComparer.Ordinal);

        for (var i = 0; i < this.columns.Length; i++)
        {
            var column = this.columns[i];
            if (!columnIndexByName.TryAdd(column.Name, i))
                throw new ArgumentException($"Series '{column.Name}' is specified more than once.", nameof(columns));

            if (i == 0)
            {
                RowCount = column.Count;
            }
            else if (column.Count != RowCount)
            {
                throw new ArgumentException($"Series '{column.Name}' has {column.Count} rows but the data frame has {RowCount} rows.", nameof(columns));
            }
        }
    }

    /// <summary>Creates a data frame without columns, such as the inputs of a model that uses no variable.</summary>
    public DataFrame(int rowCount)
        : this([])
    {
        ArgumentOutOfRangeException.ThrowIfNegative(rowCount);
        RowCount = rowCount;
    }

    public int RowCount { get; }
    public int ColumnCount => columns.Length;
    public IReadOnlyList<Series> Columns => columns;

    /// <summary>The columns in order, without their values and the number of rows.</summary>
    public DataSchema Schema => new([.. columns.Select(column => column.Schema)]);

    public Series this[string name] =>
        columnIndexByName.TryGetValue(name, out var index)
            ? columns[index]
            : throw new KeyNotFoundException($"No series named '{name}' exists.");

    public Series this[int index] => columns[index];

    public Series<T> Get<T>(string name)
        where T : notnull
    {
        return this[name].As<T>();
    }

    /// <summary>Returns a view of a whole column. Its first axis counts the rows.</summary>
    public ReadOnlyTensorSpan<T> GetArray<T>(string name)
        where T : notnull
    {
        return Get<T>(name).GetArray();
    }

    public bool TryGet(string name, [NotNullWhen(true)] out Series? series)
    {
        if (columnIndexByName.TryGetValue(name, out var index))
        {
            series = columns[index];
            return true;
        }

        series = null;
        return false;
    }

    public bool TryGet<T>(string name, [NotNullWhen(true)] out Series<T>? series)
        where T : notnull
    {
        if (TryGet(name, out var candidate) && candidate is Series<T> typedSeries)
        {
            series = typedSeries;
            return true;
        }

        series = null;
        return false;
    }

    /// <summary>Gets a view of a whole column, unless the column is missing or has another element type.</summary>
    public bool TryGetArray<T>(string name, out ReadOnlyTensorSpan<T> array)
        where T : notnull
    {
        if (TryGet<T>(name, out var series))
        {
            array = series.GetArray();
            return true;
        }

        array = default;
        return false;
    }

    public static DataFrame FromMatrix<T>(IReadOnlyList<string> names, T[,] values)
        where T : notnull
    {
        var columnCount = values.GetLength(1);
        if (names.Count != columnCount)
            throw new ArgumentException("Series names must match the number of matrix columns.", nameof(names));

        var rowCount = values.GetLength(0);
        if (columnCount == 0)
            return new DataFrame(rowCount);

        var columns = new Series[columnCount];
        for (var column = 0; column < columnCount; column++)
        {
            var columnValues = new T[rowCount];
            for (var row = 0; row < rowCount; row++)
                columnValues[row] = values[row, column];

            columns[column] = Series<T>.FromOwnedArray(names[column], columnValues);
        }

        return new DataFrame(columns);
    }
}
