using System.Collections;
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

/// <summary>The created components of one candidate, read by component.</summary>
public readonly struct ComponentValues<TCompositeCandidate>
{
    private readonly IReadOnlyDictionary<ICandidateComponent<TCompositeCandidate>, IEnumerable> created;
    private readonly int index;

    internal ComponentValues(IReadOnlyDictionary<ICandidateComponent<TCompositeCandidate>, IEnumerable> created, int index)
    {
        this.created = created;
        this.index = index;
    }

    /// <exception cref="InvalidOperationException">No slot of the composite creator creates <paramref name="component"/>.</exception>
    public TComponent Get<TCompositeSearchSpace, TComponent, TComponentSearchSpace>(ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> component)
        where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
        where TComponentSearchSpace : class, ISearchSpace<TComponent>
    {
        if (!created.TryGetValue(component, out var values))
        {
            throw new InvalidOperationException($"The composite creator has no creator for the component {component.Name}.");
        }

        // The slot of a component holds a creator of the component's type, so its values are a list of that type.
        return ((IReadOnlyList<TComponent>)values)[index];
    }
}
