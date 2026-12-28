using HEAL.HeuristicLib.CompositeCandidates;
using HEAL.HeuristicLib.Decoding;

namespace HEAL.HeuristicLib.RealVectors;

/// <summary>
/// Self-adaptation of mutation step sizes for one real-vector component of a problem's candidate: the self-adaptive
/// candidate carries the step sizes as its strategy parameters and decodes to its object parameters, the problem's
/// candidate.
/// </summary>
/// <remarks>
/// The step sizes are an ordinary real-vector component, one per position of <see cref="AdaptedComponent"/> or one for
/// all of them, fixed when the search space is derived (Beyer and Schwefel, 2002, Evolution Strategies: A Comprehensive
/// Introduction, Natural Computing 1(1)). They lie between <see cref="MinimumStepSize"/> and <see cref="double.MaxValue"/>;
/// the upper bound keeps them finite, so a mutation never multiplies an infinite step size by a zero draw.
/// <para>
/// Place operators on <see cref="ObjectParameters"/> and <see cref="StepSizes"/>, and real-vector self-adaptive
/// operators, such as <see cref="LogNormalSelfAdaptiveMutator"/>, on <see cref="Adapted"/>.
/// </para>
/// </remarks>
public sealed record StepSizeSelfAdaptation<TCandidate, TSearchSpace>(
    ICandidateComponent<TCandidate, TSearchSpace, RealVector, BoundedRealVectorSearchSpace> AdaptedComponent,
    bool StepSizePerPosition)
    : IDecoder<SelfAdaptiveCandidate<TCandidate, RealVector>, SelfAdaptiveSearchSpace<TCandidate, TSearchSpace, RealVector, BoundedRealVectorSearchSpace>, TCandidate, TSearchSpace>
    where TSearchSpace : class, ISearchSpace<TCandidate>
{
    /// <summary>The lower bound of every step size, a small positive number.</summary>
    /// <remarks>
    /// A minimum of zero or below lets step sizes reach zero, which stops mutating their positions, and a negative step
    /// size mutates like its absolute value. NaN and positive infinity bound nothing; see
    /// <see cref="StepSizeSelfAdaptation.IsValidMinimumStepSize"/>.
    /// </remarks>
    public double MinimumStepSize { get; init; } = StepSizeSelfAdaptation.DefaultMinimumStepSize;

    /// <summary>The problem's candidate within a self-adaptive candidate.</summary>
    public ICandidateComponent<SelfAdaptiveCandidate<TCandidate, RealVector>, SelfAdaptiveSearchSpace<TCandidate, TSearchSpace, RealVector, BoundedRealVectorSearchSpace>, TCandidate, TSearchSpace> ObjectParameters => SelfAdaptiveSearchSpace<TCandidate, TSearchSpace, RealVector, BoundedRealVectorSearchSpace>.ObjectParameters;

    /// <summary>The step sizes within a self-adaptive candidate.</summary>
    public ICandidateComponent<SelfAdaptiveCandidate<TCandidate, RealVector>, SelfAdaptiveSearchSpace<TCandidate, TSearchSpace, RealVector, BoundedRealVectorSearchSpace>, RealVector, BoundedRealVectorSearchSpace> StepSizes => SelfAdaptiveSearchSpace<TCandidate, TSearchSpace, RealVector, BoundedRealVectorSearchSpace>.StrategyParameters;

    /// <summary>The adapted component together with its step sizes, as a real-vector self-adaptive candidate.</summary>
    public SelfAdaptivePart<TCandidate, TSearchSpace, RealVector, BoundedRealVectorSearchSpace, RealVector, BoundedRealVectorSearchSpace> Adapted => new(AdaptedComponent);

    /// <exception cref="InvalidOperationException">
    /// <see cref="MinimumStepSize"/> is not valid by <see cref="StepSizeSelfAdaptation.IsValidMinimumStepSize"/>.
    /// </exception>
    public SelfAdaptiveSearchSpace<TCandidate, TSearchSpace, RealVector, BoundedRealVectorSearchSpace> DeriveSearchSpace(TSearchSpace searchSpace)
    {
        if (!StepSizeSelfAdaptation.IsValidMinimumStepSize(MinimumStepSize))
        {
            throw new InvalidOperationException($"{nameof(MinimumStepSize)} is {MinimumStepSize}, which bounds no step size; it must be a number up to {double.MaxValue}.");
        }

        var length = StepSizePerPosition ? AdaptedComponent.DeriveSearchSpace(searchSpace).Length : 1;
        return new SelfAdaptiveSearchSpace<TCandidate, TSearchSpace, RealVector, BoundedRealVectorSearchSpace>(
            searchSpace, new BoundedRealVectorSearchSpace(length, MinimumStepSize, double.MaxValue));
    }

    public TCandidate Decode(SelfAdaptiveCandidate<TCandidate, RealVector> genotype, TSearchSpace searchSpace)
    {
        return genotype.ObjectParameters;
    }
}

public static class StepSizeSelfAdaptation
{
    internal const double DefaultMinimumStepSize = 1e-12;

    /// <summary>
    /// Determines whether <paramref name="minimumStepSize"/> bounds step sizes from below: any number up to
    /// <see cref="double.MaxValue"/>, the largest step size, but neither NaN nor positive infinity.
    /// </summary>
    public static bool IsValidMinimumStepSize(double minimumStepSize)
    {
        return minimumStepSize <= double.MaxValue;
    }

    /// <summary>Adapts mutation step sizes for a real-vector problem.</summary>
    /// <param name="stepSizePerPosition">Whether every position has its own step size, rather than one for all.</param>
    /// <param name="minimumStepSize">The lower bound of every step size, expected to be a small positive number.</param>
    public static StepSizeSelfAdaptation<RealVector, BoundedRealVectorSearchSpace> ForVectors(
        bool stepSizePerPosition = true, double minimumStepSize = DefaultMinimumStepSize)
    {
        return For(WholeCandidate<RealVector, BoundedRealVectorSearchSpace>.Instance, stepSizePerPosition, minimumStepSize);
    }

    /// <summary>Adapts mutation step sizes for one real-vector component of a composite problem's candidate.</summary>
    /// <param name="component">The component whose step sizes the candidates carry.</param>
    /// <param name="stepSizePerPosition">Whether every position has its own step size, rather than one for all.</param>
    /// <param name="minimumStepSize">The lower bound of every step size, expected to be a small positive number.</param>
    public static StepSizeSelfAdaptation<TCandidate, TSearchSpace> For<TCandidate, TSearchSpace>(
        ICandidateComponent<TCandidate, TSearchSpace, RealVector, BoundedRealVectorSearchSpace> component,
        bool stepSizePerPosition = true, double minimumStepSize = DefaultMinimumStepSize)
        where TSearchSpace : class, ISearchSpace<TCandidate>
    {
        return new(component, stepSizePerPosition) { MinimumStepSize = minimumStepSize };
    }
}
