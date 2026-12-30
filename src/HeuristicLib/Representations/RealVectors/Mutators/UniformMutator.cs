using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.RealVectors;

/// <summary>
/// Resamples selected positions uniformly within their finite bounds. The sampled value may equal the original.
/// Empty candidates are returned unchanged without drawing randomness.
/// </summary>
/// <remarks>
/// Described as uniform mutation by Michalewicz (1992), Genetic Algorithms + Data Structures = Evolution Programs,
/// Springer.
/// </remarks>
[Configuration("RealVector.UniformMutator")]
public record UniformMutator : SingleCandidateMutator<RealVector, BoundedRealVectorSearchSpace>, IOperatorContract<RealVector>
{
    public ValueArray<ICandidateInvariant<RealVector>> Requires =>
        [new RealVectorBounds([-double.MaxValue], [double.MaxValue])];

    public bool? Ensures(ICandidateInvariant<RealVector> invariant) => invariant switch
    {
        RealVectorLength or RealVectorBounds => true,
        _ => null
    };

    /// <summary>
    /// The positions to change. An integer is an exact count, which is expected to be nonnegative. A fraction is a
    /// per-position probability, expected in <c>[0, 1]</c>, and <c>1.0</c> means all positions.
    /// </summary>
    /// <remarks>
    /// A negative count and a probability at most zero or <c>NaN</c> change nothing. A count above the vector length and
    /// a probability above one change every position.
    /// </remarks>
    public CountOrFraction Positions { get; init; } = 1;

    public static Parameter<UniformMutator, CountOrFraction> PositionsParameter { get; } =
        new(nameof(Positions), static mutator => mutator.Positions, static (mutator, value) => mutator with { Positions = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [PositionsParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public override RealVector MutateCandidate(RealVector parent, IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace) =>
        Mutate(parent, random, searchSpace, Positions);

    public static RealVector Mutate(RealVector candidate, IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace, CountOrFraction positions) =>
        Mutate(candidate, random, searchSpace.Minimum, searchSpace.Maximum, positions);

    public static RealVector Mutate(RealVector candidate, IRandomNumberGenerator random, RealVector minimum, RealVector maximum, CountOrFraction positions)
    {
        BoundedRealVectorSearchSpace.ThrowIfInvalidFiniteBounds(candidate.Count, minimum, maximum);
        double[] result = [.. candidate];
        foreach (var index in random.NextPositions(positions, candidate.Count))
        {
            var low = minimum.BroadcastAt(index);
            var high = maximum.BroadcastAt(index);
            result[index] = random.NextDouble(low, high);
        }

        return candidate.Count == 0 ? candidate : RealVector.FromOwnedArray(result);
    }
}
