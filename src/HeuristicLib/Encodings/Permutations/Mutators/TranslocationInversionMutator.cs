using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Encodings.Permutations;

/// <summary>
/// Reverses an inclusive random segment and moves it to a sampled position in the remaining sequence, including its end.
/// Inputs shorter than two are returned unchanged.
/// </summary>
/// <remarks>
/// Described by Fogel (1993), Applying Evolutionary Programming to Selected Traveling
/// Salesman Problems, Cybernetics and Systems 24(1).
/// </remarks>
public record TranslocationInversionMutator : SingleCandidateMutator<Permutation>
{
    public override Permutation MutateCandidate(Permutation parent, IRandomNumberGenerator random) => Mutate(parent, random);

    public static Permutation Mutate(Permutation candidate, IRandomNumberGenerator random) =>
        PermutationOperatorHelpers.Translocate(candidate, random, true);
}
