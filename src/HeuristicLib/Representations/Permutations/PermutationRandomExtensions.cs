namespace HEAL.HeuristicLib.Permutations;

public static class PermutationRandomExtensions
{
    extension(IRandomNumberGenerator random)
    {
        public Permutation NextPermutation(int length)
        {
            var elements = Enumerable.Range(0, length).ToArray();
            for (var i = elements.Length - 1; i > 0; i--)
            {
                var j = random.NextInt(i + 1);
                (elements[i], elements[j]) = (elements[j], elements[i]);
            }

            return Permutation.FromOwnedArray(elements);
        }
    }

    extension(Permutation permutation)
    {
        /// <summary>Applies a random <see cref="SwapMove"/>, as <see cref="SwapMutator"/> does.</summary>
        public Permutation SwapRandomIndices(IRandomNumberGenerator random) => SwapMutator.Mutate(permutation, random);

        /// <summary>Applies a random <see cref="InversionMove"/>, as <see cref="InversionMutator"/> does.</summary>
        public Permutation ReverseRandomRange(IRandomNumberGenerator random) => InversionMutator.Mutate(permutation, random);
    }
}
