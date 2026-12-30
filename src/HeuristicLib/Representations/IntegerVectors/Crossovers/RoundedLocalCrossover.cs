using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.IntegerVectors;

/// <summary>
/// Computes a separate random weighted average of the parents for each element, rounded to an integer within the search
/// space bounds.
/// </summary>
/// <remarks>
/// Described as local crossover by Dumitrescu, Lazzerini, Jain and Dumitrescu (2000), Evolutionary Computation, CRC
/// Press. This variant rounds each value to an integer within the search space bounds.
/// </remarks>
[Configuration("IntegerVector.RoundedLocalCrossover")]
public record RoundedLocalCrossover : SingleCandidateCrossover<IntegerVector, IntegerVectorSearchSpace>
{
    public override IntegerVector CrossParents(Parents<IntegerVector> parents, IRandomNumberGenerator random, IntegerVectorSearchSpace searchSpace) =>
        Cross(parents.Parent1, parents.Parent2, random, searchSpace);

    public static IntegerVector Cross(
        IntegerVector parent1, IntegerVector parent2, IRandomNumberGenerator random, IntegerVectorSearchSpace searchSpace) =>
        Cross(parent1, parent2, random, searchSpace.Minimum, searchSpace.Maximum);

    public static IntegerVector Cross(
        IntegerVector parent1, IntegerVector parent2, IRandomNumberGenerator random, IntegerVector minimum, IntegerVector maximum)
    {
        IntegerVectorSearchSpace.ThrowIfInvalidBounds(parent1.Count, minimum, maximum);
        int length = parent1.Count;
        var result = new int[length];
        for (int i = 0; i < length; i++)
        {
            double factor = random.NextDouble();
            double value = factor * parent1[i] + (1.0 - factor) * parent2[i];
            result[i] = IntegerVector.RoundToInteger(value, minimum.BroadcastAt(i), maximum.BroadcastAt(i));
        }

        return IntegerVector.FromOwnedArray(result);
    }
}
