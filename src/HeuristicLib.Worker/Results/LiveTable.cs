namespace HEAL.HeuristicLib.Worker;

/// <summary>A table that a run appends to while the program sends its rows.</summary>
/// <remarks>
/// The program remembers how many rows it has sent. This requires a result that only appends, so <c>TraceRetention.LatestOnly</c>
/// does not fit: it replaces a row that was already sent.
/// </remarks>
/// <param name="name">The name of the table.</param>
/// <param name="count">Reads the current number of rows without copying them.</param>
/// <param name="read">Reads the rows from the given row number on.</param>
internal sealed class LiveTable(string name, Func<int> count, Func<int, ValueArray<ValueArray<object>>> read)
{
    public string Name => name;

    public int Count => count();

    public ValueArray<ValueArray<object>> RowsFrom(int first) => read(first);
}
