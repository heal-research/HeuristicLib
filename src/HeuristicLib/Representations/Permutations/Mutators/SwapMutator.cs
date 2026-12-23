using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Permutations;

/// <summary>
/// Swaps the values at two distinct positions drawn uniformly over all pairs. Inputs shorter than two are returned
/// unchanged.
/// </summary>
/// <remarks>
/// Described as swap mutation by Eiben and Smith (2003), Introduction to Evolutionary Computing, Springer.
/// </remarks>
[Configuration("Permutation.SwapMutator")]
public record SwapMutator : SingleCandidateMutator<Permutation>
{
    public override Permutation MutateCandidate(Permutation parent, IRandomNumberGenerator random)
    {
        return parent.SwapRandomIndices(random);
    }
}
