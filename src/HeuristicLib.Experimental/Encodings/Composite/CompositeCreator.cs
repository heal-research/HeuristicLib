using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Creators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Encodings.Composite;

/// <summary>The creator of one component's values in a <see cref="CompositeCreator{TCompositeCandidate, TCompositeSearchSpace}"/>.</summary>
/// <remarks>
/// <para>
/// Create one with <c>creator.On(component)</c>. Unlike a component mutator or crossover it is no operator on whole
/// candidates: it creates the values of its component only, and no candidate exists yet that the other components could
/// come from. Use it only as a part of a composite creator, which assembles each candidate from the values of every
/// component.
/// </para>
/// <para>
/// Only <see cref="ComponentCreator{TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace}"/>
/// derives from this record, so every component creator pairs a component with a creator of the component's type.
/// Components and creators are open to any author, the record that pairs them is not.
/// </para>
/// <para>
/// Each executor of the composite creator binds the creators it combines to component problems of its own. To keep
/// an executor across child scopes, such as the turns of a cycle, share the composite creator. Sharing a creator it
/// combines has no effect there.
/// </para>
/// </remarks>
public abstract record ComponentCreator<TCompositeCandidate, TCompositeSearchSpace> : IConfigurationNode
    where TCompositeSearchSpace : class, ICompositeSearchSpace<TCompositeCandidate>
{
    private protected ComponentCreator()
    {
    }

    public abstract IReadOnlyList<IParameter> GetParameters();

    internal abstract ICandidateComponent CreatedComponent { get; }

    internal abstract IComponentCreationExecutor Resolve<TSearchState>(ResolutionScope<TCompositeCandidate, TCompositeSearchSpace, IProblem<TCompositeCandidate, TCompositeSearchSpace>, TSearchState> scope)
        where TSearchState : class, ISearchState;
}

/// <inheritdoc cref="ComponentCreator{TCompositeCandidate, TCompositeSearchSpace}"/>
/// <param name="Component">The component whose values <paramref name="Creator"/> creates.</param>
/// <param name="Creator">The creator of the component's values, bound to the component problem of the run's problem.</param>
public sealed record ComponentCreator<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>(
    ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> Component,
    IOperator<Creation, TComponent> Creator)
    : ComponentCreator<TCompositeCandidate, TCompositeSearchSpace>
    where TCompositeSearchSpace : class, ICompositeSearchSpace<TCompositeCandidate>
    where TComponentSearchSpace : class, ISearchSpace<TComponent>
{
    public static Parameter<ComponentCreator<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>, IOperator<Creation, TComponent>> CreatorParameter { get; } =
        new(nameof(Creator), static componentCreator => componentCreator.Creator, static (componentCreator, value) => componentCreator with { Creator = value })
        {
            ChildExecution = ComponentExecution.ChildExecution<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>,
            ChildSearchSpace = static (componentCreator, searchSpace) => ComponentExecution.ChildSearchSpace(componentCreator.Component, searchSpace)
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

/// <summary>Creates the values of one component for a batch of candidates, as the executor of a component creator.</summary>
internal interface IComponentCreationExecutor
{
    IReadOnlyList<object?> Create(int count, IRandomNumberGenerator random);
}

/// <summary>Creates every component with the creator of that component and assembles candidates with the search space's <see cref="ICompositeSearchSpace{TCompositeCandidate}.Compose"/>.</summary>
/// <remarks>
/// <para>
/// Each of the search space's <see cref="ICompositeSearchSpace{TCompositeCandidate}.Components"/> needs exactly one
/// component creator. Validation checks this, and checks each component's creator against the component's search space.
/// </para>
/// <para>
/// Each component creator creates the whole batch from its own random stream, forked by its position, so two components
/// with equal creators still get independent values.
/// </para>
/// </remarks>
public sealed record CompositeCreator<TCompositeCandidate, TCompositeSearchSpace>(ValueArray<ComponentCreator<TCompositeCandidate, TCompositeSearchSpace>> ComponentCreators)
    : Creator<TCompositeCandidate, TCompositeSearchSpace>
    where TCompositeSearchSpace : class, ICompositeSearchSpace<TCompositeCandidate>
{
    public static ListParameter<CompositeCreator<TCompositeCandidate, TCompositeSearchSpace>, ComponentCreator<TCompositeCandidate, TCompositeSearchSpace>> ComponentCreatorsParameter { get; } =
        new(nameof(ComponentCreators), static creator => creator.ComponentCreators, static (creator, value) => creator with { ComponentCreators = value.ToValueArray() });

    public static IReadOnlyList<IParameter> Parameters { get; } = [ComponentCreatorsParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        ComponentExecution.RequireOneOperatorPerComponent<TCompositeCandidate>(context, [.. ComponentCreators.Select(componentCreator => componentCreator.CreatedComponent)], ComponentCreatorsParameter, "creator");
    }

    protected override ICreationExecutor<TCompositeCandidate> CreateExecutor<TSearchState>(ResolutionScope<TCompositeCandidate, TCompositeSearchSpace, IProblem<TCompositeCandidate, TCompositeSearchSpace>, TSearchState> scope)
    {
        ImmutableArray<(ICandidateComponent Component, IComponentCreationExecutor Creator)> componentCreators =
            [.. ComponentCreators.Select(creator => (creator.CreatedComponent, creator.Resolve(scope)))];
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
    public static CompositeCreator<TCompositeCandidate, TCompositeSearchSpace> Create<TCompositeCandidate, TCompositeSearchSpace>(params IReadOnlyList<ComponentCreator<TCompositeCandidate, TCompositeSearchSpace>> componentCreators)
        where TCompositeSearchSpace : class, ICompositeSearchSpace<TCompositeCandidate>
    {
        return new(componentCreators.ToValueArray());
    }
}
