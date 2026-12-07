using HEAL.HeuristicLib.Encodings.Composite;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Algorithms;

/// <summary>
/// One component of the object parameters together with all strategy parameters, viewed as a self-adaptive candidate
/// of that component.
/// </summary>
/// <remarks>
/// It lets a self-adaptive operator of the component's own representation work on a composite problem, such as a
/// real-vector self-adaptive mutator on the real-vector component of a mixed candidate. It is a virtual component: it
/// overlaps <see cref="Part"/> within the object parameters and the strategy parameters, and is independent of every
/// other component of the object parameters.
/// </remarks>
public sealed record FocusedComponent<TObject, TObjectSearchSpace, TPart, TPartSearchSpace, TStrategy, TStrategySearchSpace>(ICandidateComponent<TObject, TObjectSearchSpace, TPart, TPartSearchSpace> Part)
    : ICandidateComponent<SelfAdaptive<TObject, TStrategy>, SelfAdaptiveSpace<TObject, TObjectSearchSpace, TStrategy, TStrategySearchSpace>, SelfAdaptive<TPart, TStrategy>, SelfAdaptiveSpace<TPart, TPartSearchSpace, TStrategy, TStrategySearchSpace>>
    where TObjectSearchSpace : class, ISearchSpace<TObject>
    where TPartSearchSpace : class, ISearchSpace<TPart>
    where TStrategySearchSpace : class, ISearchSpace<TStrategy>
{
    public string Name => $"{Part.Name}+{nameof(SelfAdaptive<,>.StrategyParameters)}";

    public SelfAdaptive<TPart, TStrategy> Get(SelfAdaptive<TObject, TStrategy> composite)
    {
        return new SelfAdaptive<TPart, TStrategy>(Part.Get(composite.ObjectParameters), composite.StrategyParameters);
    }

    public SelfAdaptive<TObject, TStrategy> With(SelfAdaptive<TObject, TStrategy> composite, SelfAdaptive<TPart, TStrategy> component)
    {
        return new SelfAdaptive<TObject, TStrategy>(Part.With(composite.ObjectParameters, component.ObjectParameters), component.StrategyParameters);
    }

    public SelfAdaptiveSpace<TPart, TPartSearchSpace, TStrategy, TStrategySearchSpace> SearchSpace(SelfAdaptiveSpace<TObject, TObjectSearchSpace, TStrategy, TStrategySearchSpace> searchSpace)
    {
        return new SelfAdaptiveSpace<TPart, TPartSearchSpace, TStrategy, TStrategySearchSpace>(Part.SearchSpace(searchSpace.ObjectParameterSpace), searchSpace.StrategyParameterSpace);
    }
}
