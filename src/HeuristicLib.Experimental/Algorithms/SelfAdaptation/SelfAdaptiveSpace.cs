using HEAL.HeuristicLib.Encodings.Composite;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Algorithms;

/// <summary>
/// Self-adaptive candidates whose object parameters belong to <see cref="ObjectParameterSpace"/> and whose strategy
/// parameters belong to <see cref="StrategyParameterSpace"/>.
/// </summary>
/// <remarks>
/// The object parameters and the strategy parameters are two independent components, so operators of each space lift
/// onto them, and creators and crossovers combine per component.
/// </remarks>
public sealed record SelfAdaptiveSpace<TObject, TObjectSearchSpace, TStrategy, TStrategySearchSpace>(TObjectSearchSpace ObjectParameterSpace, TStrategySearchSpace StrategyParameterSpace)
    : ICompositeSearchSpace<SelfAdaptive<TObject, TStrategy>>
    where TObjectSearchSpace : class, ISearchSpace<TObject>
    where TStrategySearchSpace : class, ISearchSpace<TStrategy>
{
    public static ObjectParametersComponent ObjectParameters => new();

    public static StrategyParametersComponent StrategyParameters => new();

    public bool Contains(SelfAdaptive<TObject, TStrategy> candidate)
    {
        return ObjectParameters.Contains(this, candidate) && StrategyParameters.Contains(this, candidate);
    }

    public ValueArray<ICandidateInvariant<SelfAdaptive<TObject, TStrategy>>> Invariants => [.. ObjectParameters.Invariants(this), .. StrategyParameters.Invariants(this)];

    public IReadOnlyList<object> Components => [ObjectParameters, StrategyParameters];

    public SelfAdaptive<TObject, TStrategy> Compose(ComponentValues<SelfAdaptive<TObject, TStrategy>> components)
    {
        return new SelfAdaptive<TObject, TStrategy>(components.Get(ObjectParameters), components.Get(StrategyParameters));
    }

    public sealed record ObjectParametersComponent
        : ICandidateComponent<SelfAdaptive<TObject, TStrategy>, SelfAdaptiveSpace<TObject, TObjectSearchSpace, TStrategy, TStrategySearchSpace>, TObject, TObjectSearchSpace>
    {
        public string Name => nameof(SelfAdaptive<,>.ObjectParameters);

        public TObject Get(SelfAdaptive<TObject, TStrategy> composite) => composite.ObjectParameters;

        public SelfAdaptive<TObject, TStrategy> With(SelfAdaptive<TObject, TStrategy> composite, TObject component) => composite with { ObjectParameters = component };

        public TObjectSearchSpace SearchSpace(SelfAdaptiveSpace<TObject, TObjectSearchSpace, TStrategy, TStrategySearchSpace> searchSpace) => searchSpace.ObjectParameterSpace;
    }

    public sealed record StrategyParametersComponent
        : ICandidateComponent<SelfAdaptive<TObject, TStrategy>, SelfAdaptiveSpace<TObject, TObjectSearchSpace, TStrategy, TStrategySearchSpace>, TStrategy, TStrategySearchSpace>
    {
        public string Name => nameof(SelfAdaptive<,>.StrategyParameters);

        public TStrategy Get(SelfAdaptive<TObject, TStrategy> composite) => composite.StrategyParameters;

        public SelfAdaptive<TObject, TStrategy> With(SelfAdaptive<TObject, TStrategy> composite, TStrategy component) => composite with { StrategyParameters = component };

        public TStrategySearchSpace SearchSpace(SelfAdaptiveSpace<TObject, TObjectSearchSpace, TStrategy, TStrategySearchSpace> searchSpace) => searchSpace.StrategyParameterSpace;
    }
}
