using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Creators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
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
    /// <remarks>A composite creator, crossover or mutator needs one operator for each of them and for no other component.</remarks>
    IReadOnlyList<ICandidateComponent> Components { get; }

    /// <summary>Assembles a candidate whose components are read from <paramref name="components"/>.</summary>
    TCompositeCandidate Compose(ComponentValues<TCompositeCandidate> components);
}

/// <summary>The created components of one candidate, read by component.</summary>
public readonly struct ComponentValues<TCompositeCandidate>
{
    private readonly IReadOnlyDictionary<ICandidateComponent, object?> values;

    internal ComponentValues(IReadOnlyDictionary<ICandidateComponent, object?> values)
    {
        this.values = values;
    }

    /// <exception cref="InvalidOperationException">No component creator created <paramref name="component"/>.</exception>
    public TComponent Get<TCompositeSearchSpace, TComponent, TComponentSearchSpace>(ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> component)
        where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
        where TComponentSearchSpace : class, ISearchSpace<TComponent>
    {
        if (!values.TryGetValue(component, out var value))
        {
            throw new InvalidOperationException($"No entry of the composite creator creates the component {component.Name}.");
        }

        // The creator of a component creates values of the component's type only, null included.
        return (TComponent)value!;
    }
}

/// <summary>The creator of one component's values in a <see cref="CompositeCreator{TCompositeCandidate, TCompositeSearchSpace}"/>.</summary>
/// <remarks>
/// <para>
/// Create one with <c>component.CreatedBy(creator)</c>. An entry creates the values of its component only and is no
/// creator of composite candidates, unlike a component mutator or crossover, which is an operator on the whole candidate.
/// A composite creator assembles each candidate from the values of every component.
/// </para>
/// <para>
/// Only <see cref="ComponentCreatorEntry{TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace}"/>
/// derives from this record, so every entry pairs a component with a creator of the component's type. Components and
/// creators are open to any author, the entry that pairs them is not.
/// </para>
/// <para>
/// Each executor of the composite creator binds the creators of its entries to component problems of its own. To keep an
/// executor across child scopes, such as the turns of a cycle, share the composite creator. Sharing the creator of an
/// entry alone has no effect there.
/// </para>
/// </remarks>
public abstract record ComponentCreatorEntry<TCompositeCandidate, TCompositeSearchSpace> : IConfigurationNode
    where TCompositeSearchSpace : class, ICompositeSearchSpace<TCompositeCandidate>
{
    private protected ComponentCreatorEntry()
    {
    }

    public abstract IReadOnlyList<IParameter> GetParameters();

    internal abstract ICandidateComponent CreatedComponent { get; }

    internal abstract IComponentCreationExecutor Resolve<TSearchState>(ResolutionScope<TCompositeCandidate, TCompositeSearchSpace, IProblem<TCompositeCandidate, TCompositeSearchSpace>, TSearchState> scope)
        where TSearchState : class, ISearchState;
}

/// <inheritdoc cref="ComponentCreatorEntry{TCompositeCandidate, TCompositeSearchSpace}"/>
/// <param name="Component">The component whose values <paramref name="Creator"/> creates.</param>
/// <param name="Creator">The creator of the component's values, bound to the component problem of the run's problem.</param>
public sealed record ComponentCreatorEntry<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>(
    ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> Component,
    IOperator<Creation, TComponent> Creator)
    : ComponentCreatorEntry<TCompositeCandidate, TCompositeSearchSpace>
    where TCompositeSearchSpace : class, ICompositeSearchSpace<TCompositeCandidate>
    where TComponentSearchSpace : class, ISearchSpace<TComponent>
{
    public static Parameter<ComponentCreatorEntry<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>, IOperator<Creation, TComponent>> CreatorParameter { get; } =
        new(nameof(Creator), static entry => entry.Creator, static (entry, value) => entry with { Creator = value })
        {
            ChildExecution = ComponentExecution.ChildExecution<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>,
            ChildSearchSpace = static (entry, searchSpace) => ComponentExecution.ChildSearchSpace(entry.Component, searchSpace)
        };

    public override IReadOnlyList<IParameter> GetParameters() => [CreatorParameter];

    internal override ICandidateComponent CreatedComponent => Component;

    internal override IComponentCreationExecutor Resolve<TSearchState>(ResolutionScope<TCompositeCandidate, TCompositeSearchSpace, IProblem<TCompositeCandidate, TCompositeSearchSpace>, TSearchState> scope)
    {
        return new Executor(Component, ComponentExecution.Scope(scope, Component).Resolve(Creator));
    }

    private sealed class Executor(ICandidateComponent component, ICreationExecutor<TComponent> creator) : IComponentCreationExecutor
    {
        public IReadOnlyList<object?> Create(int count, IRandomNumberGenerator random)
        {
            var created = creator.Create(count, random);
            ComponentExecution.ThrowIfCountDiffers(created.Count, count, component, "creator");
            return [.. created.Select(value => (object?)value)];
        }
    }
}

