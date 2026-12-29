using System.Buffers;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Permutations;

/// <summary>
/// Selects a subset of values from Parent1 and imposes their relative order on the positions they occupy in Parent2.
/// Parents must have equal lengths. Empty and singleton inputs are returned unchanged without random draws.
/// </summary>
/// <remarks>
/// Described as order-based crossover by Syswerda (1991), Schedule Optimization Using Genetic Algorithms, in Davis
/// (ed.), Handbook of Genetic Algorithms, Van Nostrand Reinhold.
/// </remarks>
[Configuration("Permutation.OrderBasedCrossover")]
public record OrderBasedCrossover : SingleCandidateCrossover<Permutation>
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
        var count = random.NextInt(length + 1);
        if (count == 0)
            return parent2;

        var p1 = parent1.AsSpan();
        var rentedBit = StackAllocation.Fits<int>(length + 1) ? null : ArrayPool<int>.Shared.Rent(length + 1);
        var rentedSelected = StackAllocation.Fits<bool>(length) ? null : ArrayPool<bool>.Shared.Rent(length);
        try
        {
            Span<int> bitBuffer = rentedBit is not null ? rentedBit.AsSpan(0, length + 1) : stackalloc int[length + 1];
            Span<bool> selected = rentedSelected is not null ? rentedSelected.AsSpan(0, length) : stackalloc bool[length];
            selected.Clear();

            var tree = new FenwickTree(bitBuffer, length);
            var remaining = length;
            for (var i = 0; i < count; i++)
                selected[p1[tree.SelectAndRemove(random.NextInt(remaining--))]] = true;

            var result = parent2.ToArray();
            var p1Cursor = 0;
            for (var i = 0; i < result.Length; i++)
            {
                if (!selected[result[i]])
                    continue;

                while (!selected[p1[p1Cursor]])
                    p1Cursor++;
                result[i] = p1[p1Cursor++];
            }

            return Permutation.FromRearrangedArray(result);
        }
        finally
        {
            if (rentedBit is not null)
                ArrayPool<int>.Shared.Return(rentedBit);
            if (rentedSelected is not null)
                ArrayPool<bool>.Shared.Return(rentedSelected);
        }
    }
}
