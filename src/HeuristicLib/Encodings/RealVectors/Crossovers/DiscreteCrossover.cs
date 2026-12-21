using HEAL.HeuristicLib.Configuration.Declarations;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Crossovers;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Encodings.RealVectors;

/// <summary>
/// Chooses a parent independently at each position. Parents must have equal lengths.
/// </summary>
/// <remarks>
/// Described as discrete recombination by Beyer and Schwefel (2002), Evolution Strategies: A Comprehensive
/// Introduction, Natural Computing 1(1).
/// </remarks>
[Configuration("RealVector.DiscreteCrossover")]
public record DiscreteCrossover : SingleCandidateCrossover<RealVector>, IOperatorContract<RealVector>
{
    public bool? Ensures(ICandidateInvariant<RealVector> invariant) => invariant switch
    {
        RealVectorLength or RealVectorBounds => true,
        _ => null
    };

    public override RealVector CrossParents(Parents<RealVector> parents, IRandomNumberGenerator random) =>
        Cross([parents.Parent1, parents.Parent2], random);

    public static RealVector Cross(IReadOnlyList<RealVector> parents, IRandomNumberGenerator random)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(parents.Count, 2);
        var length = parents[0].Count;

        var elements = new double[length];
        for (var i = 0; i < length; i++)
            elements[i] = parents[random.NextInt(parents.Count)][i];

        return RealVector.FromOwnedArray(elements);
    }
}
