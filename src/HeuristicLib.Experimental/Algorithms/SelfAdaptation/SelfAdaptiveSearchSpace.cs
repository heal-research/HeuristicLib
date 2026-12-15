using HEAL.HeuristicLib.Encodings.Composite;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Algorithms;

/// <summary>
/// Self-adaptive candidates whose object parameters belong to <see cref="ObjectParameterSpace"/> and whose strategy
/// parameters belong to <see cref="StrategyParameterSpace"/>.
/// </summary>
/// <remarks>
/// The object parameters and the strategy parameters are two independent components, so creators and crossovers
/// combine one operator for each.
/// </remarks>
public sealed record SelfAdaptiveSearchSpace<TObject, TObjectSearchSpace, TStrategy, TStrategySearchSpace>(TObjectSearchSpace ObjectParameterSpace, TStrategySearchSpace StrategyParameterSpace)
    : ICompositeSearchSpace<SelfAdaptiveCandidate<TObject, TStrategy>>
    where TObjectSearchSpace : class, ISearchSpace<TObject>
    where TStrategySearchSpace : class, ISearchSpace<TStrategy>
{
    public static ICandidateComponent<SelfAdaptiveCandidate<TObject, TStrategy>, SelfAdaptiveSearchSpace<TObject, TObjectSearchSpace, TStrategy, TStrategySearchSpace>, TObject, TObjectSearchSpace> ObjectParameters { get; } = new ObjectParametersComponent();

    public static ICandidateComponent<SelfAdaptiveCandidate<TObject, TStrategy>, SelfAdaptiveSearchSpace<TObject, TObjectSearchSpace, TStrategy, TStrategySearchSpace>, TStrategy, TStrategySearchSpace> StrategyParameters { get; } = new StrategyParametersComponent();

    public bool Contains(SelfAdaptiveCandidate<TObject, TStrategy> candidate)
    {
        return ObjectParameters.Contains(this, candidate) && StrategyParameters.Contains(this, candidate);
    }

    public ValueArray<ICandidateInvariant<SelfAdaptiveCandidate<TObject, TStrategy>>> Invariants => [.. ObjectParameters.Invariants(this), .. StrategyParameters.Invariants(this)];

    public IReadOnlyList<ICandidateComponent<SelfAdaptiveCandidate<TObject, TStrategy>>> Components => [ObjectParameters, StrategyParameters];

    public SelfAdaptiveCandidate<TObject, TStrategy> Compose(ComponentValues<SelfAdaptiveCandidate<TObject, TStrategy>> components)
    {
        return new SelfAdaptiveCandidate<TObject, TStrategy>(components.Get(ObjectParameters), components.Get(StrategyParameters));
    }

    internal sealed record ObjectParametersComponent
        : ICandidateComponent<SelfAdaptiveCandidate<TObject, TStrategy>, SelfAdaptiveSearchSpace<TObject, TObjectSearchSpace, TStrategy, TStrategySearchSpace>, TObject, TObjectSearchSpace>
    {
        public string Name => nameof(SelfAdaptiveCandidate<,>.ObjectParameters);

        public TObject Get(SelfAdaptiveCandidate<TObject, TStrategy> composite) => composite.ObjectParameters;

        public SelfAdaptiveCandidate<TObject, TStrategy> With(SelfAdaptiveCandidate<TObject, TStrategy> composite, TObject component) => composite with { ObjectParameters = component };

        public TObjectSearchSpace SearchSpace(SelfAdaptiveSearchSpace<TObject, TObjectSearchSpace, TStrategy, TStrategySearchSpace> searchSpace) => searchSpace.ObjectParameterSpace;
    }

    internal sealed record StrategyParametersComponent
        : ICandidateComponent<SelfAdaptiveCandidate<TObject, TStrategy>, SelfAdaptiveSearchSpace<TObject, TObjectSearchSpace, TStrategy, TStrategySearchSpace>, TStrategy, TStrategySearchSpace>
    {
        public string Name => nameof(SelfAdaptiveCandidate<,>.StrategyParameters);

        public TStrategy Get(SelfAdaptiveCandidate<TObject, TStrategy> composite) => composite.StrategyParameters;

        public SelfAdaptiveCandidate<TObject, TStrategy> With(SelfAdaptiveCandidate<TObject, TStrategy> composite, TStrategy component) => composite with { StrategyParameters = component };

        public TStrategySearchSpace SearchSpace(SelfAdaptiveSearchSpace<TObject, TObjectSearchSpace, TStrategy, TStrategySearchSpace> searchSpace) => searchSpace.StrategyParameterSpace;
    }
}
