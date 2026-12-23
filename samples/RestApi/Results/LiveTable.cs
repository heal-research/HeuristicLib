namespace HEAL.HeuristicLib.Samples.RestApi;

/// <summary>A table that a run appends to while clients read it.</summary>
/// <remarks>
/// A client keeps its place as a row number. This requires a result that only appends, so <c>TraceRetention.LatestOnly</c>
/// does not fit: it replaces the row that a client has already read.
/// </remarks>
/// <param name="name">The name of the result.</param>
/// <param name="columns">The columns of every row.</param>
/// <param name="count">Reads the current number of rows without copying them.</param>
/// <param name="read">Reads the rows from the given row number on.</param>
public sealed class LiveTable(string name, ValueArray<ResultColumn> columns, Func<int> count, Func<int, ValueArray<ValueArray<object>>> read)
{
    public string Name => name;

    public int Count => count();

    public ValueArray<ValueArray<object>> RowsFrom(int first) => read(first);

    public ResultTable Snapshot() => new(name, columns, read(0));
}
