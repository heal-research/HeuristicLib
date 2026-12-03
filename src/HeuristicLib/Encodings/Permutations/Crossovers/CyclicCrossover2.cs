using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Crossovers;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Encodings.Permutations;

/// <summary>
/// Copies one cycle from Parent1 starting at a random position, then fills the other cycles from Parent2.
/// Parents must have equal lengths. Empty and singleton inputs are returned unchanged without random draws.
/// </summary>
/// <remarks>
/// Described as a variant of cycle crossover by Affenzeller, Winkler, Wagner and Beham (2009), Genetic Algorithms and
/// Genetic Programming: Modern Concepts and Practical Applications, CRC Press.
/// </remarks>
public record CyclicCrossover2 : SingleCandidateCrossover<Permutation>
{
    public override Permutation CrossParents(Parents<Permutation> parents, IRandomNumberGenerator random) =>
        Cross(parents.Parent1, parents.Parent2, random);

    public static Permutation Cross(Permutation parent1, Permutation parent2, IRandomNumberGenerator random)
    {
        if (parent1.Count < 2)
            return parent1;

        var inverse = PermutationOperatorHelpers.Inverse(parent1);
        var result = parent2.ToArray();
        var start = random.NextInt(result.Length);
        var index = start;
        do
        {
            result[index] = parent1[index];
            index = inverse[parent2[index]];
        } while (index != start);
        return Permutation.FromOwnedArray(result);
    }
}
