using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.RealVectors;

/// <summary>
/// Displaces selected coordinates by signed, randomly weighted fractions of their finite search intervals.
/// </summary>
/// <remarks>
/// Described as the mutation operator of the breeder genetic algorithm (BGA) by Mühlenbein and Schlierkamp-Voosen
/// (1993), Predictive Models for the Breeder Genetic Algorithm I. Continuous Parameter Optimization, Evolutionary
/// Computation 1(1).
/// </remarks>
[Configuration("RealVector.BreederGeneticAlgorithmMutator")]
public record BreederGeneticAlgorithmMutator : SingleCandidateMutator<RealVector, BoundedRealVectorSearchSpace>, IOperatorContract<RealVector>
{
    /// <summary>
    /// The positions to change. An integer is an exact count, which is expected to be nonnegative. A fraction is a
    /// per-position probability, expected in <c>[0, 1]</c>, and <c>1.0</c> means all positions.
    /// <see langword="null"/> uses the per-position probability <c>1 / length</c>.
    /// </summary>
    /// <remarks>
    /// A negative count and a probability at most zero or <c>NaN</c> change nothing. A count above the vector length and
    /// a probability above one change every position.
    /// </remarks>
    public CountOrFraction? Positions { get; init; }

    /// <summary>
    /// A multiplier on each coordinate's search interval. The expected value is positive and finite.
    /// </summary>
    /// <remarks>
    /// A negative factor mirrors the step, whose sign is random anyway. An infinite factor moves a position with a
    /// nonzero delta to a bound. Zero and <c>NaN</c> return the candidate without drawing.
    /// </remarks>
    public double SearchIntervalFactor { get; init; } = 0.1;

    public static Parameter<BreederGeneticAlgorithmMutator, CountOrFraction?> PositionsParameter { get; } =
        new(nameof(Positions), static mutator => mutator.Positions, static (mutator, value) => mutator with { Positions = value });

    public static Parameter<BreederGeneticAlgorithmMutator, double> SearchIntervalFactorParameter { get; } =
        new(nameof(SearchIntervalFactor), static mutator => mutator.SearchIntervalFactor, static (mutator, value) => mutator with { SearchIntervalFactor = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [PositionsParameter, SearchIntervalFactorParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public ValueArray<ICandidateInvariant<RealVector>> Requires => [new RealVectorBounds([-double.MaxValue], [double.MaxValue])];

    public bool? Ensures(ICandidateInvariant<RealVector> invariant) => invariant switch
    {
        RealVectorLength or RealVectorBounds => true,
        _ => null
    };

    public override RealVector MutateCandidate(RealVector parent, IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace) =>
        Mutate(parent, random, searchSpace, Positions, SearchIntervalFactor);

    public static RealVector Mutate(RealVector candidate, IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace,
        CountOrFraction? positions = null, double searchIntervalFactor = 0.1)
    {
        return Mutate(candidate, random, searchSpace.Minimum, searchSpace.Maximum, positions, searchIntervalFactor);
    }

    public static RealVector Mutate(RealVector candidate, IRandomNumberGenerator random, RealVector minimum, RealVector maximum,
        CountOrFraction? positions = null, double searchIntervalFactor = 0.1)
    {
        var length = candidate.Count;
        BoundedRealVectorSearchSpace.ThrowIfInvalidFiniteBounds(length, minimum, maximum);
        var selectedPositions = random.NextPositions(positions ?? CountOrFraction.FromFraction(1.0 / length), length);
        if (length == 0 || searchIntervalFactor == 0 || double.IsNaN(searchIntervalFactor))
            return candidate;

        double[] result = [.. candidate];
        foreach (var index in selectedPositions)
        {
            var delta = 0.0;
            var weight = 1.0;
            for (var bit = 0; bit < 16; bit++)
            {
                if (random.NextBool(1.0 / 16))
                    delta += weight;
                weight *= 0.5;
            }

            var sign = random.NextBool() ? 1 : -1;
            var lower = minimum.BroadcastAt(index);
            var upper = maximum.BroadcastAt(index);
            var range = upper - lower;
            if (delta == 0 || range == 0)
                continue;

            var value = candidate[index];
            if (double.IsFinite(range))
            {
                // A step that overflows is at least the width, so it reaches the bound on its side.
                var step = (searchIntervalFactor * delta) * range;
                result[index] = Math.Clamp(value + sign * step, lower, upper);
            }
            else
            {
                // Finite bounds whose width overflows: work in half units, where the width is finite and halving the
                // large bounds is exact.
                var halfStep = (searchIntervalFactor * delta) * (upper * 0.5 - lower * 0.5);
                result[index] = 2 * Math.Clamp(value * 0.5 + sign * halfStep, lower * 0.5, upper * 0.5);
            }
        }

        return RealVector.FromOwnedArray(result);
    }
}
