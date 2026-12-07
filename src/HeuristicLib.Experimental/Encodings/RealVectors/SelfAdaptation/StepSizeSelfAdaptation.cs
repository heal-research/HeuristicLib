using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Encodings.Composite;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Encodings.RealVectors;

/// <summary>
/// Self-adaptation of mutation step sizes for one real-vector component of a problem's candidate: the self-adaptive
/// candidate carries the step sizes as its strategy parameters and decodes to its object parameters, the problem's
/// candidate.
/// </summary>
/// <remarks>
/// The step sizes are an ordinary real-vector component, one per position of <see cref="AdaptedComponent"/> or one for
/// all of them, fixed when the search space is derived (Beyer and Schwefel, 2002, Evolution Strategies: A Comprehensive
/// Introduction, Natural Computing 1(1)). They are positive and do not fall below <see cref="MinimumStepSize"/>.
/// <para>
/// Lift operators onto <see cref="ObjectParameters"/> and <see cref="StepSizes"/>, and real-vector self-adaptive
/// operators, such as <see cref="LogNormalSelfAdaptiveMutator"/>, onto <see cref="Adapted"/>.
/// </para>
/// </remarks>
public sealed record StepSizeSelfAdaptation<TCandidate, TSearchSpace>(
    ICandidateComponent<TCandidate, TSearchSpace, RealVector, BoundedRealVectorSearchSpace> AdaptedComponent,
    bool StepSizePerPosition)
    : IDecoder<SelfAdaptive<TCandidate, RealVector>, SelfAdaptiveSpace<TCandidate, TSearchSpace, RealVector, BoundedRealVectorSearchSpace>, TCandidate, TSearchSpace>
    where TSearchSpace : class, ISearchSpace<TCandidate>
{
    /// <summary>The lower bound of every step size.</summary>
    public double MinimumStepSize { get; init; } = 1e-12;

    /// <summary>The problem's candidate within a self-adaptive candidate.</summary>
    public SelfAdaptiveSpace<TCandidate, TSearchSpace, RealVector, BoundedRealVectorSearchSpace>.ObjectParametersComponent ObjectParameters =>
        SelfAdaptiveSpace<TCandidate, TSearchSpace, RealVector, BoundedRealVectorSearchSpace>.ObjectParameters;

    /// <summary>The step sizes within a self-adaptive candidate.</summary>
    public SelfAdaptiveSpace<TCandidate, TSearchSpace, RealVector, BoundedRealVectorSearchSpace>.StrategyParametersComponent StepSizes =>
        SelfAdaptiveSpace<TCandidate, TSearchSpace, RealVector, BoundedRealVectorSearchSpace>.StrategyParameters;

    /// <summary>The adapted component together with its step sizes, as a real-vector self-adaptive candidate.</summary>
    public FocusedComponent<TCandidate, TSearchSpace, RealVector, BoundedRealVectorSearchSpace, RealVector, BoundedRealVectorSearchSpace> Adapted => new(AdaptedComponent);

    /// <exception cref="InvalidOperationException"><see cref="MinimumStepSize"/> is not positive and finite.</exception>
    public SelfAdaptiveSpace<TCandidate, TSearchSpace, RealVector, BoundedRealVectorSearchSpace> SearchSpace(TSearchSpace searchSpace)
    {
        if (!(MinimumStepSize > 0) || !double.IsFinite(MinimumStepSize))
        {
            throw new InvalidOperationException($"{nameof(MinimumStepSize)} must be positive and finite.");
        }

        var length = StepSizePerPosition ? AdaptedComponent.SearchSpace(searchSpace).Length : 1;
        return new SelfAdaptiveSpace<TCandidate, TSearchSpace, RealVector, BoundedRealVectorSearchSpace>(
            searchSpace, new BoundedRealVectorSearchSpace(length, MinimumStepSize, double.PositiveInfinity));
    }

    public TCandidate Decode(SelfAdaptive<TCandidate, RealVector> genotype, TSearchSpace searchSpace)
    {
        return genotype.ObjectParameters;
    }
}

public static class StepSizeSelfAdaptation
{
    /// <summary>Adapts mutation step sizes for a real-vector problem.</summary>
    /// <param name="stepSizePerPosition">Whether every position has its own step size, rather than one for all.</param>
    public static StepSizeSelfAdaptation<RealVector, BoundedRealVectorSearchSpace> ForVectors(bool stepSizePerPosition = true)
    {
        return new(WholeCandidate<RealVector, BoundedRealVectorSearchSpace>.Instance, stepSizePerPosition);
    }

    /// <summary>Adapts mutation step sizes for one real-vector component of a composite problem's candidate.</summary>
    /// <param name="component">The component whose step sizes the candidates carry.</param>
    /// <param name="stepSizePerPosition">Whether every position has its own step size, rather than one for all.</param>
    public static StepSizeSelfAdaptation<TCandidate, TSearchSpace> For<TCandidate, TSearchSpace>(
        ICandidateComponent<TCandidate, TSearchSpace, RealVector, BoundedRealVectorSearchSpace> component, bool stepSizePerPosition = true)
        where TSearchSpace : class, ISearchSpace<TCandidate>
    {
        return new(component, stepSizePerPosition);
    }
}
