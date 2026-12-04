using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Encodings.Permutations;

/// <summary>
/// Shuffles an inclusive random segment with Fisher Yates. Inputs shorter than two are returned unchanged.
/// </summary>
/// <remarks>
/// Described as scramble mutation by Syswerda (1991), Schedule Optimization Using Genetic Algorithms, in Davis (ed.),
/// Handbook of Genetic Algorithms, Van Nostrand Reinhold.
/// </remarks>
public record ScrambleMutator : SingleCandidateMutator<Permutation>
{
    public override Permutation MutateCandidate(Permutation parent, IRandomNumberGenerator random) => Mutate(parent, random);

    public static Permutation Mutate(Permutation candidate, IRandomNumberGenerator random)
    {
        if (candidate.Count < 2)
            return candidate;
        var (start, end) = PermutationOperatorHelpers.Segment(candidate.Count, random);
        var result = candidate.ToArray();
        for (var i = end; i > start; i--)
        {
            var other = random.NextInt(start, i + 1);
            (result[i], result[other]) = (result[other], result[i]);
        }
        return Permutation.FromOwnedArray(result);
    }
}
