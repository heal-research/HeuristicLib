using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Permutations;

/// <summary>
/// Reverses the segment between two distinct positions drawn uniformly over all pairs. Inputs shorter than two are
/// returned unchanged.
/// </summary>
/// <remarks>
/// Described as inversion mutation by Eiben and Smith (2003), Introduction to Evolutionary Computing, Springer.
/// </remarks>
[Configuration("Permutation.InversionMutator")]
public record InversionMutator : SingleCandidateMutator<Permutation>
{
    public override Permutation MutateCandidate(Permutation parent, IRandomNumberGenerator random)
    {
        return parent.ReverseRandomRange(random);
    }
}
