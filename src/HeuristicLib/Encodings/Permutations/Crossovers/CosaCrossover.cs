using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Crossovers;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Encodings.Permutations;

/// <summary>
/// Inserts a successor edge from Parent2 by reversing a circular segment of Parent1.
/// Parents must have equal lengths. Empty and singleton inputs are returned unchanged without random draws.
/// </summary>
/// <remarks>
/// Described as the cooperative transition of cooperative simulated annealing (COSA) by Wendt (1995), Tourenplanung
/// durch Einsatz naturanaloger Verfahren: Integration von Genetischen Algorithmen und Simulated Annealing, Deutscher
/// Universitätsverlag.
/// </remarks>
public record CosaCrossover : SingleCandidateCrossover<Permutation>
{
    public override Permutation CrossParents(Parents<Permutation> parents, IRandomNumberGenerator random) =>
        Cross(parents.Parent1, parents.Parent2, random);

    public static Permutation Cross(Permutation parent1, Permutation parent2, IRandomNumberGenerator random)
    {
        if (parent1.Count < 2)
            return parent1;

        var length = parent1.Count;
        var cut = random.NextInt(length);
        var inverse1 = PermutationOperatorHelpers.Inverse(parent1);
        var inverse2 = PermutationOperatorHelpers.Inverse(parent2);
        var start = (cut + 1) % length;
        var successor = parent2[(inverse2[parent1[cut]] + 1) % length];
        var end = inverse1[successor];
        var count = (end - start + length) % length + 1;
        var result = parent1.ToArray();
        for (var offset = 0; offset < count; offset++)
            result[(start + offset) % length] = parent1[(start + count - 1 - offset) % length];
        return Permutation.FromOwnedArray(result);
    }
}
