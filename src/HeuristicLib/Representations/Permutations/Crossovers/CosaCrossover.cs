using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Permutations;

/// <summary>
/// Inserts a successor edge from Parent2 by reversing a circular segment of Parent1.
/// Parents must have equal lengths. Empty and singleton inputs are returned unchanged without random draws.
/// </summary>
/// <remarks>
/// Described as the cooperative transition of cooperative simulated annealing (COSA) by Wendt (1995), Tourenplanung
/// durch Einsatz naturanaloger Verfahren: Integration von Genetischen Algorithmen und Simulated Annealing, Deutscher
/// Universitätsverlag.
/// </remarks>
[Configuration("Permutation.CosaCrossover")]
public record CosaCrossover : SingleCandidateCrossover<Permutation>
{
    public override Permutation CrossParents(Parents<Permutation> parents, IRandomNumberGenerator random) =>
        Cross(parents.Parent1, parents.Parent2, random);

    public static Permutation Cross(Permutation parent1, Permutation parent2, IRandomNumberGenerator random)
    {
        if (parent1.Count != parent2.Count)
            throw new ArgumentException("Both parents must have the same length.", nameof(parent2));
        if (parent1.Count < 2)
            return parent1;

        var p1 = parent1.AsSpan();
        var p2 = parent2.AsSpan();
        var length = p1.Length;
        var cut = random.NextInt(length);
        var start = cut + 1;
        if (start == length)
            start = 0;

        var posInP2 = p2.IndexOf(p1[cut]) + 1;
        if (posInP2 == length)
            posInP2 = 0;
        var successor = p2[posInP2];
        var end = p1.IndexOf(successor);
        var count = ((end - start + length) % length) + 1;

        var result = parent1.ToArray();
        var left = start;
        var right = end;
        for (var offset = 0; offset < count; offset++)
        {
            result[left] = p1[right];
            if (++left == length)
                left = 0;
            if (--right < 0)
                right = length - 1;
        }

        return Permutation.FromRearrangedArray(result);
    }
}
