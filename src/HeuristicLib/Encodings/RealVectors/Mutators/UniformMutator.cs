using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Encodings.RealVectors;

/// <summary>
/// Resamples selected positions uniformly within their finite bounds. The sampled value may equal the original.
/// Empty candidates are returned unchanged without drawing randomness.
/// </summary>
/// <remarks>
/// Described as uniform mutation by Michalewicz (1992), Genetic Algorithms + Data Structures = Evolution Programs,
/// Springer.
/// </remarks>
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
    /// An integer is an exact count of positions to change, and a count above the vector length changes all of them. A
    /// fraction is a per-position probability, and <c>1.0</c> means all positions.
    /// </summary>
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
        RealVectorOperatorValidation.FiniteBounds(candidate.Count, minimum, maximum);
        var result = candidate.ToArray();
        foreach (var index in random.NextPositions(positions, candidate.Count))
        {
            var low = minimum[minimum.Count == 1 ? 0 : index];
            var high = maximum[maximum.Count == 1 ? 0 : index];
            result[index] = high <= low ? low : RealVectorOperatorValidation.Interpolate(low, high, random.NextDouble());
        }

        return candidate.Count == 0 ? candidate : RealVector.FromOwnedArray(result);
    }
}
