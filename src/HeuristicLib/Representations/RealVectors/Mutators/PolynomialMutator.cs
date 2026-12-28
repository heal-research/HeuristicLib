using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.RealVectors;

/// <summary>
/// Applies bounded polynomial mutation with distribution index <see cref="Eta"/>.
/// </summary>
/// <remarks>
/// Described as polynomial mutation by Deb and Goyal (1996), A Combined Genetic Adaptive Search (GeneAS) for
/// Engineering Design, Computer Science and Informatics 26(4). This operator follows the bounded variant of the NSGA-II
/// reference implementation published by the Kanpur Genetic Algorithms Laboratory, which pymoo and jMetal also use.
/// </remarks>
[Configuration("RealVector.PolynomialMutator")]
public record PolynomialMutator : SingleCandidateMutator<RealVector, BoundedRealVectorSearchSpace>, IOperatorContract<RealVector>
{
    public ValueArray<ICandidateInvariant<RealVector>> Requires => [new RealVectorBounds([-double.MaxValue], [double.MaxValue])];

    /// <summary>
    /// The result is clamped to the search space bounds, so length and bounds both survive at any distribution index.
    /// </summary>
    public bool? Ensures(ICandidateInvariant<RealVector> invariant) => invariant switch
    {
        RealVectorLength or RealVectorBounds => true,
        _ => null
    };

    /// <summary>The distribution index. Larger values keep the mutant closer to its parent. The expected value is nonnegative.</summary>
    /// <remarks>
    /// Values at or below <c>-1</c> follow the same arithmetic, and the result is clamped to the bounds. Positive
    /// infinity and <c>NaN</c> leave the selected positions unchanged.
    /// </remarks>
    public double Eta { get; init; } = 20;

    public static Parameter<PolynomialMutator, double> EtaParameter { get; } =
        new(nameof(Eta), static mutator => mutator.Eta, static (mutator, value) => mutator with { Eta = value });

    /// <summary>
    /// The positions to change. An integer is an exact count, which is expected to be nonnegative. A fraction is a
    /// per-position probability, expected in <c>[0, 1]</c>, and <c>1.0</c> means all positions.
    /// <see langword="null"/> uses the per-position probability <c>min(0.5, 1 / length)</c>.
    /// </summary>
    /// <remarks>
    /// A negative count and a probability at most zero or <c>NaN</c> change nothing. A count above the vector length and
    /// a probability above one change every position.
    /// </remarks>
    public CountOrFraction? Positions { get; init; }

    public static Parameter<PolynomialMutator, CountOrFraction?> PositionsParameter { get; } =
        new(nameof(Positions), static mutator => mutator.Positions, static (mutator, value) => mutator with { Positions = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [EtaParameter, PositionsParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public override RealVector MutateCandidate(RealVector parent, IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace) =>
        Mutate(parent, random, searchSpace, Eta, Positions);

    public static RealVector Mutate(RealVector candidate, IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace, double eta, CountOrFraction? positions = null)
    {
        if (candidate.Count == searchSpace.Length && searchSpace.HasFiniteBounds)
            return MutateValidated(candidate, random, searchSpace.Minimum, searchSpace.Maximum, eta, positions);

        return Mutate(candidate, random, searchSpace.Minimum, searchSpace.Maximum, eta, positions);
    }

    public static RealVector Mutate(RealVector candidate, IRandomNumberGenerator random, RealVector minimum, RealVector maximum, double eta, CountOrFraction? positions = null)
    {
        BoundedRealVectorSearchSpace.ThrowIfInvalidFiniteBounds(candidate.Count, minimum, maximum);
        return MutateValidated(candidate, random, minimum, maximum, eta, positions);
    }

    private static RealVector MutateValidated(
        RealVector candidate, IRandomNumberGenerator random, RealVector minimum,
        RealVector maximum, double eta, CountOrFraction? positions)
    {
        var length = candidate.Count;
        if (length == 0)
            return candidate;

        var selectedPositions = random.NextPositions(positions ?? CountOrFraction.FromFraction(Math.Min(0.5, 1.0 / length)), length);
        var source = candidate.AsSpan();
        var result = candidate.ToArray();
        var minSpan = minimum.AsSpan();
        var maxSpan = maximum.AsSpan();
        var scalarMin = minSpan.Length == 1;
        var scalarMax = maxSpan.Length == 1;
        var etaPlus1 = eta + 1.0;
        var mutationExponent = 1.0 / etaPlus1;

        foreach (var i in selectedPositions)
        {
            var value = source[i];
            var lowerBound = scalarMin ? minSpan[0] : minSpan[i];
            var upperBound = scalarMax ? maxSpan[0] : maxSpan[i];
            var range = upperBound - lowerBound;
            if (range == 0)
                continue;

            // Work in half units when the width of finite bounds overflows.
            var scale = double.IsFinite(range) ? 1.0 : 0.5;
            var scaledRange = double.IsFinite(range) ? range : (upperBound * 0.5) - (lowerBound * 0.5);
            var distanceFromLowerBound = ((value * scale) - (lowerBound * scale)) / scaledRange;
            var distanceFromUpperBound = ((upperBound * scale) - (value * scale)) / scaledRange;

            var sample = random.NextDouble();
            double mutationOffset;

            if (sample <= 0.5)
            {
                var distanceToBoundary = 1.0 - distanceFromLowerBound;
                var distribution = (2.0 * sample) + ((1.0 - (2.0 * sample)) * Math.Pow(distanceToBoundary, etaPlus1));
                mutationOffset = Math.Pow(distribution, mutationExponent) - 1.0;
            }
            else
            {
                var distanceToBoundary = 1.0 - distanceFromUpperBound;
                var distribution = (2.0 * (1.0 - sample)) + (2.0 * (sample - 0.5) * Math.Pow(distanceToBoundary, etaPlus1));
                mutationOffset = 1.0 - Math.Pow(distribution, mutationExponent);
            }

            // An undefined offset, as from a NaN Eta, or a zero offset leaves the position unchanged.
            if (double.IsNaN(mutationOffset) || mutationOffset == 0.0)
                continue;

            // Halving the value would lose a subnormal coordinate, so only an overflowing range takes the half-unit path.
#pragma warning disable S1244 // exact comparison is the intended semantics here
            var mutatedValue = scale == 1.0
                ? value + (mutationOffset * scaledRange)
                : 2 * ((value * 0.5) + (mutationOffset * scaledRange));
#pragma warning restore S1244
            if (mutatedValue < lowerBound)
                mutatedValue = lowerBound;
            else if (mutatedValue > upperBound)
                mutatedValue = upperBound;

            result[i] = mutatedValue;
        }

        // Clamp any unmutated coordinates in place rather than via a second allocation.
        for (var i = 0; i < length; i++)
        {
            var value = result[i];
            var lower = scalarMin ? minSpan[0] : minSpan[i];
            var upper = scalarMax ? maxSpan[0] : maxSpan[i];
            if (value < lower)
                result[i] = lower;
            else if (value > upper)
                result[i] = upper;
        }

        return RealVector.FromOwnedArray(result);
    }
}
