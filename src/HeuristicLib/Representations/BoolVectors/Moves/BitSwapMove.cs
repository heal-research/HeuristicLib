namespace HEAL.HeuristicLib.BoolVectors;

/// <summary>Clears one element and sets another one, which keeps the number of set elements.</summary>
/// <param name="Cleared">The position to clear, or null to only set one.</param>
/// <param name="Set">The position to set, or null to only clear one.</param>
public readonly record struct BitSwapMove(int? Cleared, int? Set) : IMove<BoolVector>
{
    public BoolVector Apply(BoolVector candidate)
    {
        bool[] elements = [.. candidate];
        if (Cleared is int cleared)
            elements[cleared] = false;
        if (Set is int set)
            elements[set] = true;
        return BoolVector.FromOwnedArray(elements);
    }
}
