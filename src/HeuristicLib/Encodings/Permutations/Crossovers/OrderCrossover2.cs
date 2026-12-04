using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Crossovers;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Encodings.Permutations;

/// <summary>
/// Retains an inclusive segment from Parent1 and fills the other positions with Parent2's values in linear order.
/// Parents must have equal lengths. Empty and singleton inputs are returned unchanged without random draws.
/// </summary>
/// <remarks>
/// Described as a variant of order crossover by Affenzeller, Winkler, Wagner and Beham (2009), Genetic Algorithms and
/// Genetic Programming: Modern Concepts and Practical Applications, CRC Press.
/// </remarks>
public record OrderCrossover2 : SingleCandidateCrossover<Permutation>
{
    public override Permutation CrossParents(Parents<Permutation> parents, IRandomNumberGenerator random) =>
        Cross(parents.Parent1, parents.Parent2, random);

    public static Permutation Cross(Permutation parent1, Permutation parent2, IRandomNumberGenerator random)
    {
        if (parent1.Count < 2)
            return parent1;

        var (start, end) = PermutationOperatorHelpers.Segment(parent1.Count, random);
        var result = new int[parent1.Count];
        var used = new bool[result.Length];
        for (var i = start; i <= end; i++)
        {
            result[i] = parent1[i];
            used[result[i]] = true;
        }
        var next = 0;
        foreach (var value in parent2)
        {
            if (used[value])
                continue;
            if (next == start)
                next = end + 1;
            result[next++] = value;
        }
        return Permutation.FromOwnedArray(result);
    }
}
