using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Permutations;

/// <summary>Creates uniformly random permutations.</summary>
/// <remarks>
/// Described as a random permutation procedure by Durstenfeld (1964), Algorithm 235: Random Permutation,
/// Communications of the ACM 7(7).
/// </remarks>
[Configuration("Permutation.RandomPermutationCreator")]
public record RandomPermutationCreator : SingleCandidateCreator<Permutation, PermutationSearchSpace>
{
    public override Permutation CreateCandidate(IRandomNumberGenerator random, PermutationSearchSpace searchSpace) =>
        random.NextPermutation(searchSpace);

    public static Permutation Create(IRandomNumberGenerator random, PermutationSearchSpace searchSpace) =>
        random.NextPermutation(searchSpace);

    public static Permutation Create(IRandomNumberGenerator random, int length) =>
        random.NextPermutation(length);
}
