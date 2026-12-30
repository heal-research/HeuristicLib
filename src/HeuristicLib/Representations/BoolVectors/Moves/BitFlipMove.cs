namespace HEAL.HeuristicLib.BoolVectors;

/// <summary>Flips the element at one position.</summary>
public readonly record struct BitFlipMove(int Position) : IMove<BoolVector>
{
    public BoolVector Apply(BoolVector candidate)
    {
        bool[] elements = [.. candidate];
        elements[Position] = !elements[Position];
        return BoolVector.FromOwnedArray(elements);
    }
}
