using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Crossovers;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Encodings.Permutations;

/// <summary>
/// Copies an inclusive segment from Parent1 by swapping mapped values in Parent2. For lengths at least four, the segment leaves at least two positions outside it. Cut selection uses bounded draws without rejection.
/// Parents must have equal lengths. Empty and singleton inputs are returned unchanged without random draws.
/// </summary>
/// <remarks>
/// Described as partially mapped crossover (PMX) by Goldberg and Lingle (1985), Alleles, Loci, and the Traveling
/// Salesman Problem, Proceedings of the First International Conference on Genetic Algorithms and Their Applications.
/// </remarks>
public record PartiallyMatchedCrossover : SingleCandidateCrossover<Permutation>
{
    public override Permutation CrossParents(Parents<Permutation> parents, IRandomNumberGenerator random) =>
        Cross(parents.Parent1, parents.Parent2, random);

    public static Permutation Cross(Permutation parent1, Permutation parent2, IRandomNumberGenerator random)
    {
        if (parent1.Count < 2)
            return parent1;

        var length = parent1.Count;
        var start = random.NextInt(length - 1);
        var maximumEnd = length < 4 ? length - 1 : Math.Min(length - 1, start + length - 3);
        var end = random.NextInt(start + 1, maximumEnd + 1);
        var result = parent2.ToArray();
        var inverse = PermutationOperatorHelpers.Inverse(parent2);
        for (var i = start; i <= end; i++)
        {
            var displaced = result[i];
            var source = inverse[parent1[i]];
            result[i] = parent1[i];
            result[source] = displaced;
            inverse[displaced] = source;
            inverse[parent1[i]] = i;
        }
        return Permutation.FromOwnedArray(result);
    }
}
