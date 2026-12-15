using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Crossovers;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Encodings.RealVectors;

/// <summary>
/// Uses one uniformly sampled convex weight for the entire offspring vector. Parents must be finite and equally long.
/// </summary>
/// <remarks>
/// Described as a convex combination of the parents with one random weight by Dumitrescu, Lazzerini, Jain and
/// Dumitrescu (2000), Evolutionary Computation, CRC Press.
/// </remarks>
public record RandomConvexCrossover : SingleCandidateCrossover<RealVector>, IOperatorContract<RealVector>
{
    public ValueArray<ICandidateInvariant<RealVector>> Requires => [new RealVectorBounds([-double.MaxValue], [double.MaxValue])];

    public bool? Ensures(ICandidateInvariant<RealVector> invariant) => invariant switch
    {
        RealVectorLength or RealVectorBounds => true,
        _ => null
    };

    public override RealVector CrossParents(Parents<RealVector> parents, IRandomNumberGenerator random) =>
        Cross(parents.Parent1, parents.Parent2, random);

    public static RealVector Cross(RealVector parent1, RealVector parent2, IRandomNumberGenerator random)
    {
        if (parent1.Count == 0)
            return parent1;
        var factor = random.NextDouble();
        var result = new double[parent1.Count];
        for (var i = 0; i < result.Length; i++)
            result[i] = Math.Clamp(factor * parent1[i] + (1 - factor) * parent2[i], Math.Min(parent1[i], parent2[i]), Math.Max(parent1[i], parent2[i]));
        return RealVector.FromOwnedArray(result);
    }
}
