using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Representations;

namespace HEAL.HeuristicLib.RealVectors;

/// <summary>
/// Adds normal noise with standard deviation <see cref="MutationStrength"/> to the selected positions, then clamps to the
/// search space bounds.
/// </summary>
/// <remarks>
/// Described as the Gaussian mutation of evolution strategies by Rechenberg (1973), Evolutionsstrategie: Optimierung
/// technischer Systeme nach Prinzipien der biologischen Evolution, Frommann-Holzboog, and by Schwefel (1981), Numerical
/// Optimization of Computer Models, Wiley. Mutating all positions with fixed step sizes follows Beyer and Schwefel
/// (2002), Evolution Strategies: A Comprehensive Introduction, Natural Computing 1(1).
/// </remarks>
[Configuration("RealVector.GaussianMutator")]
public record GaussianMutator
    : Mutator<RealVector, BoundedRealVectorSearchSpace>, IOperatorContract<RealVector>
{
    /// <summary>
    /// The result is clamped to the search space bounds, preserving length and bounds.
    /// </summary>
    public bool? Ensures(ICandidateInvariant<RealVector> invariant) => invariant switch
    {
        RealVectorLength or RealVectorBounds => true,
        _ => null
    };

    public GaussianMutator(CountOrFraction positions, double mutationStrength)
    {
        Positions = positions;
        MutationStrength = mutationStrength;
    }

    /// <summary>
    /// The positions to change. An integer is an exact count, which is expected to be nonnegative. A fraction is a
    /// per-position probability, expected in <c>[0, 1]</c>, and <c>1.0</c> means all positions.
    /// </summary>
    /// <remarks>
    /// A negative count and a probability at most zero or <c>NaN</c> change nothing. A count above the vector length and
    /// a probability above one change every position.
    /// </remarks>
    public CountOrFraction Positions { get; init; }

    /// <summary>
    /// The standard deviation of the normal noise added to each selected position. The expected value is nonnegative
    /// and finite.
    /// </summary>
    /// <remarks>
    /// A negative strength mirrors the noise. An infinite strength moves a selected position to the bound on the side
    /// of its normal sample, and <c>NaN</c> leaves the positions unchanged.
    /// </remarks>
    public double MutationStrength { get; init; }

    /// <summary>
    /// Scales <see cref="MutationStrength"/> during the run, or <see langword="null"/> to leave it unchanged.
    /// </summary>
    public IConfigurationNode<IAdaptation>? MutationStrengthAdaptation { get; init; }

    public static Parameter<GaussianMutator, CountOrFraction> PositionsParameter { get; } =
        new(nameof(Positions), static mutator => mutator.Positions, static (mutator, value) => mutator with { Positions = value });

    public static Parameter<GaussianMutator, double> MutationStrengthParameter { get; } =
        new(nameof(MutationStrength), static mutator => mutator.MutationStrength, static (mutator, value) => mutator with { MutationStrength = value });

    public static Parameter<GaussianMutator, IConfigurationNode<IAdaptation>?> MutationStrengthAdaptationParameter { get; } =
        new(nameof(MutationStrengthAdaptation), static mutator => mutator.MutationStrengthAdaptation, static (mutator, value) => mutator with { MutationStrengthAdaptation = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [PositionsParameter, MutationStrengthParameter, MutationStrengthAdaptationParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override IMutationExecutor<RealVector> CreateExecutor<TRunSearchState>(ResolutionScope<RealVector, BoundedRealVectorSearchSpace, IProblem<RealVector, BoundedRealVectorSearchSpace>, TRunSearchState> scope)
    {
        return new Executor(Positions, MutationStrength, scope.ResolveOptional(MutationStrengthAdaptation), searchSpace: scope.SearchSpace, scope.CancellationToken);
    }

    private sealed class Executor(CountOrFraction positions, double mutationStrength, IAdaptation? adaptation, BoundedRealVectorSearchSpace searchSpace, CancellationToken cancellationToken)
        : MutationExecutor<RealVector>
    {
        public override IReadOnlyList<RealVector> Mutate(IReadOnlyList<RealVector> parents, IRandomNumberGenerator random)
        {
            return BatchExecution.Execute(
                parents,
                (searchSpace, positions, mutationStrength: adaptation?.Apply(mutationStrength) ?? mutationStrength),
                static (parent, itemRandom, parameters) => GaussianMutator.Mutate(parent, itemRandom, parameters.searchSpace, parameters.positions, parameters.mutationStrength),
                random,
                1,
                cancellationToken);
        }
    }

    public static RealVector Mutate(RealVector candidate, IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace, CountOrFraction positions, double mutationStrength)
    {
        return Mutate(candidate, random, searchSpace.Minimum, searchSpace.Maximum, positions, mutationStrength);
    }

    public static RealVector Mutate(RealVector candidate, IRandomNumberGenerator random, RealVector minimum, RealVector maximum, CountOrFraction positions, double mutationStrength)
    {
        var length = candidate.Count;
        if (!Vector.AreBroadcastableTo(length, minimum, maximum))
            throw new ArgumentException("Minimum and maximum must each have length 1 or match the candidate length.");

        if (length == 0)
            return candidate;

        var newElements = candidate.ToArray();
        foreach (var index in random.NextPositions(positions, length))
        {
            // NaN comes from a NaN strength, an infinite strength times a zero sample, or opposite infinities in the
            // sum; none of them moves the position.
            var mutated = newElements[index] + random.NextNormal(sigma: mutationStrength);
            if (!double.IsNaN(mutated))
                newElements[index] = mutated;
        }

        // Clamp in place with the same sequential bound order as RealVector.Clamp to avoid a second allocation.
        var minSpan = minimum.AsSpan();
        var maxSpan = maximum.AsSpan();
        var scalarMin = minSpan.Length == 1;
        var scalarMax = maxSpan.Length == 1;
        for (var i = 0; i < length; i++)
        {
            var value = newElements[i];
            var lower = scalarMin ? minSpan[0] : minSpan[i];
            var upper = scalarMax ? maxSpan[0] : maxSpan[i];
            if (value < lower)
                value = lower;
            if (value > upper)
                value = upper;
            newElements[i] = value;
        }

        return RealVector.FromOwnedArray(newElements);
    }
}
