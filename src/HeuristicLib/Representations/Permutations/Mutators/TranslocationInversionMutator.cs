using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Permutations;

/// <summary>
/// Reverses an inclusive random segment and moves it to a sampled position in the remaining sequence, including its end.
/// Inputs shorter than two are returned unchanged.
/// </summary>
/// <remarks>
/// Described by Fogel (1993), Applying Evolutionary Programming to Selected Traveling
/// Salesman Problems, Cybernetics and Systems 24(1).
/// </remarks>
[Configuration("Permutation.TranslocationInversionMutator")]
public record TranslocationInversionMutator : SingleCandidateMutator<Permutation>
{
    public override Permutation MutateCandidate(Permutation parent, IRandomNumberGenerator random) => Mutate(parent, random);

    public static Permutation Mutate(Permutation candidate, IRandomNumberGenerator random)
    {
        if (candidate.Count < 2)
            return candidate;
        var (start, end) = random.NextSegment(candidate.Count);
        var segmentLength = end - start + 1;
        var remainder = candidate.Count - segmentLength;
        var destination = remainder == 0 ? 0 : random.NextInt(remainder + 1);
        return candidate.Translocate(start, end, destination).Reverse(destination, destination + segmentLength - 1);
    }
}
