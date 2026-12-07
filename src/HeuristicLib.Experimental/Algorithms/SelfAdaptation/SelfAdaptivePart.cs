using HEAL.HeuristicLib.Encodings.Composite;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Algorithms;

/// <summary>One part of the object parameters paired with the strategy parameters, as a self-adaptive candidate of that part.</summary>
/// <remarks>
/// A self-adaptive operator of the part's representation works on that part paired with its strategy parameters. When the
/// object parameters are a composite, the part sits inside them and the strategy parameters beside them, so no such pair
/// is stored. This component reads the part and the strategy parameters as a pair and writes both back, so the operator
/// lifts onto the whole candidate unchanged, such as a real-vector self-adaptive mutator onto the real-vector part of a
/// mixed candidate whose step sizes belong to that part. It overlaps <see cref="Part"/> and the strategy parameters, and
/// is independent of every other part of the object parameters.
/// </remarks>
public sealed record SelfAdaptivePart<TObject, TObjectSearchSpace, TPart, TPartSearchSpace, TStrategy, TStrategySearchSpace>(ICandidateComponent<TObject, TObjectSearchSpace, TPart, TPartSearchSpace> Part)
    : ICandidateComponent<SelfAdaptiveCandidate<TObject, TStrategy>, SelfAdaptiveSearchSpace<TObject, TObjectSearchSpace, TStrategy, TStrategySearchSpace>, SelfAdaptiveCandidate<TPart, TStrategy>, SelfAdaptiveSearchSpace<TPart, TPartSearchSpace, TStrategy, TStrategySearchSpace>>
    where TObjectSearchSpace : class, ISearchSpace<TObject>
    where TPartSearchSpace : class, ISearchSpace<TPart>
    where TStrategySearchSpace : class, ISearchSpace<TStrategy>
{
    public string Name => $"{Part.Name}+{nameof(SelfAdaptiveCandidate<,>.StrategyParameters)}";

    public SelfAdaptiveCandidate<TPart, TStrategy> Get(SelfAdaptiveCandidate<TObject, TStrategy> composite)
    {
        return new SelfAdaptiveCandidate<TPart, TStrategy>(Part.Get(composite.ObjectParameters), composite.StrategyParameters);
    }

    public SelfAdaptiveCandidate<TObject, TStrategy> With(SelfAdaptiveCandidate<TObject, TStrategy> composite, SelfAdaptiveCandidate<TPart, TStrategy> component)
    {
        return new SelfAdaptiveCandidate<TObject, TStrategy>(Part.With(composite.ObjectParameters, component.ObjectParameters), component.StrategyParameters);
    }

    public SelfAdaptiveSearchSpace<TPart, TPartSearchSpace, TStrategy, TStrategySearchSpace> SearchSpace(SelfAdaptiveSearchSpace<TObject, TObjectSearchSpace, TStrategy, TStrategySearchSpace> searchSpace)
    {
        return new SelfAdaptiveSearchSpace<TPart, TPartSearchSpace, TStrategy, TStrategySearchSpace>(Part.SearchSpace(searchSpace.ObjectParameterSpace), searchSpace.StrategyParameterSpace);
    }
}
