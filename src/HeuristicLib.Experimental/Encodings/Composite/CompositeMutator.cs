using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Encodings.Composite;

/// <summary>A mutator of one component of composite candidates, as a part of a <see cref="CompositeMutator{TCompositeCandidate, TCompositeSearchSpace}"/>.</summary>
/// <remarks>
/// Create one with <see cref="ComponentOperatorExtensions"/>: <c>mutator.On(component)</c> returns a
/// <see cref="ComponentMutator{TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace}"/>.
/// <typeparamref name="TCompositeSearchSpace"/> is the search space the component belongs to, so the mutators of one
/// <see cref="CompositeMutator{TCompositeCandidate, TCompositeSearchSpace}"/> are of components of one search space.
/// </remarks>
#pragma warning disable S2326 // The search space type parameter only ties component mutators to one composite search space.
public interface IComponentMutator<TCompositeCandidate, TCompositeSearchSpace> : IOperator<Mutation, TCompositeCandidate>
    where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
#pragma warning restore S2326
{
    /// <summary>Gets the component this mutator mutates, which compares by value.</summary>
    ICandidateComponent Component { get; }
}

/// <summary>
/// Mutates one component of composite candidates with a mutator of that component and leaves the other components
/// unchanged.
/// </summary>
/// <remarks>
/// The component mutator binds to the
/// <see cref="ComponentProblem{TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace}"/> of the run's problem, so
/// it sees the component's search space, and validation checks it against that search space. Mutate every component
/// with a <see cref="CompositeMutator{TCompositeCandidate, TCompositeSearchSpace}"/> of one component mutator per
/// component, or one component per candidate with <see cref="ChoosePerItem{TOperation, TCandidate}"/> over component
/// mutators.
/// <para>
/// Each executor of this mutator binds <see cref="Mutator"/> to a component problem of its own. To keep an executor across
/// child scopes, such as the turns of a cycle, share this mutator. Sharing <see cref="Mutator"/> alone has no effect there.
/// </para>
/// </remarks>
public sealed record ComponentMutator<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>(
    ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> Component,
    IOperator<Mutation, TComponent> Mutator)
    : Mutator<TCompositeCandidate, TCompositeSearchSpace>, IComponentMutator<TCompositeCandidate, TCompositeSearchSpace>
    where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
    where TComponentSearchSpace : class, ISearchSpace<TComponent>
{
    ICandidateComponent IComponentMutator<TCompositeCandidate, TCompositeSearchSpace>.Component => Component;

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
/// It mutates with the component mutators in turn, each drawing from its own random stream, as a
/// <see cref="PipelineMutator{TCandidate}"/> of them does. Mutate
/// one randomly chosen component per candidate with
/// <see cref="ChoosePerItem.Create{TOperation, TCandidate}(IReadOnlyList{IOperator{TOperation, TCandidate}})"/> over the
/// component mutators instead. Validation checks each component's mutator against the component's search space.
/// </para>
/// <para>
/// Its entries are component mutators. To name, time, count or observe one, wrap the mutator it lifts, as in
/// <c>mutator.Named("swap").On(component)</c>. A substitution that replaces an entry with a wrapper throws.
/// </para>
/// </remarks>
public sealed record CompositeMutator<TCompositeCandidate, TCompositeSearchSpace>(ValueArray<IComponentMutator<TCompositeCandidate, TCompositeSearchSpace>> ComponentMutators)
    : Mutator<TCompositeCandidate, TCompositeSearchSpace>
    where TCompositeSearchSpace : class, ICompositeSearchSpace<TCompositeCandidate>
{
    public static ListParameter<CompositeMutator<TCompositeCandidate, TCompositeSearchSpace>, IComponentMutator<TCompositeCandidate, TCompositeSearchSpace>> ComponentMutatorsParameter { get; } =
        new(nameof(ComponentMutators), static mutator => mutator.ComponentMutators, static (mutator, value) => mutator with { ComponentMutators = value.ToValueArray() });

    public static IReadOnlyList<IParameter> Parameters { get; } = [ComponentMutatorsParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        ComponentExecution.RequireOneOperatorPerComponent<TCompositeCandidate>(context, [.. ComponentMutators.Select(componentMutator => componentMutator.Component)], ComponentMutatorsParameter, "mutator");
    }

    protected override IMutationExecutor<TCompositeCandidate> CreateExecutor<TSearchState>(ResolutionScope<TCompositeCandidate, TCompositeSearchSpace, IProblem<TCompositeCandidate, TCompositeSearchSpace>, TSearchState> scope)
    {
        ImmutableArray<(ICandidateComponent Component, IMutationExecutor<TCompositeCandidate> Mutator)> componentMutators =
            [.. ComponentMutators.Select(componentMutator => (componentMutator.Component, scope.Resolve(componentMutator)))];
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
        params IReadOnlyList<IComponentMutator<TCompositeCandidate, TCompositeSearchSpace>> componentMutators)
        where TCompositeSearchSpace : class, ICompositeSearchSpace<TCompositeCandidate>
    {
        return new(componentMutators.ToValueArray());
    }
}
