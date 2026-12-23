using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Permutations;

/// <summary>
/// Shuffles an inclusive random segment with Fisher Yates. Inputs shorter than two are returned unchanged.
/// </summary>
/// <remarks>
/// Described as scramble mutation by Syswerda (1991), Schedule Optimization Using Genetic Algorithms, in Davis (ed.),
/// Handbook of Genetic Algorithms, Van Nostrand Reinhold.
/// </remarks>
[Configuration("Permutation.ScrambleMutator")]
public record ScrambleMutator : SingleCandidateMutator<Permutation>
{
    public override Permutation MutateCandidate(Permutation parent, IRandomNumberGenerator random) => Mutate(parent, random);

    public static Permutation Mutate(Permutation candidate, IRandomNumberGenerator random)
    {
        if (candidate.Count < 2)
            return candidate;
        var (start, end) = random.NextSegment(candidate.Count);
        int[] result = [.. candidate];
        for (var i = end; i > start; i--)
        {
            var other = random.NextInt(start, i + 1);
            (result[i], result[other]) = (result[other], result[i]);
        }
        return Permutation.FromOwnedArray(result);
    }
}
