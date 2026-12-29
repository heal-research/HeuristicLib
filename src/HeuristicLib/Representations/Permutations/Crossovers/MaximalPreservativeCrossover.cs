using System.Buffers;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Permutations;

/// <summary>
/// Retains a circular segment of Parent1 and extends it using unused successors from Parent2, then Parent1. Inputs shorter than four are returned unchanged.
/// Parents must have equal lengths. Empty and singleton inputs are returned unchanged without random draws.
/// </summary>
/// <remarks>
/// Described as maximal preservative crossover by Mühlenbein (1991), Evolution in Time and Space: The Parallel Genetic
/// Algorithm, Foundations of Genetic Algorithms.
/// </remarks>
[Configuration("Permutation.MaximalPreservativeCrossover")]
public record MaximalPreservativeCrossover : SingleCandidateCrossover<Permutation>
{
    public override Permutation CrossParents(Parents<Permutation> parents, IRandomNumberGenerator random) =>
        Cross(parents.Parent1, parents.Parent2, random);

    public static Permutation Cross(Permutation parent1, Permutation parent2, IRandomNumberGenerator random)
    {
        if (parent1.Count != parent2.Count)
            throw new ArgumentException("Both parents must have the same length.", nameof(parent2));
        var length = parent1.Count;
        if (length < 4)
            return parent1;

        var segmentLength = random.NextInt(3, Math.Max(length / 3, 4));
        var start = random.NextInt(length);
        var p1 = parent1.AsSpan();
        var p2 = parent2.AsSpan();
        var result = new int[length];

        var rentedUsed = StackAllocation.Fits<bool>(length) ? null : ArrayPool<bool>.Shared.Rent(length);
        var rentedInv1 = StackAllocation.Fits<int>(length) ? null : ArrayPool<int>.Shared.Rent(length);
        var rentedInv2 = StackAllocation.Fits<int>(length) ? null : ArrayPool<int>.Shared.Rent(length);
        try
        {
            Span<bool> used = rentedUsed is not null ? rentedUsed.AsSpan(0, length) : stackalloc bool[length];
            Span<int> inverse1 = rentedInv1 is not null ? rentedInv1.AsSpan(0, length) : stackalloc int[length];
            Span<int> inverse2 = rentedInv2 is not null ? rentedInv2.AsSpan(0, length) : stackalloc int[length];
            used.Clear();

            for (var i = 0; i < length; i++)
            {
                inverse1[p1[i]] = i;
                inverse2[p2[i]] = i;
            }

            var index = start;
            var previous = 0;
            for (var offset = 0; offset < segmentLength; offset++)
            {
                previous = p1[index];
                result[index] = previous;
                used[previous] = true;
                if (++index == length)
                    index = 0;
            }

            // Monotonic cursor in [segmentLength, 2*length) keeps total fallback scanning O(N) while choosing the exact
            // same first unused city in parent2 from index onward.
            var fallbackOffset = segmentLength;
            var fallbackIndex = index;
            for (var offset = segmentLength; offset < length; offset++)
            {
                var pos2 = inverse2[previous] + 1;
                if (pos2 == length)
                    pos2 = 0;
                var next = p2[pos2];
                if (used[next])
                {
                    var pos1 = inverse1[previous] + 1;
                    if (pos1 == length)
                        pos1 = 0;
                    next = p1[pos1];
                }

                if (used[next])
                {
                    if (fallbackOffset < offset)
                    {
                        fallbackOffset = offset;
                        fallbackIndex = index;
                    }

                    while (used[p2[fallbackIndex]])
                    {
                        fallbackOffset++;
                        if (++fallbackIndex == length)
                            fallbackIndex = 0;
                    }

                    next = p2[fallbackIndex];
                }

                result[index] = next;
                used[next] = true;
                previous = next;
                if (++index == length)
                    index = 0;
            }

            return Permutation.FromRearrangedArray(result);
        }
        finally
        {
            if (rentedUsed is not null)
                ArrayPool<bool>.Shared.Return(rentedUsed);
            if (rentedInv1 is not null)
                ArrayPool<int>.Shared.Return(rentedInv1);
            if (rentedInv2 is not null)
                ArrayPool<int>.Shared.Return(rentedInv2);
        }
    }
}
