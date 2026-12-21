using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Encodings.Composite;

/// <summary>Some component of a <typeparamref name="TCompositeCandidate"/>, whatever the component's type.</summary>
/// <remarks>
/// Implement <see cref="ICandidateComponent{TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace}"/>.
/// This interface lets components of different types share a list, such as
/// <see cref="ICompositeSearchSpace{TCompositeCandidate}.Components"/>, and compare by value.
/// </remarks>
#pragma warning disable S2326 // the type parameter names whose component this is
public interface ICandidateComponent<TCompositeCandidate>
#pragma warning restore S2326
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
/// The candidate need not have an <see cref="ICompositeSearchSpace{TCompositeCandidate}"/>. Some positions of a plain vector
/// are a component too, and a mutator or crossover on them states what happens to the others, as in
/// <c>mutator.On(component).KeepOthers()</c>.
/// </para>
/// <para>
/// A composite search space contains a candidate only if each component's search space contains that component.
/// Components nest: <see cref="CandidateComponent.Then{TCompositeCandidate, TCompositeSearchSpace, TMiddle, TMiddleSearchSpace, TComponent, TComponentSearchSpace}"/>
/// reaches a component of a component.
/// </para>
/// </remarks>
public interface ICandidateComponent<TCompositeCandidate, in TCompositeSearchSpace, TComponent, out TComponentSearchSpace> : ICandidateComponent<TCompositeCandidate>
    where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
    where TComponentSearchSpace : class, ISearchSpace<TComponent>
{
    TComponent Get(TCompositeCandidate composite);

    TCompositeCandidate With(TCompositeCandidate composite, TComponent component);

    /// <summary>Gets the search space of this component within <paramref name="searchSpace"/>.</summary>
    TComponentSearchSpace SearchSpace(TCompositeSearchSpace searchSpace);
}

/// <summary>Places operators on a component, and reaches components through components, problems and search spaces.</summary>
/// <remarks>
/// For an operator with several roles, state the one <c>On</c> places, as in
/// <c>((IOperator&lt;Mutation, RealVector&gt;)op).On(component)</c>.
/// </remarks>
public static class CandidateComponent
{
    extension<TCompositeCandidate, TCompositeSearchSpace, TMiddle, TMiddleSearchSpace>(ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TMiddle, TMiddleSearchSpace> outer)
        where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
        where TMiddleSearchSpace : class, ISearchSpace<TMiddle>
    {
        /// <summary>Reaches <paramref name="inner"/> through this component, for a composite nested in a composite.</summary>
        public ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> Then<TComponent, TComponentSearchSpace>(
            ICandidateComponent<TMiddle, TMiddleSearchSpace, TComponent, TComponentSearchSpace> inner)
            where TComponentSearchSpace : class, ISearchSpace<TComponent>
        {
            return new NestedComponent<TCompositeCandidate, TCompositeSearchSpace, TMiddle, TMiddleSearchSpace, TComponent, TComponentSearchSpace>(outer, inner);
        }
    }

    extension<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>(ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> component)
        where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
        where TComponentSearchSpace : class, ISearchSpace<TComponent>
    {
        /// <summary>Lifts the invariants of the component's search space to invariants of the composite candidate.</summary>
        public IEnumerable<ICandidateInvariant<TCompositeCandidate>> Invariants(TCompositeSearchSpace searchSpace)
        {
            return component.SearchSpace(searchSpace).Invariants.Select(invariant => (ICandidateInvariant<TCompositeCandidate>)new ComponentInvariant<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>(component, invariant));
        }

        /// <summary>Determines whether the component's search space contains the component of <paramref name="composite"/>.</summary>
        public bool Contains(TCompositeSearchSpace searchSpace, TCompositeCandidate composite)
        {
            return component.SearchSpace(searchSpace).Contains(component.Get(composite));
        }
    }

    extension<TOperation, TComponent>(IOperator<TOperation, TComponent> op)
        where TOperation : IOperation<TOperation>
    {
        /// <summary>Returns the slot of a composite operator in which this operator works on <paramref name="component"/>.</summary>
        public ComponentSlot<TOperation, TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> On<TCompositeCandidate, TCompositeSearchSpace, TComponentSearchSpace>(
            ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> component)
            where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
            where TComponentSearchSpace : class, ISearchSpace<TComponent>
        {
            return new(component, op);
        }
    }

    extension<TCompositeCandidate, TCompositeSearchSpace>(IProblem<TCompositeCandidate, TCompositeSearchSpace> problem)
        where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
    {
        /// <summary>Returns the problem over <paramref name="component"/> of this problem's candidates.</summary>
        public ComponentProblem<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> Component<TComponent, TComponentSearchSpace>(
            ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> component)
            where TComponentSearchSpace : class, ISearchSpace<TComponent>
        {
            return new(problem, component);
        }
    }
}

/// <summary>A component of a component.</summary>
internal sealed record NestedComponent<TCompositeCandidate, TCompositeSearchSpace, TMiddle, TMiddleSearchSpace, TComponent, TComponentSearchSpace>(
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
/// are checked against them like any other invariant. Validation checks an operator on a component against the
/// component's search space instead.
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
