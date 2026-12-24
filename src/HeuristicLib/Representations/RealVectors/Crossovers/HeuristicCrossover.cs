using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.RealVectors;

/// <summary>
/// Steps from Parent1 further away from Parent2 by a uniform share of their difference, which is the same for the whole
/// vector, then clamps to bounds.
/// Parent1 must be the better parent. Use <see cref="OrderedParentPairsSelector{TCandidate}"/> to supply that order.
/// </summary>
/// <remarks>
/// Described as heuristic crossover by Wright (1991), Genetic Algorithms for Real Parameter Optimization, Foundations
/// of Genetic Algorithms.
/// </remarks>
[Configuration("RealVector.HeuristicCrossover")]
public record HeuristicCrossover : SingleCandidateCrossover<RealVector, BoundedRealVectorSearchSpace>, IOperatorContract<RealVector>
{
    public ValueArray<ICandidateInvariant<RealVector>> Requires => [new RealVectorBounds([-double.MaxValue], [double.MaxValue])];

    public bool? Ensures(ICandidateInvariant<RealVector> invariant) => invariant switch
    {
        RealVectorLength or RealVectorBounds => true,
        _ => null
    };

    public override RealVector CrossParents(Parents<RealVector> parents, IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace) =>
        Cross(parents.Parent1, parents.Parent2, random, searchSpace);

    public static RealVector Cross(RealVector betterParent, RealVector worseParent, IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace) =>
        Cross(betterParent, worseParent, random, searchSpace.Minimum, searchSpace.Maximum);

    public static RealVector Cross(RealVector betterParent, RealVector worseParent, IRandomNumberGenerator random, RealVector minimum, RealVector maximum)
    {
        BoundedRealVectorSearchSpace.ThrowIfInvalidFiniteBounds(betterParent.Count, minimum, maximum);
        var differences = new double[betterParent.Count];
        for (var i = 0; i < differences.Length; i++)
        {
            differences[i] = betterParent[i] - worseParent[i];
            if (!double.IsFinite(differences[i]))
                throw new ArgumentException("Parental differences must be finite.");
        }

        if (betterParent.Count == 0)
            return betterParent;
        var factor = random.NextDouble();
        var result = new double[betterParent.Count];
        for (var i = 0; i < result.Length; i++)
            result[i] = Math.Clamp(betterParent[i] + factor * differences[i], minimum.BroadcastAt(i), maximum.BroadcastAt(i));
        return RealVector.FromOwnedArray(result);
    }
}
