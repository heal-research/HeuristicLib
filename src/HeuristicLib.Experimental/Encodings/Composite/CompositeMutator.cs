using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Encodings.Composite;

/// <summary>A mutator of one component of composite candidates, as a part of a <see cref="CompositeMutator{TCompositeCandidate, TCompositeSearchSpace}"/>.</summary>
/// <remarks>
/// Create one with <c>mutator.On(component)</c>. It is a mutator of whole candidates that works on
/// <see cref="MutatedComponent"/> only, so it can also be used alone.
/// <para>
/// Derive from it for a mutator that binds to its component in another way. A derived mutator returns one result per
/// input in the same order, computes it from the values of its own component only, and
/// leaves every other component as it is. It must not read other components, because a composite
/// mutator passes it candidates whose other components may already have changed. One that needs a concrete problem type
/// overrides <see cref="IConfigurationNode.Supports"/> to require it and casts the problem of its scope.
/// </para>
/// </remarks>
public abstract record ComponentMutator<TCompositeCandidate, TCompositeSearchSpace> : Mutator<TCompositeCandidate, TCompositeSearchSpace>
    where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
{
    /// <summary>Gets the component this mutator works on, which compares by value.</summary>
    public abstract ICandidateComponent MutatedComponent { get; }
}

/// <summary>
/// Mutates one component of composite candidates with a mutator of that component and leaves the other components
/// unchanged.
/// </summary>
/// <remarks>
/// Create one with <c>mutator.On(component)</c>. It is a mutator of whole candidates, so use it alone, mutate every
/// component with a <see cref="CompositeMutator{TCompositeCandidate, TCompositeSearchSpace}"/>, or mutate one component per
/// candidate with <see cref="ChoosePerItem{TOperation, TCandidate}"/> over component mutators.
/// <para>
/// <see cref="Mutator"/> binds to the
/// <see cref="ComponentProblem{TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace}"/> of the run's
/// problem, so it sees the component's search space, and validation checks it against that search space.
/// </para>
/// <para>
/// Each executor of this mutator binds <see cref="Mutator"/> to a component problem of its own. To keep an executor across
/// child scopes, such as the turns of a cycle, share this mutator. Sharing <see cref="Mutator"/> alone has no effect there.
/// </para>
/// </remarks>
public sealed record ComponentMutator<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>(
    ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> Component,
    IOperator<Mutation, TComponent> Mutator)
    : ComponentMutator<TCompositeCandidate, TCompositeSearchSpace>
    where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
    where TComponentSearchSpace : class, ISearchSpace<TComponent>
{
    public override ICandidateComponent MutatedComponent => Component;

    public static Parameter<ComponentMutator<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>, IOperator<Mutation, TComponent>> MutatorParameter { get; } =
        new(nameof(Mutator), static mutator => mutator.Mutator, static (mutator, value) => mutator with { Mutator = value })
        {
            ChildExecution = ComponentExecution.ChildExecution<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>,
            ChildSearchSpace = static (mutator, searchSpace) => ComponentExecution.ChildSearchSpace(mutator.Component, searchSpace)
        };

    public static IReadOnlyList<IParameter> Parameters { get; } = [MutatorParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override IMutationExecutor<TCompositeCandidate> CreateExecutor<TSearchState>(ResolutionScope<TCompositeCandidate, TCompositeSearchSpace, IProblem<TCompositeCandidate, TCompositeSearchSpace>, TSearchState> scope)
    {
        var mutator = ComponentExecution.Scope<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace, TSearchState>(scope, Component).Resolve(Mutator);
        return new Executor(Component, mutator);
    }

    private sealed class Executor(ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> component, IMutationExecutor<TComponent> mutator)
        : MutationExecutor<TCompositeCandidate>
    {
        public override IReadOnlyList<TCompositeCandidate> Mutate(IReadOnlyList<TCompositeCandidate> parents, IRandomNumberGenerator random)
        {
            var mutated = mutator.Mutate([.. parents.Select(component.Get)], random);
            ComponentExecution.ThrowIfCountDiffers(mutated.Count, parents.Count, component, "mutator");
            return [.. parents.Zip(mutated, component.With)];
        }
    }
}

/// <summary>Mutates every component of composite candidates with the mutator of that component.</summary>
/// <remarks>
/// <para>
/// Each of the search space's <see cref="ICompositeSearchSpace{TCompositeCandidate}.Components"/> needs exactly one
/// mutator, which validation checks. Leave a component unchanged with
/// <see cref="NoChangeMutator{TCandidate}"/> on it, and mutate one component alone with its component mutator.
/// </para>
/// <para>
/// Each mutator works on its own component, unlike in a <see cref="PipelineMutator{TCandidate}"/>, where each mutator
/// continues with the result of the one before. Their order therefore decides only which random stream each one draws
/// from, forked by its position. This holds when the components are independent, as the properties of a record are.
/// Mutate one randomly chosen component per candidate with
/// <see cref="ChoosePerItem.Create{TOperation, TCandidate}(IReadOnlyList{IOperator{TOperation, TCandidate}})"/> over the
/// component mutators instead. Validation checks each component's mutator against the component's search space.
/// </para>
/// <para>
/// Its entries are component mutators. To name, time, count or observe one, wrap the mutator it lifts, as in
/// <c>mutator.Named("swap").On(component)</c>. A substitution that replaces an entry with a wrapper throws.
/// </para>
/// </remarks>
public sealed record CompositeMutator<TCompositeCandidate, TCompositeSearchSpace>(ValueArray<ComponentMutator<TCompositeCandidate, TCompositeSearchSpace>> ComponentMutators)
    : Mutator<TCompositeCandidate, TCompositeSearchSpace>
    where TCompositeSearchSpace : class, ICompositeSearchSpace<TCompositeCandidate>
{
    public static ListParameter<CompositeMutator<TCompositeCandidate, TCompositeSearchSpace>, ComponentMutator<TCompositeCandidate, TCompositeSearchSpace>> ComponentMutatorsParameter { get; } =
        new(nameof(ComponentMutators), static mutator => mutator.ComponentMutators, static (mutator, value) => mutator with { ComponentMutators = value.ToValueArray() });

    public static IReadOnlyList<IParameter> Parameters { get; } = [ComponentMutatorsParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        ComponentExecution.RequireOneOperatorPerComponent<TCompositeCandidate>(context, [.. ComponentMutators.Select(componentMutator => componentMutator.MutatedComponent)], ComponentMutatorsParameter, "mutator");
    }

    protected override IMutationExecutor<TCompositeCandidate> CreateExecutor<TSearchState>(ResolutionScope<TCompositeCandidate, TCompositeSearchSpace, IProblem<TCompositeCandidate, TCompositeSearchSpace>, TSearchState> scope)
    {
        ImmutableArray<(ICandidateComponent Component, IMutationExecutor<TCompositeCandidate> Mutator)> componentMutators =
            [.. ComponentMutators.Select(componentMutator => (componentMutator.MutatedComponent, scope.Resolve(componentMutator)))];
        return new Executor(componentMutators);
    }

    private sealed class Executor(ImmutableArray<(ICandidateComponent Component, IMutationExecutor<TCompositeCandidate> Mutator)> componentMutators)
        : MutationExecutor<TCompositeCandidate>
    {
        public override IReadOnlyList<TCompositeCandidate> Mutate(IReadOnlyList<TCompositeCandidate> parents, IRandomNumberGenerator random)
        {
            var mutated = parents;
            foreach (var (component, mutator, index) in componentMutators.Select((entry, index) => (entry.Component, entry.Mutator, index)))
            {
                mutated = mutator.Mutate(mutated, random.Fork(index));
                ComponentExecution.ThrowIfCountDiffers(mutated.Count, parents.Count, component, "mutator");
            }

            return mutated;
        }
    }
}

public static class CompositeMutator
{
    public static CompositeMutator<TCompositeCandidate, TCompositeSearchSpace> Create<TCompositeCandidate, TCompositeSearchSpace>(
        params IReadOnlyList<ComponentMutator<TCompositeCandidate, TCompositeSearchSpace>> componentMutators)
        where TCompositeSearchSpace : class, ICompositeSearchSpace<TCompositeCandidate>
    {
        return new(componentMutators.ToValueArray());
    }
}
