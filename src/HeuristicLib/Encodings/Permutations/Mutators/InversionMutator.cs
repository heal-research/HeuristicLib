using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Encodings.Permutations;

/// <summary>
/// Reverses an inclusive random segment of at least two positions. Inputs shorter than two are returned unchanged.
/// </summary>
/// <remarks>
/// Described as inversion mutation by Eiben and Smith (2003), Introduction to Evolutionary Computing, Springer.
/// </remarks>
public record InversionMutator : SingleCandidateMutator<Permutation>
{
    public override Permutation MutateCandidate(Permutation parent, IRandomNumberGenerator random)
    {
        if (parent.Count < 2)
        {
            return parent;
        }

        var (start, end) = PermutationOperatorHelpers.Segment(parent.Count, random);
        return parent.Invert(start, end);
    }
}
