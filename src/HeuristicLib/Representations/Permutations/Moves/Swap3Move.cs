namespace HEAL.HeuristicLib.Permutations;

/// <summary>
/// Rotates the elements at three positions: the element at <paramref name="Second"/> moves to
/// <paramref name="First"/>, the one at <paramref name="Third"/> to <paramref name="Second"/> and the one at
/// <paramref name="First"/> to <paramref name="Third"/>.
/// </summary>
public readonly record struct Swap3Move(int First, int Second, int Third) : IMove<Permutation>
{
    public Permutation Apply(Permutation candidate)
    {
        int[] result = [.. candidate];
        (result[First], result[Second], result[Third]) = (result[Second], result[Third], result[First]);
        return Permutation.FromOwnedArray(result);
    }
}
