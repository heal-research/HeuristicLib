using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.RealVectors;

/// <summary>
/// Takes the elements before a random cut from the first parent and the others from the second, clamped to the search
/// space bounds.
/// </summary>
/// <remarks>
/// Described as crossover by Holland (1975), Adaptation in Natural and Artificial Systems, University of Michigan
/// Press, and now usually called one-point crossover.
/// </remarks>
[Configuration("RealVector.SinglePointCrossover")]
public record SinglePointCrossover : SingleCandidateCrossover<RealVector, BoundedRealVectorSearchSpace>, IOperatorContract<RealVector>
{
    /// <summary>
    /// Offspring take elements from the parents and are clamped to the search space bounds, so length and bounds both
    /// survive.
    /// </summary>
    public bool? Ensures(ICandidateInvariant<RealVector> invariant) => invariant switch
    {
        RealVectorLength or RealVectorBounds => true,
        _ => null
    };

    public override RealVector CrossParents(Parents<RealVector> parents, IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace) =>
        Cross(parents.Parent1, parents.Parent2, random, searchSpace);

    public static RealVector Cross(RealVector parent1, RealVector parent2, IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace, int? crossoverPoint = null) =>
        Cross(parent1, parent2, random, searchSpace.Minimum, searchSpace.Maximum, crossoverPoint);

    public static RealVector Cross(RealVector parent1, RealVector parent2, IRandomNumberGenerator random, RealVector minimum, RealVector maximum, int? crossoverPoint = null)
    {
        BoundedRealVectorSearchSpace.ThrowIfInvalidBounds(parent1.Count, minimum, maximum);
        if (crossoverPoint is { } point && (point < 1 || point >= parent1.Count))
            throw new ArgumentOutOfRangeException(nameof(crossoverPoint));
        if (parent1.Count < 2)
            return RealVector.Clamp(parent1, minimum, maximum);
        var cutPoint = crossoverPoint ?? random.NextInt(1, parent1.Count);
        var offspringValues = new double[parent1.Count];
        for (var i = 0; i < cutPoint; i++)
        {
            offspringValues[i] = parent1[i];
        }

        for (var i = cutPoint; i < parent2.Count; i++)
        {
            offspringValues[i] = parent2[i];
        }

        return RealVector.Clamp(RealVector.FromOwnedArray(offspringValues), minimum, maximum);
    }
}
