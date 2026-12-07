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
/// <see cref="ComponentwiseCreator{TCompositeCandidate, TCompositeSearchSpace}"/> needs to create candidates from a creator per component.
/// </remarks>
public interface ICompositeSearchSpace<TCompositeCandidate> : ISearchSpace<TCompositeCandidate>
{
    /// <summary>Assembles a candidate whose components are read from <paramref name="components"/>.</summary>
    TCompositeCandidate Compose(ComponentValues<TCompositeCandidate> components);
}

/// <summary>The created components of one candidate, read by component.</summary>
public readonly struct ComponentValues<TCompositeCandidate>
{
    private readonly ImmutableArray<ComponentBatch> batches;
    private readonly int index;

    internal ComponentValues(ImmutableArray<ComponentBatch> batches, int index)
    {
        this.batches = batches;
        this.index = index;
    }

    /// <exception cref="InvalidOperationException">No component creator created <paramref name="component"/>.</exception>
    public TComponent Get<TCompositeSearchSpace, TComponent, TComponentSearchSpace>(ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> component)
        where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
        where TComponentSearchSpace : class, ISearchSpace<TComponent>
    {
        foreach (var batch in batches)
        {
            if (batch is ComponentBatch<TComponent> typed && Equals(typed.Component, component))
            {
                return typed.Values[index];
            }
        }

        throw new InvalidOperationException($"No component creator creates the component {component.Name}.");
    }
}

internal abstract class ComponentBatch;

internal sealed class ComponentBatch<TComponent>(object component, IReadOnlyList<TComponent> values) : ComponentBatch
{
    public object Component { get; } = component;
    public IReadOnlyList<TComponent> Values { get; } = values;
}

/// <summary>One component of a <see cref="ComponentwiseCreator{TCompositeCandidate, TCompositeSearchSpace}"/> and the creator of that component.</summary>
public interface IComponentCreator<TCompositeCandidate, TCompositeSearchSpace> : IConfigurationNode
    where TCompositeSearchSpace : class, ICompositeSearchSpace<TCompositeCandidate>
{
    /// <summary>Gets the component this creator creates, which compares by value.</summary>
    object Component { get; }

    /// <summary>Resolves the creator of the component, bound to the component problem of the scope's problem.</summary>
    IComponentCreationExecutor Resolve<TSearchState>(ResolutionScope<TCompositeCandidate, TCompositeSearchSpace, IProblem<TCompositeCandidate, TCompositeSearchSpace>, TSearchState> scope)
        where TSearchState : class, ISearchState;
}

public interface IComponentCreationExecutor
{
    internal ComponentBatch Create(int count, IRandomNumberGenerator random);
}

/// <inheritdoc cref="IComponentCreator{TCompositeCandidate, TCompositeSearchSpace}"/>
public sealed record ComponentCreator<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>(
    ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> Component,
    IOperator<Creation, TComponent> Creator)
    : IComponentCreator<TCompositeCandidate, TCompositeSearchSpace>, IOperatorContract<TCompositeCandidate>
    where TCompositeSearchSpace : class, ICompositeSearchSpace<TCompositeCandidate>
    where TComponentSearchSpace : class, ISearchSpace<TComponent>
{
    object IComponentCreator<TCompositeCandidate, TCompositeSearchSpace>.Component => Component;

    public static Parameter<ComponentCreator<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>, IOperator<Creation, TComponent>> CreatorParameter { get; } =
        new(nameof(Creator), static creator => creator.Creator, static (creator, value) => creator with { Creator = value })
        {
            ChildExecution = ComponentOperation.ChildExecution<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>
        };

    public IReadOnlyList<IParameter> GetParameters() => [CreatorParameter];

    public bool? Ensures(ICandidateInvariant<TCompositeCandidate> invariant) => ComponentOperation.Ensures(Component, Creator, invariant);

    public IComponentCreationExecutor Resolve<TSearchState>(ResolutionScope<TCompositeCandidate, TCompositeSearchSpace, IProblem<TCompositeCandidate, TCompositeSearchSpace>, TSearchState> scope)
        where TSearchState : class, ISearchState
    {
        return new Executor(Component, ComponentOperation.Scope(scope, Component).Resolve(Creator));
    }

    private sealed class Executor(object component, ICreationExecutor<TComponent> creator) : IComponentCreationExecutor
    {
        ComponentBatch IComponentCreationExecutor.Create(int count, IRandomNumberGenerator random)
        {
            return new ComponentBatch<TComponent>(component, creator.Create(count, random));
        }
    }
}

