using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Permutations;

/// <summary>Every permutation in which two elements have changed places.</summary>
/// <remarks>A permutation of n elements has n(n-1)/2 such neighbors. <see cref="SwapMutator"/> draws one of them.</remarks>
[Configuration("Permutation.SwapNeighborhood")]
public sealed record SwapNeighborhood : MoveNeighborhood<Permutation, SwapMove>
{
    /// <summary>Returns the swap of every pair of positions once, by the lower and then by the higher position.</summary>
    public override IEnumerable<SwapMove> ListMoves(Permutation current)
    {
        for (var first = 0; first < current.Count - 1; first++)
        {
            for (var second = first + 1; second < current.Count; second++)
                yield return new SwapMove(first, second);
        }
    }
}
