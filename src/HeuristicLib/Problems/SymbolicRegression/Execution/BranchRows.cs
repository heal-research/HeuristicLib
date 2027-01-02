namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Divides rows that take different branches.</summary>
internal static class BranchRows
{
    /// <summary>Returns the number of rows for each branch.</summary>
    /// <param name="positions">The position of the branch for each row.</param>
    /// <param name="branchCount">The number of branches.</param>
    internal static int[] Count(ReadOnlySpan<int> positions, int branchCount)
    {
        var counts = new int[branchCount];
        foreach (var position in positions)
            counts[position]++;

        return counts;
    }

    /// <summary>Lists the rows of the first branch, then those of the second one and so on. Within a branch, the rows keep their order.</summary>
    /// <param name="positions">The position of the branch for each row.</param>
    /// <param name="counts">The result of <see cref="Count"/>.</param>
    internal static int[] Sort(ReadOnlySpan<int> positions, int[] counts)
    {
        var next = new int[counts.Length];
        for (var i = 1; i < next.Length; i++)
            next[i] = next[i - 1] + counts[i - 1];

        var rows = new int[positions.Length];
        for (var row = 0; row < rows.Length; row++)
            rows[next[positions[row]]++] = row;

        return rows;
    }
}
