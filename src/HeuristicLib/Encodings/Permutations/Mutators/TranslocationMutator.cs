using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Encodings.Permutations;

/// <summary>
/// Moves an inclusive random segment to a sampled position in the remaining sequence, including its end.
/// Inputs shorter than two are returned unchanged.
/// </summary>
/// <remarks>
/// Described as displacement mutation by Michalewicz (1992), Genetic Algorithms + Data Structures = Evolution Programs,
/// Springer.
/// </remarks>
public record TranslocationMutator : SingleCandidateMutator<Permutation>
{
    public override Permutation MutateCandidate(Permutation parent, IRandomNumberGenerator random) => Mutate(parent, random);

    public static Permutation Mutate(Permutation candidate, IRandomNumberGenerator random) =>
        PermutationOperatorHelpers.Translocate(candidate, random, false);
}
