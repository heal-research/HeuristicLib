using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Crossovers;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Encodings.Composite;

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

/// <summary>
/// Crosses one component of composite parents with a crossover of that component and takes every other component
/// from the first parent.
/// </summary>
/// <remarks>
/// Validation checks the component crossover against the component's search space. Cross every component with a
/// <see cref="CompositeCrossover{TCompositeCandidate, TCompositeSearchSpace}"/> of one component crossover per
/// component.
/// </remarks>
public sealed record ComponentCrossover<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>(
    ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> Component,
    IOperator<Crossover, TComponent> Crossover)
    : Crossover<TCompositeCandidate, TCompositeSearchSpace>, IComponentCrossover<TCompositeCandidate, TCompositeSearchSpace>
    where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
    where TComponentSearchSpace : class, ISearchSpace<TComponent>
{
    ICandidateComponent IComponentCrossover<TCompositeCandidate, TCompositeSearchSpace>.Component => Component;

    public static Parameter<ComponentCrossover<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>, IOperator<Crossover, TComponent>> CrossoverParameter { get; } =
        new(nameof(Crossover), static crossover => crossover.Crossover, static (crossover, value) => crossover with { Crossover = value })
        {
            ChildExecution = ComponentExecution.ChildExecution<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>,
            ChildSearchSpace = static (crossover, searchSpace) => ComponentExecution.ChildSearchSpace(crossover.Component, searchSpace)
        };

    public static IReadOnlyList<IParameter> Parameters { get; } = [CrossoverParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override ICrossoverExecutor<TCompositeCandidate> CreateExecutor<TSearchState>(ResolutionScope<TCompositeCandidate, TCompositeSearchSpace, IProblem<TCompositeCandidate, TCompositeSearchSpace>, TSearchState> scope)
    {
        var crossover = ComponentExecution.Scope<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace, TSearchState>(scope, Component).Resolve(Crossover);
        return new Executor(Component, crossover);
    }

    private sealed class Executor(ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> component, ICrossoverExecutor<TComponent> crossover)
        : CrossoverExecutor<TCompositeCandidate>
    {
        public override IReadOnlyList<TCompositeCandidate> Cross(IReadOnlyList<Parents<TCompositeCandidate>> parents, IRandomNumberGenerator random)
        {
            var crossed = crossover.Cross([.. parents.Select(pair => Parents.From(component.Get(pair.Parent1), component.Get(pair.Parent2)))], random);
            ComponentExecution.ThrowIfCountDiffers(crossed.Count, parents.Count, component, "crossover");
            return [.. parents.Zip(crossed, (pair, child) => component.With(pair.Parent1, child))];
        }
    }
}

/// <summary>Lifts an operator on a component to an operator on the composite candidates containing it.</summary>
public static class ComponentOperatorExtensions
{
    extension<TComponent>(IOperator<Mutation, TComponent> mutator)
    {
        /// <summary>Returns a mutator of composite candidates that mutates <paramref name="component"/> with this mutator.</summary>
        public ComponentMutator<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> On<TCompositeCandidate, TCompositeSearchSpace, TComponentSearchSpace>(ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> component)
            where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
            where TComponentSearchSpace : class, ISearchSpace<TComponent>
        {
            return new(component, mutator);
        }
    }

    extension<TComponent>(IOperator<Crossover, TComponent> crossover)
    {
        /// <summary>Returns a crossover of composite candidates that crosses <paramref name="component"/> with this crossover.</summary>
        public ComponentCrossover<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> On<TCompositeCandidate, TCompositeSearchSpace, TComponentSearchSpace>(ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> component)
            where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
            where TComponentSearchSpace : class, ISearchSpace<TComponent>
        {
            return new(component, crossover);
        }
    }
}

/// <summary>What every operator on a component shares: its child's execution, search space and binding.</summary>
/// <remarks>
/// An operator on a component declares no invariant contract of its own. Validation checks the operator it lifts
/// against the component's search space instead, which is exact for nested and virtual components alike.
/// </remarks>
public static class ComponentExecution
{
    /// <summary>
    /// The execution an operator on the component runs under: the component's search space and component problem, with
    /// the run's search state.
    /// </summary>
    public static ExecutionSignature ChildExecution<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>(ExecutionSignature execution)
        where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
        where TComponentSearchSpace : class, ISearchSpace<TComponent>
    {
        return new(typeof(TComponentSearchSpace), typeof(ComponentProblem<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>), execution.SearchState);
    }

    /// <summary>A scope that binds operators on the component to the component problem of the scope's problem.</summary>
    public static ResolutionScope<TComponent, TComponentSearchSpace, ComponentProblem<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>, TSearchState> Scope<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace, TSearchState>(
        ResolutionScope<TCompositeCandidate, TCompositeSearchSpace, IProblem<TCompositeCandidate, TCompositeSearchSpace>, TSearchState> scope,
        ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> component)
        where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
        where TComponentSearchSpace : class, ISearchSpace<TComponent>
        where TSearchState : class, ISearchState
    {
        return scope.For<TComponent, TComponentSearchSpace, ComponentProblem<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>, TSearchState>(new ComponentProblem<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>(scope.Problem, component));
    }

    /// <summary>
    /// The search space an operator on the component runs over: the component's search space within
    /// <paramref name="searchSpace"/>, or <see langword="null"/> when that is no search space of the composite.
    /// </summary>
    public static TypedSearchSpace? ChildSearchSpace<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>(ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> component, ISearchSpace searchSpace)
        where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
        where TComponentSearchSpace : class, ISearchSpace<TComponent>
    {
        return searchSpace is TCompositeSearchSpace compositeSearchSpace ? TypedSearchSpace.Of(component.SearchSpace(compositeSearchSpace)) : null;
    }

    /// <summary>
    /// Reports <paramref name="parameter"/> unless the operators of a composite operator cover each component of the
    /// search space exactly once and no other component. While the search space is not known, it reports only a component
    /// with several operators.
    /// </summary>
    /// <param name="context">The validation of the composite operator.</param>
    /// <param name="components">The component of each operator of the composite operator.</param>
    /// <param name="parameter">The declared parameter that holds the operators.</param>
    /// <param name="operatorRole">The role of the operators, such as <c>mutator</c>, for the message.</param>
    internal static void RequireOneOperatorPerComponent<TCompositeCandidate>(ValidationContext context, IReadOnlyList<ICandidateComponent> components, IParameter parameter, string operatorRole)
    {
        var repeated = components.GroupBy(component => component).Where(group => group.Count() > 1).Select(group => group.Key).ToList();
        context.Require(repeated.Count == 0, parameter, $"must hold only one {operatorRole} per component, but holds several for {Names(repeated)}");
        if (context.SearchSpace is not ICompositeSearchSpace<TCompositeCandidate> searchSpace)
            return;

        var missing = searchSpace.Components.Except(components).ToList();
        var unknown = components.Except(searchSpace.Components).ToList();
        context.Require(missing.Count == 0, parameter, $"must hold a {operatorRole} for every component of the search space, but holds none for {Names(missing)}");
        context.Require(unknown.Count == 0, parameter, $"must hold a {operatorRole} only for components the search space lists, but holds one for {Names(unknown)}");
    }

    /// <summary>
    /// Throws when the operator of <paramref name="component"/> returned another number of results than it received
    /// inputs, which would otherwise drop or misplace candidates.
    /// </summary>
    internal static void ThrowIfCountDiffers(int resultCount, int inputCount, ICandidateComponent component, string operatorRole)
    {
        if (resultCount != inputCount)
        {
            throw new InvalidOperationException($"The {operatorRole} of the component {component.Name} returned {resultCount} results for {inputCount} candidates.");
        }
    }

    private static string Names(IEnumerable<ICandidateComponent> components)
    {
        return string.Join(", ", components.Select(component => component.Name));
    }
}
