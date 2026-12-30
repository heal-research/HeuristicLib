using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Permutations;

/// <summary>
/// Keeps sampled positions from Parent2 and fills the gaps in Parent1 order. It draws a uniform number of positions
/// below the length, and a position may be drawn more than once.
/// Parents must have equal lengths. Empty and singleton inputs are returned unchanged without random draws.
/// </summary>
/// <remarks>
/// Described as position-based crossover by Syswerda (1991), Schedule Optimization Using Genetic Algorithms, in Davis
/// (ed.), Handbook of Genetic Algorithms, Van Nostrand Reinhold.
/// </remarks>
[Configuration("Permutation.PositionBasedCrossover")]
public record PositionBasedCrossover : SingleCandidateCrossover<Permutation>
{
    public override Permutation CrossParents(Parents<Permutation> parents, IRandomNumberGenerator random) =>
        Cross(parents.Parent1, parents.Parent2, random);

    public static Permutation Cross(Permutation parent1, Permutation parent2, IRandomNumberGenerator random)
    {
        if (parent1.Count < 2)
            return parent1;

        var length = parent1.Count;
        var attempts = random.NextInt(length);
        var selected = new bool[length];
        for (var i = 0; i < attempts; i++)
            selected[random.NextInt(length)] = true;
        var used = new bool[length];
        var result = new int[length];
        for (var i = 0; i < length; i++)
        {
            if (!selected[i])
                continue;
            result[i] = parent2[i];
            used[result[i]] = true;
        }
        var next = 0;
        foreach (var value in parent1)
        {
            if (used[value])
                continue;
            while (selected[next])
                next++;
            result[next++] = value;
        }
        return Permutation.FromOwnedArray(result);
    }
}
