using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Crossovers;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Encodings.Permutations;

/// <summary>
/// Retains a circular segment of Parent1 and extends it using unused successors from Parent2, then Parent1. Inputs shorter than four are returned unchanged.
/// Parents must have equal lengths. Empty and singleton inputs are returned unchanged without random draws.
/// </summary>
/// <remarks>
/// Described as maximal preservative crossover by Mühlenbein (1991), Evolution in Time and Space: The Parallel Genetic
/// Algorithm, Foundations of Genetic Algorithms.
/// </remarks>
public record MaximalPreservativeCrossover : SingleCandidateCrossover<Permutation>
{
    public override Permutation CrossParents(Parents<Permutation> parents, IRandomNumberGenerator random) =>
        Cross(parents.Parent1, parents.Parent2, random);

    public static Permutation Cross(Permutation parent1, Permutation parent2, IRandomNumberGenerator random)
    {
        if (parent1.Count < 2)
            return parent1;

        var length = parent1.Count;
        if (length < 4)
            return parent1;
        var segmentLength = random.NextInt(3, Math.Max(length / 3, 4));
        var start = random.NextInt(length);
        var result = new int[length];
        var used = new bool[length];
        for (var offset = 0; offset < segmentLength; offset++)
        {
            var index = (start + offset) % length;
            result[index] = parent1[index];
            used[result[index]] = true;
        }
        var inverse1 = PermutationOperatorHelpers.Inverse(parent1);
        var inverse2 = PermutationOperatorHelpers.Inverse(parent2);
        for (var offset = segmentLength; offset < length; offset++)
        {
            var index = (start + offset) % length;
            var previous = result[(index + length - 1) % length];
            var next = parent2[(inverse2[previous] + 1) % length];
            if (used[next])
                next = parent1[(inverse1[previous] + 1) % length];
            if (used[next])
            {
                var scan = index;
                while (used[parent2[scan]])
                    scan = (scan + 1) % length;
                next = parent2[scan];
            }
            result[index] = next;
            used[next] = true;
        }
        return Permutation.FromOwnedArray(result);
    }
}
