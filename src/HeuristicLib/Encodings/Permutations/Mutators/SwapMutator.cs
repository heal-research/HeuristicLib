using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Encodings.Permutations;

/// <remarks>
/// Described as swap mutation by Eiben and Smith (2003), Introduction to Evolutionary Computing, Springer.
/// </remarks>
public record SwapMutator : SingleCandidateMutator<Permutation>
{
    public override Permutation MutateCandidate(Permutation parent, IRandomNumberGenerator random)
    {
        return parent.SwapRandomIndices(random);
    }
}
