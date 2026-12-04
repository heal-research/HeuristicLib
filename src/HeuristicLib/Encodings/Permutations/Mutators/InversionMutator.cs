using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Encodings.Permutations;

/// <remarks>
/// Described as inversion mutation by Eiben and Smith (2003), Introduction to Evolutionary Computing, Springer.
/// </remarks>
public record InversionMutator : SingleCandidateMutator<Permutation>
{
    public override Permutation MutateCandidate(Permutation parent, IRandomNumberGenerator random) =>
        parent.InvertRandomRange(random);
}
