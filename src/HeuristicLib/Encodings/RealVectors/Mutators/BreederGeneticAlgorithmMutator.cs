using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Encodings.RealVectors;

/// <summary>
/// Displaces selected coordinates by signed, randomly weighted fractions of their finite search intervals.
/// </summary>
/// <remarks>
/// Described as the mutation operator of the breeder genetic algorithm (BGA) by Mühlenbein and Schlierkamp-Voosen
/// (1993), Predictive Models for the Breeder Genetic Algorithm I. Continuous Parameter Optimization, Evolutionary
/// Computation 1(1).
/// </remarks>
public record BreederGeneticAlgorithmMutator : SingleCandidateMutator<RealVector, BoundedRealVectorSearchSpace>, IOperatorContract<RealVector>
{
    /// <summary>
    /// An integer is an exact count of positions to change, and a count above the vector length changes all of them. A
    /// fraction is a per-position probability, and <c>1.0</c> means all positions.
    /// <see langword="null"/> uses the per-position probability <c>1 / length</c>.
    /// </summary>
    public CountOrFraction? Positions { get; init; }

    /// <summary>
    /// A finite, nonnegative multiplier on each coordinate's search interval.
    /// </summary>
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

    protected override IMutationExecutor<RealVector> CreateExecutor<TRunSearchState>(
        ResolutionScope<RealVector, BoundedRealVectorSearchSpace, IProblem<RealVector, BoundedRealVectorSearchSpace>, TRunSearchState> scope)
    {
        if (!double.IsFinite(SearchIntervalFactor) || SearchIntervalFactor < 0)
            throw new InvalidOperationException("SearchIntervalFactor must be finite and nonnegative.");
        return base.CreateExecutor(scope);
    }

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
        RealVectorOperatorValidation.Nonnegative(searchIntervalFactor, nameof(searchIntervalFactor));
        var length = candidate.Count;
        RealVectorOperatorValidation.FiniteBounds(length, minimum, maximum);
        var selectedPositions = random.NextPositions(positions ?? CountOrFraction.FromFraction(1.0 / length), length);
        if (length == 0 || searchIntervalFactor == 0)
            return candidate;

        var result = candidate.ToArray();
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
            var lower = minimum[minimum.Count == 1 ? 0 : index];
            var upper = maximum[maximum.Count == 1 ? 0 : index];
            var range = upper - lower;
            if (delta == 0 || range == 0)
                continue;

            var step = (searchIntervalFactor * delta) * range;
            var value = candidate[index];
            if (double.IsFinite(step))
            {
                result[index] = Math.Clamp(value + sign * step, lower, upper);
            }
            else
            {
                // Work in half units when the width or displacement can overflow before adding it.
                var halfRange = double.IsFinite(range) ? range * 0.5 : upper * 0.5 - lower * 0.5;
                var halfStep = (searchIntervalFactor * delta) * halfRange;
                result[index] = 2 * Math.Clamp(value * 0.5 + sign * halfStep, lower * 0.5, upper * 0.5);
            }
        }

        return RealVector.FromOwnedArray(result);
    }
}
