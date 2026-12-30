using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.IntegerVectors;

/// <summary>Takes each element from a randomly chosen parent.</summary>
/// <remarks>
/// Described as discrete recombination by Beyer and Schwefel (2002), Evolution Strategies: A Comprehensive
/// Introduction, Natural Computing 1(1).
/// </remarks>
[Configuration("IntegerVector.DiscreteCrossover")]
public record DiscreteCrossover : SingleCandidateCrossover<IntegerVector, IntegerVectorSearchSpace>
{
    public override IntegerVector CrossParents(Parents<IntegerVector> parents, IRandomNumberGenerator random, IntegerVectorSearchSpace searchSpace) =>
        Cross([parents.Parent1, parents.Parent2], random);

    public static IntegerVector Cross(IReadOnlyList<IntegerVector> parents, IRandomNumberGenerator random)
    {
        ArgumentOutOfRangeException.ThrowIfZero(parents.Count);
        var n = parents.Count;
        int length = parents[0].Count;

        var result = new int[length];
        for (int i = 0; i < length; i++)
            result[i] = parents[random.NextInt(n)][i];

        return IntegerVector.FromOwnedArray(result);
    }
}