/// <summary>Creates the values of one component for a batch of candidates, as the executor of a component creator entry.</summary>
internal interface IComponentCreationExecutor
{
    IReadOnlyList<object?> Create(int count, IRandomNumberGenerator random);
}

/// <summary>Creates every component with the creator of that component and assembles candidates with the search space's <see cref="ICompositeSearchSpace{TCompositeCandidate}.Compose"/>.</summary>
/// <remarks>
/// <para>
/// Each of the search space's <see cref="ICompositeSearchSpace{TCompositeCandidate}.Components"/> needs exactly one
/// entry. Validation checks this, and checks each component's creator against the component's search space.
/// </para>
/// <para>
/// Each entry creates the whole batch from its own random stream, forked by the entry's position, so two components with
/// equal creators still get independent values.
/// </para>
/// </remarks>
public sealed record CompositeCreator<TCompositeCandidate, TCompositeSearchSpace>(ValueArray<ComponentCreatorEntry<TCompositeCandidate, TCompositeSearchSpace>> ComponentCreators)
    : Creator<TCompositeCandidate, TCompositeSearchSpace>
    where TCompositeSearchSpace : class, ICompositeSearchSpace<TCompositeCandidate>
{
    public static ListParameter<CompositeCreator<TCompositeCandidate, TCompositeSearchSpace>, ComponentCreatorEntry<TCompositeCandidate, TCompositeSearchSpace>> ComponentCreatorsParameter { get; } =
        new(nameof(ComponentCreators), static creator => creator.ComponentCreators, static (creator, value) => creator with { ComponentCreators = value.ToValueArray() });

    public static IReadOnlyList<IParameter> Parameters { get; } = [ComponentCreatorsParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        ComponentExecution.RequireOneOperatorPerComponent<TCompositeCandidate>(context, [.. ComponentCreators.Select(entry => entry.CreatedComponent)], ComponentCreatorsParameter, "creator");
    }

    protected override ICreationExecutor<TCompositeCandidate> CreateExecutor<TSearchState>(ResolutionScope<TCompositeCandidate, TCompositeSearchSpace, IProblem<TCompositeCandidate, TCompositeSearchSpace>, TSearchState> scope)
    {
        ImmutableArray<(ICandidateComponent Component, IComponentCreationExecutor Creator)> componentCreators =
            [.. ComponentCreators.Select(entry => (entry.CreatedComponent, entry.Resolve(scope)))];
        return new Executor(scope.SearchSpace, componentCreators);
    }

    private sealed class Executor(TCompositeSearchSpace searchSpace, ImmutableArray<(ICandidateComponent Component, IComponentCreationExecutor Creator)> componentCreators)
        : CreationExecutor<TCompositeCandidate>
    {
        // Each component creator creates the whole batch, so a creator that spreads its values over a batch still does.
        public override IReadOnlyList<TCompositeCandidate> Create(int count, IRandomNumberGenerator random)
        {
            var created = componentCreators.Select((entry, index) => (entry.Component, Values: entry.Creator.Create(count, random.Fork(index)))).ToList();
            return [.. Enumerable.Range(0, count).Select(index => searchSpace.Compose(new ComponentValues<TCompositeCandidate>(created.ToDictionary(entry => entry.Component, entry => entry.Values[index]))))];
        }
    }
}

public static class CompositeCreator
{
    public static CompositeCreator<TCompositeCandidate, TCompositeSearchSpace> Create<TCompositeCandidate, TCompositeSearchSpace>(params IReadOnlyList<ComponentCreatorEntry<TCompositeCandidate, TCompositeSearchSpace>> componentCreators)
        where TCompositeSearchSpace : class, ICompositeSearchSpace<TCompositeCandidate>
    {
        return new(componentCreators.ToValueArray());
    }
}

public static class ComponentCreatorEntryExtensions
{
    extension<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>(ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> component)
        where TCompositeSearchSpace : class, ICompositeSearchSpace<TCompositeCandidate>
        where TComponentSearchSpace : class, ISearchSpace<TComponent>
    {
        /// <summary>Returns the entry of a <see cref="CompositeCreator{TCompositeCandidate, TCompositeSearchSpace}"/> that creates this component with <paramref name="creator"/>.</summary>
        public ComponentCreatorEntry<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> CreatedBy(IOperator<Creation, TComponent> creator)
        {
            return new(component, creator);
        }
    }
}
