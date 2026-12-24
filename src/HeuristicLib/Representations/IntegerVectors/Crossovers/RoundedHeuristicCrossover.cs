using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.IntegerVectors;

/// <summary>
/// Extrapolates from Parent2 beyond Parent1 using one uniform factor for the whole vector, then rounds and clamps to the
/// search space bounds.
/// Parent1 must be the better parent. Use <see cref="OrderedParentPairsSelector{TCandidate}"/> to supply that order.
/// </summary>
/// <remarks>
/// Described as heuristic crossover by Wright (1991), Genetic Algorithms for Real Parameter Optimization, Foundations
/// of Genetic Algorithms. This variant rounds each value to an integer within the search space bounds.
/// </remarks>
[Configuration("IntegerVector.RoundedHeuristicCrossover")]
public record RoundedHeuristicCrossover : SingleCandidateCrossover<IntegerVector, IntegerVectorSearchSpace>
{
    public override IntegerVector CrossParents(Parents<IntegerVector> parents, IRandomNumberGenerator random, IntegerVectorSearchSpace searchSpace) =>
        Cross(parents.Parent1, parents.Parent2, random, searchSpace);

    public static IntegerVector Cross(
        IntegerVector betterParent, IntegerVector worseParent, IRandomNumberGenerator random, IntegerVectorSearchSpace searchSpace) =>
        Cross(betterParent, worseParent, random, searchSpace.Minimum, searchSpace.Maximum);

    public static IntegerVector Cross(
        IntegerVector betterParent, IntegerVector worseParent, IRandomNumberGenerator random, IntegerVector minimum, IntegerVector maximum)
    {
        IntegerVectorSearchSpace.ThrowIfInvalidBounds(betterParent.Count, minimum, maximum);
        if (betterParent.Count == 0)
            return betterParent;
        int length = betterParent.Count;
        var result = new int[length];

        // One factor scales the whole difference vector.
        double factor = random.NextDouble(); // in [0,1)

        for (int i = 0; i < length; i++)
        {
            double value = betterParent[i] + factor * ((double)betterParent[i] - worseParent[i]);
            result[i] = IntegerVector.RoundToInteger(value, minimum.BroadcastAt(i), maximum.BroadcastAt(i));
        }

        return IntegerVector.FromOwnedArray(result);
    }
}
