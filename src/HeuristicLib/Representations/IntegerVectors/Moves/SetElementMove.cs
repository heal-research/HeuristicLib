namespace HEAL.HeuristicLib.IntegerVectors;

/// <summary>Gives the element at one position a new value.</summary>
public readonly record struct SetElementMove(int Position, int Value) : IMove<IntegerVector>
{
    public IntegerVector Apply(IntegerVector candidate)
    {
        int[] elements = [.. candidate];
        elements[Position] = Value;
        return IntegerVector.FromOwnedArray(elements);
    }
}
