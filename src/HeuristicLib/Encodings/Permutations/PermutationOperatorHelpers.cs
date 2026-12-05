using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Encodings.Permutations;

internal static class PermutationOperatorHelpers
{
    internal static int[] Inverse(Permutation permutation)
    {
        var inverse = new int[permutation.Count];
        for (var i = 0; i < inverse.Length; i++)
            inverse[permutation[i]] = i;
        return inverse;
    }

    // Draws two distinct positions uniformly over all pairs. The second draw skips the first position.
    internal static (int First, int Second) DistinctPair(int length, IRandomNumberGenerator random)
    {
        var first = random.NextInt(length);
        var second = random.NextInt(length - 1);
        if (second >= first)
        {
            second++;
        }

        return (first, second);
    }

    // Draws two distinct positions uniformly over all pairs and returns them in ascending order.
    internal static (int Start, int End) Segment(int length, IRandomNumberGenerator random)
    {
        var (first, second) = DistinctPair(length, random);
        return first < second ? (first, second) : (second, first);
    }

    internal static Permutation Translocate(Permutation candidate, IRandomNumberGenerator random, bool invert)
    {
        if (candidate.Count < 2)
            return candidate;
        var (start, end) = Segment(candidate.Count, random);
        var segmentLength = end - start + 1;
        var remainder = candidate.Count - segmentLength;
        var destination = remainder == 0 ? 0 : random.NextInt(remainder + 1);
        var result = new int[candidate.Count];
        var source = 0;
        for (var i = 0; i < result.Length; i++)
        {
            if (i >= destination && i < destination + segmentLength)
            {
                var offset = i - destination;
                result[i] = candidate[invert ? end - offset : start + offset];
            }
            else
            {
                if (source == start)
                    source = end + 1;
                result[i] = candidate[source++];
            }
        }

        return Permutation.FromOwnedArray(result);
    }
}
