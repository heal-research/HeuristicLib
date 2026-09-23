using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Encodings.Permutations;

/// <summary>
/// Rotates three distinct sampled positions. Sampling uses three bounded draws without rejection.
/// Inputs shorter than three are returned unchanged.
/// </summary>
public record Swap3Mutator : SingleCandidateMutator<Permutation>
{
    public override Permutation MutateCandidate(Permutation parent, IRandomNumberGenerator random) => Mutate(parent, random);

    public static Permutation Mutate(Permutation candidate, IRandomNumberGenerator random)
    {
        if (candidate.Count < 3)
            return candidate;
        var first = random.NextInt(candidate.Count);
        var second = random.NextInt(candidate.Count - 1);
        if (second >= first)
            second++;
        var third = random.NextInt(candidate.Count - 2);
        if (third >= Math.Min(first, second))
            third++;
        if (third >= Math.Max(first, second))
            third++;
        var result = candidate.ToArray();
        (result[first], result[second], result[third]) = (result[second], result[third], result[first]);
        return Permutation.FromOwnedArray(result);
    }
}
