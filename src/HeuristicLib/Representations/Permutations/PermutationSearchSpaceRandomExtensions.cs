namespace HEAL.HeuristicLib.Permutations;

public static class PermutationSearchSpaceRandomExtensions
{
    extension(IRandomNumberGenerator random)
    {
        public Permutation NextPermutation(PermutationSearchSpace searchSpace) =>
            random.NextPermutation(searchSpace.Length);
    }
}
