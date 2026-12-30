using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Permutations;

/// <summary>
/// Moves an inclusive random segment to a sampled position in the remaining sequence, including its end.
/// Inputs shorter than two are returned unchanged.
/// </summary>
/// <remarks>
/// Described as displacement mutation by Michalewicz (1992), Genetic Algorithms + Data Structures = Evolution Programs,
/// Springer.
/// </remarks>
[Configuration("Permutation.TranslocationMutator")]
public record TranslocationMutator : SingleCandidateMutator<Permutation>
{
    public override Permutation MutateCandidate(Permutation parent, IRandomNumberGenerator random) => Mutate(parent, random);

    public static Permutation Mutate(Permutation candidate, IRandomNumberGenerator random)
    {
        if (candidate.Count < 2)
            return candidate;
        var (start, end) = random.NextSegment(candidate.Count);
        var remainder = candidate.Count - (end - start + 1);
        var destination = remainder == 0 ? 0 : random.NextInt(remainder + 1);
        return candidate.Translocate(start, end, destination);
    }
}
