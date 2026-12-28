namespace HEAL.HeuristicLib.Analysis;

/// <summary>A result whose rows a reader can follow while the run records, receiving only what changed since its last read.</summary>
/// <remarks>
/// <para>
/// Implement it on a result of your own to publish it as a table with <see cref="ResultProjection.Create"/>. Reads come from any
/// thread, so take the rows and their version together, under the lock that recording holds. The rows must be immutable,
/// because they are used after the lock is released.
/// </para>
/// <para>
/// Count every change that a reader could miss in the version. A cursor can have fewer rows than the state it names, so compare
/// both. Keep nothing for a cursor with more rows than there are or with a newer version than the present one.
/// </para>
/// </remarks>
public interface IRowSource<TRow>
{
    /// <summary>Returns what a reader with this cursor has to change to have the present rows.</summary>
    /// <param name="since">The first rows of an earlier state that the reader has. The default has none.</param>
    RowSlice<TRow> Read(ResultCursor since);
}

/// <summary>The difference between the rows of a reader and the present ones.</summary>
/// <param name="Keep">How many of its first rows the reader keeps, at most as many as it has. It drops the others.</param>
/// <param name="Version">The version of the present state, not negative.</param>
/// <param name="Rows">All present rows after the kept ones.</param>
public readonly record struct RowSlice<TRow>(int Keep, long Version, ValueArray<TRow> Rows);

internal static class GrowingRows
{
    /// <summary>Reads rows of which only the last one can be replaced. The caller holds their lock and counts the replacements.</summary>
    internal static RowSlice<TRow> Read<TRow>(List<TRow> rows, long replacements, ResultCursor since)
    {
        var final = since.Version == replacements ? since.Rows : Math.Max(0, since.Rows - 1);
        var keep = since.Version <= replacements && since.Rows <= rows.Count ? final : 0;
        return new(keep, replacements, [.. rows.Skip(keep)]);
    }
}
