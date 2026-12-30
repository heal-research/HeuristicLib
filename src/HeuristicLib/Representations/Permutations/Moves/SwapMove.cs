namespace HEAL.HeuristicLib.Permutations;

/// <summary>Swaps the elements at the positions <paramref name="First"/> and <paramref name="Second"/>.</summary>
public readonly record struct SwapMove(int First, int Second) : IMove<Permutation>
{
    public Permutation Apply(Permutation candidate) => candidate.Swap(First, Second);
}
