namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>The depth of the leaves of a new formula part. A single leaf has depth 1.</summary>
public readonly record struct LeafDepth
{
    private LeafDepth(int depth, bool isExact)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(depth);
        Depth = depth;
        IsExact = isExact;
    }

    /// <summary>Gets the depth.</summary>
    public int Depth { get; }

    /// <summary>Gets whether every leaf must have the depth. Otherwise it is only the largest allowed one.</summary>
    public bool IsExact { get; }

    /// <summary>Allows leaves up to a depth. The limit of the placement still applies.</summary>
    public static LeafDepth AtMost(int depth) => new(depth, isExact: false);

    /// <summary>Puts every leaf at the same depth, as <see cref="FullTreeCreator"/> does.</summary>
    /// <remarks><see cref="ExpressionPlacement.GetCandidateFullDepths()"/> lists the depths that are possible.</remarks>
    public static LeafDepth Exactly(int depth) => new(depth, isExact: true);
}
