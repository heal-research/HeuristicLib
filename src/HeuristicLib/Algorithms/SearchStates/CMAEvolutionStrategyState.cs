using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.Algorithms;

/// <summary>The candidates one generation of a <see cref="CMAEvolutionStrategy"/> sampled, and what it learned from them.</summary>
/// <remarks>
/// Besides random numbers, the next generation depends only on <see cref="Distribution"/>,
/// <see cref="GenerationsWithEqualBest"/> and the best objective vector of the population. A run that receives this
/// state as its initial state therefore continues the search, and an interceptor steers it by replacing
/// <see cref="Distribution"/>. The strategy does not keep the best candidate it has found, so the population may hold
/// only worse ones.
/// </remarks>
#pragma warning disable S101
public record CMAEvolutionStrategyState : PopulationState<RealVector>
#pragma warning restore S101
{
    /// <summary>Gets the distribution learned from the population, which the next generation is sampled from.</summary>
    public required CMADistribution Distribution { get; init; }

    /// <summary>Gets the number of generations in a row, including this one, whose best candidates have equal quality.</summary>
    public int GenerationsWithEqualBest { get; init; } = 1;

    /// <summary>Gets why the strategy ends with this state, or <see langword="null"/> while it can continue.</summary>
    /// <remarks>A run that receives a state with a reason as its initial state produces no further state.</remarks>
    public CMAStopReason? StopReason { get; init; }
}

/// <summary>The normal distribution a <see cref="CMAEvolutionStrategy"/> samples from, with the paths that adapt it.</summary>
/// <remarks>
/// A sample is <c>Mean + StepSize * Scales * y</c>, element by element, where <c>y</c> is normally distributed with
/// mean zero and <see cref="Covariance"/>. The paths belong to the same scaled coordinates as <c>y</c>.
/// </remarks>
#pragma warning disable S101
public sealed record CMADistribution
#pragma warning restore S101
{
    /// <summary>Gets the center of the samples, before they are mapped into the bounds of the search space.</summary>
    /// <remarks>
    /// Away from the bounds, a sample and its candidate are usually the same. Near and outside them they differ, so use
    /// <see cref="GetMeanCandidate"/> to read the mean as a solution.
    /// </remarks>
    public required RealVector Mean { get; init; }

    /// <summary>Gets the step size σ, as a factor of the initial step sizes. It starts at one.</summary>
    public double StepSize { get; init; } = 1;

    /// <summary>Gets the unit each variable is measured in: its initial step size, or zero for a variable with equal bounds.</summary>
    public required RealVector Scales { get; init; }

    /// <summary>Gets the symmetric covariance matrix C, which starts as the identity.</summary>
    public required RealMatrix Covariance { get; init; }

    /// <summary>Gets the evolution path that adapts <see cref="StepSize"/>.</summary>
    public required RealVector StepSizePath { get; init; }

    /// <summary>Gets the evolution path that adapts <see cref="Covariance"/>.</summary>
    public required RealVector CovariancePath { get; init; }

    /// <summary>Gets the number of generations the distribution has learned from.</summary>
    public int Generation { get; init; }

    /// <summary>Gets the standard deviation of the samples in each variable.</summary>
    public RealVector StandardDeviations => new(Scales.Select((scale, i) => StepSize * Math.Abs(scale) * Math.Sqrt(Covariance[i, i])));

    /// <summary>Gets the candidate at the mean, which always lies within the bounds of the search space.</summary>
    /// <remarks>
    /// The strategy never evaluates it. For a noisy objective, it is a better estimate of the optimum than the best
    /// sampled candidate, whose quality may be luck.
    /// </remarks>
    public RealVector GetMeanCandidate(BoundedRealVectorSearchSpace searchSpace) => new SmoothBounds(searchSpace).Map(Mean);
}

/// <summary>Why a <see cref="CMAEvolutionStrategy"/> ended by itself.</summary>
public enum CMAStopReason
{
    /// <summary>The standard deviation of every variable that can change fell below 1e-12 of its initial value.</summary>
    Converged,

    /// <summary>The samples spread 10,000 times wider than at the start. The initial step sizes were far too small, or the search diverges.</summary>
    Diverged,

    /// <summary>The best candidates of many generations in a row had equal quality, as on a constant function or at an optimum that rounding hides.</summary>
    EqualBest,

    /// <summary>A step in some direction has become too small to change the mean in double precision.</summary>
    PrecisionExhausted,

    /// <summary>The condition number of the covariance matrix exceeded 1e14, or the matrix is no longer positive definite.</summary>
    IllConditioned
}
