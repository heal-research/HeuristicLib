using System.Globalization;

namespace HEAL.HeuristicLib;

/// <summary>What a reader of a published result has received so far. The default starts at the beginning.</summary>
/// <remarks>
/// A program outside the process receives the text of <see cref="ToString"/> and returns it with its next read. The text has no
/// meaning for that program and can change between versions of the library. A cursor belongs to the <see cref="PublishedResults"/>
/// that returned it. Any other sends all rows, so a cursor of an earlier run costs a transfer but gives no wrong rows.
/// </remarks>
public readonly record struct ResultCursor
{
    // Two 64-bit numbers of up to 19 digits, a 32-bit number of up to 10 and two dots.
    private const int MaximumTextLength = 50;

    /// <exception cref="ArgumentOutOfRangeException"><paramref name="rows"/> or <paramref name="version"/> is negative.</exception>
    public ResultCursor(int rows, long version)
    {
        Rows = rows;
        Version = version;
    }

    /// <summary>How many rows the reader has. They are the first ones of the state that <see cref="Version"/> names.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public int Rows
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            field = value;
        }
    }

    /// <summary>The state of the result that the reader has seen, counted as the result defines.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public long Version
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            field = value;
        }
    }

    // The opened table that issued the cursor.
    internal long Table { get; init; }

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Table}.{Rows}.{Version}");

    /// <summary>Reads the text of a cursor. A missing or empty text is the beginning.</summary>
    /// <returns><see langword="false"/> if the text is no cursor.</returns>
    public static bool TryParse(string? text, out ResultCursor cursor)
    {
        cursor = default;
        if (string.IsNullOrEmpty(text))
            return true;
        // The text comes from another program, so a long one is rejected before it is split.
        if (text.Length > MaximumTextLength
            || text.Split('.') is not [var tableText, var rowsText, var versionText]
            || !long.TryParse(tableText, NumberStyles.None, CultureInfo.InvariantCulture, out var table)
            || !int.TryParse(rowsText, NumberStyles.None, CultureInfo.InvariantCulture, out var rows)
            || !long.TryParse(versionText, NumberStyles.None, CultureInfo.InvariantCulture, out var version))
            return false;
        cursor = new(rows, version) { Table = table };
        return true;
    }
}
