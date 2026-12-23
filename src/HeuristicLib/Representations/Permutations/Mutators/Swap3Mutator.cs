using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Permutations;

/// <summary>
/// Rotates three distinct sampled positions. Sampling uses three bounded draws without rejection.
/// Inputs shorter than three are returned unchanged.
/// </summary>
[Configuration("Permutation.Swap3Mutator")]
public record Swap3Mutator : SingleCandidateMutator<Permutation>
{
    public override Permutation MutateCandidate(Permutation parent, IRandomNumberGenerator random) => Mutate(parent, random);

    public static Permutation Mutate(Permutation candidate, IRandomNumberGenerator random)
    {
        if (candidate.Count < 3)
            return candidate;
        var (first, second) = random.NextDistinctPair(candidate.Count);
        var third = random.NextInt(candidate.Count - 2);
        if (third >= Math.Min(first, second))
            third++;
        if (third >= Math.Max(first, second))
            third++;
        int[] result = [.. candidate];
        (result[first], result[second], result[third]) = (result[second], result[third], result[first]);
        return Permutation.FromOwnedArray(result);
    }
}
