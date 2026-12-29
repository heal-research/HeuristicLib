namespace HEAL.HeuristicLib.Permutations;

public static class PermutationRandomExtensions
{
    extension(IRandomNumberGenerator random)
    {
        public Permutation NextPermutation(int length)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(length);

            var elements = new int[length];
            for (var i = 0; i < elements.Length; i++)
                elements[i] = i;

            for (var i = elements.Length - 1; i > 0; i--)
            {
                var j = random.NextInt(i + 1);
                (elements[i], elements[j]) = (elements[j], elements[i]);
            }

            return Permutation.FromRearrangedArray(elements);
        }
    }

    extension(Permutation permutation)
    {
        public Permutation SwapRandomIndices(IRandomNumberGenerator random)
        {
            if (permutation.Count < 2)
            {
                return permutation;
            }

            var (index1, index2) = random.NextDistinctPair(permutation.Count);
            return permutation.Swap(index1, index2);
        }

        public Permutation ReverseRandomRange(IRandomNumberGenerator random)
        {
            if (permutation.Count < 2)
            {
                return permutation;
            }

            var (start, end) = random.NextSegment(permutation.Count);
            return permutation.Reverse(start, end);
        }
    }
}
