using System.Buffers;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Permutations;

/// <summary>
/// Chooses available parental values at each position, then assigns unused values to randomly chosen remaining positions.
/// Parents must have equal lengths. Empty and singleton inputs are returned unchanged without random draws.
/// </summary>
/// <remarks>
/// Described as a permutation reproduction scheme by Tate and Smith (1995), A Genetic Approach to the Quadratic
/// Assignment Problem, Computers &amp; Operations Research 22(1).
/// </remarks>
[Configuration("Permutation.UniformLikeCrossover")]
public record UniformLikeCrossover : SingleCandidateCrossover<Permutation>
{
    public override Permutation CrossParents(Parents<Permutation> parents, IRandomNumberGenerator random) =>
        Cross(parents.Parent1, parents.Parent2, random);

    public static Permutation Cross(Permutation parent1, Permutation parent2, IRandomNumberGenerator random)
    {
        if (parent1.Count != parent2.Count)
            throw new ArgumentException("Both parents must have the same length.", nameof(parent2));
        if (parent1.Count < 2)
            return parent1;

        var length = parent1.Count;
        var p1 = parent1.AsSpan();
        var p2 = parent2.AsSpan();
        var result = new int[length];

        var rentedUsed = StackAllocation.Fits<bool>(length) ? null : ArrayPool<bool>.Shared.Rent(length);
        var rentedGaps = StackAllocation.Fits<int>(length) ? null : ArrayPool<int>.Shared.Rent(length);
        try
        {
            Span<bool> used = rentedUsed is not null ? rentedUsed.AsSpan(0, length) : stackalloc bool[length];
            Span<int> gaps = rentedGaps is not null ? rentedGaps.AsSpan(0, length) : stackalloc int[length];
            used.Clear();

            var gapCount = 0;
            for (var i = 0; i < length; i++)
            {
                var first = p1[i];
                var second = p2[i];
                int chosen;
                if (first == second)
                    chosen = first;
                else if (!used[first] && !used[second])
                    chosen = random.NextBool() ? first : second;
                else if (!used[first])
                    chosen = first;
                else if (!used[second])
                    chosen = second;
                else
                {
                    gaps[gapCount++] = i;
                    continue;
                }

                result[i] = chosen;
                used[chosen] = true;
            }

            if (gapCount > 0)
            {
                var rentedBit = StackAllocation.Fits<int>(gapCount + 1) ? null : ArrayPool<int>.Shared.Rent(gapCount + 1);
                try
                {
                    Span<int> bitBuffer = rentedBit is not null ? rentedBit.AsSpan(0, gapCount + 1) : stackalloc int[gapCount + 1];
                    var tree = new FenwickTree(bitBuffer, gapCount);
                    var remaining = gapCount;
                    for (var value = 0; value < length; value++)
                    {
                        if (used[value])
                            continue;

                        result[gaps[tree.SelectAndRemove(random.NextInt(remaining--))]] = value;
                    }
                }
                finally
                {
                    if (rentedBit is not null)
                        ArrayPool<int>.Shared.Return(rentedBit);
                }
            }

            return Permutation.FromRearrangedArray(result);
        }
        finally
        {
            if (rentedUsed is not null)
                ArrayPool<bool>.Shared.Return(rentedUsed);
            if (rentedGaps is not null)
                ArrayPool<int>.Shared.Return(rentedGaps);
        }
    }
}