/// <summary>Creates every component with the creator of that component and assembles candidates with the search space's <see cref="ICompositeSearchSpace{TCompositeCandidate}.Compose"/>.</summary>
/// <remarks>A component may have one creator only.</remarks>
public sealed record ComponentwiseCreator<TCompositeCandidate, TCompositeSearchSpace>
    : Creator<TCompositeCandidate, TCompositeSearchSpace>, IOperatorContract<TCompositeCandidate>
    where TCompositeSearchSpace : class, ICompositeSearchSpace<TCompositeCandidate>
{
    /// <exception cref="ArgumentException">Two creators create the same component.</exception>
    public ComponentwiseCreator(ValueArray<IComponentCreator<TCompositeCandidate, TCompositeSearchSpace>> componentCreators)
    {
        ComponentCreators = componentCreators;
    }

    /// <summary>Gets the creator of each component, one per component.</summary>
    /// <exception cref="ArgumentException">Two creators create the same component.</exception>
    public ValueArray<IComponentCreator<TCompositeCandidate, TCompositeSearchSpace>> ComponentCreators
    {
        get;
        init
        {
            ComponentOperation.ThrowIfAComponentRepeats(value.Select(componentCreator => componentCreator.Component), "creator", nameof(ComponentCreators));
            field = value;
        }
    }

    public static ListParameter<ComponentwiseCreator<TCompositeCandidate, TCompositeSearchSpace>, IComponentCreator<TCompositeCandidate, TCompositeSearchSpace>> ComponentCreatorsParameter { get; } =
        new(nameof(ComponentCreators), static creator => creator.ComponentCreators, static (creator, value) => creator with { ComponentCreators = value.ToValueArray() });

    public static IReadOnlyList<IParameter> Parameters { get; } = [ComponentCreatorsParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    /// <summary>Answers for an invariant of a component with the answer of that component's creator.</summary>
    public bool? Ensures(ICandidateInvariant<TCompositeCandidate> invariant)
    {
        return ComponentCreators
            .Select(componentCreator => (componentCreator as IOperatorContract<TCompositeCandidate>)?.Ensures(invariant))
            .FirstOrDefault(answer => answer.HasValue);
    }

    protected override ICreationExecutor<TCompositeCandidate> CreateExecutor<TSearchState>(ResolutionScope<TCompositeCandidate, TCompositeSearchSpace, IProblem<TCompositeCandidate, TCompositeSearchSpace>, TSearchState> scope)
    {
        ImmutableArray<IComponentCreationExecutor> componentCreators = [.. ComponentCreators.Select(componentCreator => componentCreator.Resolve(scope))];
        return new Executor(scope.SearchSpace, componentCreators);
    }

    private sealed class Executor(TCompositeSearchSpace searchSpace, ImmutableArray<IComponentCreationExecutor> componentCreators) : CreationExecutor<TCompositeCandidate>
    {
        public override IReadOnlyList<TCompositeCandidate> Create(int count, IRandomNumberGenerator random)
        {
            ImmutableArray<ComponentBatch> batches = [.. componentCreators.Select(componentCreator => componentCreator.Create(count, random))];
            return [.. Enumerable.Range(0, count).Select(index => searchSpace.Compose(new ComponentValues<TCompositeCandidate>(batches, index)))];
        }
    }
}

public static class ComponentwiseCreator
{
    public static ComponentwiseCreator<TCompositeCandidate, TCompositeSearchSpace> Create<TCompositeCandidate, TCompositeSearchSpace>(params IReadOnlyList<IComponentCreator<TCompositeCandidate, TCompositeSearchSpace>> componentCreators)
        where TCompositeSearchSpace : class, ICompositeSearchSpace<TCompositeCandidate>
    {
        return new(componentCreators.ToValueArray());
    }
}

public static class ComponentCreatorExtensions
{
    extension<TComponent>(IOperator<Creation, TComponent> creator)
    {
        /// <summary>Returns this creator as the creator of <paramref name="component"/> in a <see cref="ComponentwiseCreator{TCompositeCandidate, TCompositeSearchSpace}"/>.</summary>
        public ComponentCreator<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> On<TCompositeCandidate, TCompositeSearchSpace, TComponentSearchSpace>(ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> component)
            where TCompositeSearchSpace : class, ICompositeSearchSpace<TCompositeCandidate>
            where TComponentSearchSpace : class, ISearchSpace<TComponent>
        {
            return new(component, creator);
        }
    }
}
