using HEAL.HeuristicLib.Operators.Creators;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Encodings.Permutations;

/// <remarks>
/// Described as a random permutation procedure by Durstenfeld (1964), Algorithm 235: Random Permutation,
/// Communications of the ACM 7(7).
/// </remarks>
public record RandomPermutationCreator : SingleCandidateCreator<Permutation, PermutationSearchSpace>
{
    public override Permutation CreateCandidate(IRandomNumberGenerator random, PermutationSearchSpace searchSpace) =>
        random.NextPermutation(searchSpace);

    public static Permutation Create(PermutationSearchSpace searchSpace, IRandomNumberGenerator random) =>
        random.NextPermutation(searchSpace);

    public static Permutation Create(IRandomNumberGenerator random, int length) =>
        random.NextPermutation(length);
}
