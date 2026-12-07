using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Encodings.Composite;

/// <summary>A component of a composite candidate, whatever its types.</summary>
/// <remarks>
/// Implement <see cref="ICandidateComponent{TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace}"/>.
/// This interface lets components of different types share a list, such as
/// <see cref="ICompositeSearchSpace{TCompositeCandidate}.Components"/>, and compare by value.
/// </remarks>
public interface ICandidateComponent
{
    /// <summary>Gets a short label for diagnostics, such as <c>Tour</c>.</summary>
    /// <remarks>It only labels the component in messages. Components compare by value, and the label identifies nothing.</remarks>
    string Name => GetType().Name;
}

/// <summary>
/// Identifies one component of a composite candidate: how to read it, how to replace it, and where its search space is
/// inside the composite search space.
/// </summary>
/// <remarks>
/// It is a value strategy. Implement it as a stateless record so that configurations holding it compare by value and
/// stay serializable. <see cref="With"/> returns a new candidate and leaves every other component unchanged, which is
/// what lets operators on different components of one candidate compose.
/// <para>
/// A composite search space contains a candidate only if each component's search space contains that component.
/// Components nest: <see cref="CandidateComponent.Then{TCompositeCandidate, TCompositeSearchSpace, TMiddle, TMiddleSearchSpace, TComponent, TComponentSearchSpace}"/>
/// reaches a component of a component.
/// </para>
/// </remarks>
public interface ICandidateComponent<TCompositeCandidate, in TCompositeSearchSpace, TComponent, out TComponentSearchSpace> : ICandidateComponent
    where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
    where TComponentSearchSpace : class, ISearchSpace<TComponent>
{
    TComponent Get(TCompositeCandidate composite);

    TCompositeCandidate With(TCompositeCandidate composite, TComponent component);

    /// <summary>Gets the search space of this component within <paramref name="searchSpace"/>.</summary>
    TComponentSearchSpace SearchSpace(TCompositeSearchSpace searchSpace);
}

public static class CandidateComponent
{
    /// <summary>Reaches <paramref name="inner"/> through <paramref name="outer"/>, for a composite nested in a composite.</summary>
    public static NestedComponent<TCompositeCandidate, TCompositeSearchSpace, TMiddle, TMiddleSearchSpace, TComponent, TComponentSearchSpace> Then<TCompositeCandidate, TCompositeSearchSpace, TMiddle, TMiddleSearchSpace, TComponent, TComponentSearchSpace>(
        this ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TMiddle, TMiddleSearchSpace> outer,
        ICandidateComponent<TMiddle, TMiddleSearchSpace, TComponent, TComponentSearchSpace> inner)
        where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
        where TMiddleSearchSpace : class, ISearchSpace<TMiddle>
        where TComponentSearchSpace : class, ISearchSpace<TComponent>
    {
        return new(outer, inner);
    }

    /// <summary>Lifts the invariants of the component's search space to invariants of the composite candidate.</summary>
    public static IEnumerable<ICandidateInvariant<TCompositeCandidate>> Invariants<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>(
        this ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> component, TCompositeSearchSpace searchSpace)
        where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
        where TComponentSearchSpace : class, ISearchSpace<TComponent>
    {
        return component.SearchSpace(searchSpace).Invariants.Select(invariant => (ICandidateInvariant<TCompositeCandidate>)new ComponentInvariant<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>(component, invariant));
    }

    /// <summary>Determines whether the component's search space contains the component of <paramref name="composite"/>.</summary>
    public static bool Contains<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>(
        this ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> component, TCompositeSearchSpace searchSpace, TCompositeCandidate composite)
        where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
        where TComponentSearchSpace : class, ISearchSpace<TComponent>
    {
        return component.SearchSpace(searchSpace).Contains(component.Get(composite));
    }
}

/// <summary>A component of a component.</summary>
public sealed record NestedComponent<TCompositeCandidate, TCompositeSearchSpace, TMiddle, TMiddleSearchSpace, TComponent, TComponentSearchSpace>(
    ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TMiddle, TMiddleSearchSpace> Outer,
    ICandidateComponent<TMiddle, TMiddleSearchSpace, TComponent, TComponentSearchSpace> Inner)
    : ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>
    where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
    where TMiddleSearchSpace : class, ISearchSpace<TMiddle>
    where TComponentSearchSpace : class, ISearchSpace<TComponent>
{
    public string Name => $"{Outer.Name}.{Inner.Name}";

    public TComponent Get(TCompositeCandidate composite) => Inner.Get(Outer.Get(composite));

    public TCompositeCandidate With(TCompositeCandidate composite, TComponent component) => Outer.With(composite, Inner.With(Outer.Get(composite), component));

    public TComponentSearchSpace SearchSpace(TCompositeSearchSpace searchSpace) => Inner.SearchSpace(Outer.SearchSpace(searchSpace));
}

/// <summary>An invariant of one component, stated of the composite candidate.</summary>
/// <remarks>
/// A composite search space states the invariants of its components this way, so operators on whole composite candidates
/// are checked against them like any other invariant. An operator lifted onto a component states none of them; validation
/// checks the operator it lifts against the component's search space instead.
/// </remarks>
public sealed record ComponentInvariant<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>(
    ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> Component,
    ICandidateInvariant<TComponent> Invariant)
    : ICandidateInvariant<TCompositeCandidate>
    where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
    where TComponentSearchSpace : class, ISearchSpace<TComponent>
{
    public string Name => $"{Component.Name}.{Invariant.Name}";

    public bool Holds(TCompositeCandidate candidate) => Invariant.Holds(Component.Get(candidate));

    public bool Implies(ICandidateInvariant<TCompositeCandidate> other)
    {
        return other is ComponentInvariant<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> componentInvariant
            && Equals(Component, componentInvariant.Component)
            && Invariant.Implies(componentInvariant.Invariant);
    }
}
