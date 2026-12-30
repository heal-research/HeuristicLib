using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.IntegerVectors;

/// <summary>Takes the elements before a random cut from the first parent and the others from the second.</summary>
/// <remarks>
/// Described as crossover by Holland (1975), Adaptation in Natural and Artificial Systems, University of Michigan
/// Press, and now usually called one-point crossover.
/// </remarks>
[Configuration("IntegerVector.SinglePointCrossover")]
public record SinglePointCrossover : SingleCandidateCrossover<IntegerVector, IntegerVectorSearchSpace>
{
    public override IntegerVector CrossParents(Parents<IntegerVector> parents, IRandomNumberGenerator random, IntegerVectorSearchSpace searchSpace) =>
        Cross(parents.Parent1, parents.Parent2, random);

    public static IntegerVector Cross(IntegerVector parent1, IntegerVector parent2, IRandomNumberGenerator random, int? crossoverPoint = null)
    {
        if (crossoverPoint is { } point && (point < 1 || point >= parent1.Count))
            throw new ArgumentOutOfRangeException(nameof(crossoverPoint), "A cut must lie strictly inside the vector.");
        if (parent1.Count < 2)
            return parent1;

        var cutPoint = crossoverPoint ?? random.NextInt(1, parent1.Count);
        var offspringValues = new int[parent1.Count];
        for (var i = 0; i < cutPoint; i++)
        {
            offspringValues[i] = parent1[i];
        }

        for (var i = cutPoint; i < parent2.Count; i++)
        {
            offspringValues[i] = parent2[i];
        }

        return IntegerVector.FromOwnedArray(offspringValues);
    }
}
