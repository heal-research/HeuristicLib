using HEAL.HeuristicLib.Configuration;

namespace HEAL.HeuristicLib;

/// <summary>What changed since a read: keep the first <see cref="Keep"/> rows, drop the others, then append these.</summary>
/// <remarks>
/// The rule is the same for every result. A growing curve keeps all rows, a replaced last row keeps all but one, and a changed
/// front keeps none. After it, the reader has one whole state of the result.
/// </remarks>
public sealed record ResultPage
{
    internal ResultPage(int keep, ResultCursor next, ValueArray<ResultColumnData> columns)
    {
        Keep = keep;
        Next = next;
        Columns = columns;
    }

    /// <summary>How many of its first rows the reader keeps.</summary>
    public int Keep { get; }

    /// <summary>The cursor for the next read.</summary>
    public ResultCursor Next { get; }

    /// <summary>The values to append, with one item for each column of the <see cref="ResultDescription"/>.</summary>
    public ValueArray<ResultColumnData> Columns { get; }

    /// <summary>The number of rows to append.</summary>
    public int Count => Columns[0].Count;
}

/// <summary>The values of one column, in the order of the rows.</summary>
public abstract record ResultColumnData
{
    private ResultColumnData() { }

    public abstract int Count { get; }

    public sealed record Integers(ValueArray<long> Values) : ResultColumnData
    {
        public override int Count => Values.Count;
    }

    public sealed record Reals(ValueArray<double> Values) : ResultColumnData
    {
        public override int Count => Values.Count;
    }

    public sealed record Texts(ValueArray<string> Values) : ResultColumnData
    {
        public override int Count => Values.Count;
    }

    public sealed record Structured(ValueArray<ConfigurationValue> Values) : ResultColumnData
    {
        public override int Count => Values.Count;
    }
}
