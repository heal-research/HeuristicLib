using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Encodings.RealVectors;

/// <summary>
/// Resamples one uniformly chosen position within its finite bounds. The sampled value may equal the original.
/// Empty candidates are returned unchanged without drawing randomness.
/// </summary>
public record UniformOnePositionMutator : SingleCandidateMutator<RealVector, BoundedRealVectorSearchSpace>, IOperatorContract<RealVector>
{
    public ValueArray<ICandidateInvariant<RealVector>> Requires =>
        [new RealVectorBounds([-double.MaxValue], [double.MaxValue])];

    public bool? Ensures(ICandidateInvariant<RealVector> invariant) => invariant switch
    {
        RealVectorLength or RealVectorBounds => true,
        _ => null
    };

    public override RealVector MutateCandidate(RealVector parent, IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace) =>
        Mutate(parent, random, searchSpace);

    public static RealVector Mutate(RealVector candidate, IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace) =>
        Mutate(candidate, random, searchSpace.Minimum, searchSpace.Maximum);

    public static RealVector Mutate(RealVector candidate, IRandomNumberGenerator random, RealVector minimum, RealVector maximum)
    {
        RealVectorOperatorValidation.FiniteBounds(candidate.Count, minimum, maximum);

        if (candidate.Count == 0)
            return candidate;

        var index = random.NextInt(candidate.Count);
        var low = minimum[minimum.Count == 1 ? 0 : index];
        var high = maximum[maximum.Count == 1 ? 0 : index];
        var weight = random.NextDouble();
        var elements = candidate.ToArray();
        elements[index] = Math.Clamp((1 - weight) * low + weight * high, low, high);
        return RealVector.FromOwnedArray(elements);
    }
}
