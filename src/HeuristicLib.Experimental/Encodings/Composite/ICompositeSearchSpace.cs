using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Encodings.Composite;

/// <summary>A search space of composite candidates that can assemble a candidate from its components.</summary>
/// <remarks>
/// Components decompose a candidate and <see cref="Compose"/> assembles one, which is what
/// <see cref="CompositeCreator{TCompositeCandidate, TCompositeSearchSpace}"/> needs to create candidates from a creator per component.
/// </remarks>
public interface ICompositeSearchSpace<TCompositeCandidate> : ISearchSpace<TCompositeCandidate>
{
    /// <summary>Gets the components <see cref="Compose"/> reads, each comparing by value.</summary>
    /// <remarks>
    /// A composite creator, crossover or mutator needs one slot for each of them and for no other component, unless a
    /// composite crossover or mutator states where the others come from.
    /// </remarks>
    IReadOnlyList<ICandidateComponent<TCompositeCandidate>> Components { get; }

    /// <summary>Assembles a candidate whose components are read from <paramref name="components"/>.</summary>
    TCompositeCandidate Compose(ComponentValues<TCompositeCandidate> components);
}
