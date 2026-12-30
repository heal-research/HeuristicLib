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
    private const int FenwickThreshold = 256;

    public override Permutation CrossParents(Parents<Permutation> parents, IRandomNumberGenerator random) =>
        Cross(parents.Parent1, parents.Parent2, random);

    public static Permutation Cross(Permutation parent1, Permutation parent2, IRandomNumberGenerator random)
    {
        if (parent1.Count < 2)
            return parent1;

        var length = parent1.Count;
        var count = random.NextInt(length + 1);
        if (count == 0)
            return parent2;

        var p1 = parent1.AsSpan();
        var useFenwick = length > FenwickThreshold;
        var fitsOnStack = !useFenwick && (length * (sizeof(int) + sizeof(bool))) <= StackAllocation.MaximumBytes;
        var poolLength = useFenwick ? length + 1 : length;
        var rentedPool = fitsOnStack ? null : ArrayPool<int>.Shared.Rent(poolLength);
        var rentedSelected = fitsOnStack ? null : ArrayPool<bool>.Shared.Rent(length);
        try
        {
            Span<bool> selected = rentedSelected is not null ? rentedSelected.AsSpan(0, length) : stackalloc bool[length];
            selected.Clear();

            var remaining = length;
            if (useFenwick)
            {
                var tree = new FenwickTree(rentedPool!.AsSpan(0, length + 1), length);
                for (var i = 0; i < count; i++)
                    selected[p1[tree.SelectAndRemove(random.NextInt(remaining--))]] = true;
            }
            else
            {
                Span<int> pool = rentedPool is not null ? rentedPool.AsSpan(0, length) : stackalloc int[length];
                for (var i = 0; i < length; i++)
                    pool[i] = i;

                for (var i = 0; i < count; i++)
                {
                    var index = random.NextInt(remaining);
                    selected[p1[pool[index]]] = true;
                    remaining--;
                    var tail = remaining - index;
                    if (tail > 0)
                        pool.Slice(index + 1, tail).CopyTo(pool.Slice(index));
                }
            }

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

            return Permutation.FromOwnedArray(result);
        }
        finally
        {
            if (rentedPool is not null)
                ArrayPool<int>.Shared.Return(rentedPool);
            if (rentedSelected is not null)
                ArrayPool<bool>.Shared.Return(rentedSelected);
        }
    }
}
