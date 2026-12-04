using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Crossovers;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Encodings.Permutations;

/// <summary>
/// Selects a subset of values from Parent1 and imposes their relative order on the positions they occupy in Parent2.
/// Parents must have equal lengths. Empty and singleton inputs are returned unchanged without random draws.
/// </summary>
/// <remarks>
/// Described as order-based crossover by Syswerda (1991), Schedule Optimization Using Genetic Algorithms, in Davis
/// (ed.), Handbook of Genetic Algorithms, Van Nostrand Reinhold.
/// </remarks>
public record OrderBasedCrossover : SingleCandidateCrossover<Permutation>
{
    public override Permutation CrossParents(Parents<Permutation> parents, IRandomNumberGenerator random) =>
        Cross(parents.Parent1, parents.Parent2, random);

    public static Permutation Cross(Permutation parent1, Permutation parent2, IRandomNumberGenerator random)
    {
        if (parent1.Count < 2)
            return parent1;

        var length = parent1.Count;
        var count = random.NextInt(length + 1);
        var pool = Enumerable.Range(0, length).ToList();
        var selected = new bool[length];
        for (var i = 0; i < count; i++)
        {
            var index = random.NextInt(pool.Count);
            selected[parent1[pool[index]]] = true;
            pool.RemoveAt(index);
        }
        var ordered = parent1.Where(value => selected[value]).ToArray();
        var next = 0;
        var result = parent2.ToArray();
        for (var i = 0; i < result.Length; i++)
        {
            if (selected[result[i]])
                result[i] = ordered[next++];
        }
        return Permutation.FromOwnedArray(result);
    }
}
