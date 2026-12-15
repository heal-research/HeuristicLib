using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Crossovers;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Encodings.RealVectors;

/// <summary>
/// Uses an independent uniform convex weight at each position. Parents must be finite and have equal lengths.
/// </summary>
/// <remarks>
/// Described as local crossover by Dumitrescu, Lazzerini, Jain and Dumitrescu (2000), Evolutionary Computation, CRC
/// Press.
/// </remarks>
public record LocalCrossover : SingleCandidateCrossover<RealVector>, IOperatorContract<RealVector>
{
    public ValueArray<ICandidateInvariant<RealVector>> Requires =>
        [new RealVectorBounds([-double.MaxValue], [double.MaxValue])];

    public bool? Ensures(ICandidateInvariant<RealVector> invariant) => invariant switch
    {
        RealVectorLength or RealVectorBounds => true,
        _ => null
    };

    public override RealVector CrossParents(Parents<RealVector> parents, IRandomNumberGenerator random) =>
        Cross(parents.Parent1, parents.Parent2, random);

    public static RealVector Cross(RealVector parent1, RealVector parent2, IRandomNumberGenerator random)
    {

        var elements = new double[parent1.Count];
        for (var i = 0; i < elements.Length; i++)
        {
            var weight = random.NextDouble();
            var value = weight * parent1[i] + (1 - weight) * parent2[i];
            elements[i] = Math.Clamp(value, Math.Min(parent1[i], parent2[i]), Math.Max(parent1[i], parent2[i]));
        }

        return RealVector.FromOwnedArray(elements);
    }
}
