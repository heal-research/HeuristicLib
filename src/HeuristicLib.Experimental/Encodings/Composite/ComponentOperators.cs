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
/// it sees the component's search space. Mutate several components with <see cref="PipelineMutator{TCandidate}"/>
/// over component mutators, or one component per candidate with <see cref="ChoosePerItem{TOperation, TCandidate}"/>.
/// </remarks>
public sealed record ComponentMutator<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>(
    ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> Component,
    IOperator<Mutation, TComponent> Mutator)
    : Mutator<TCompositeCandidate, TCompositeSearchSpace>, IOperatorContract<TCompositeCandidate>
    where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
    where TComponentSearchSpace : class, ISearchSpace<TComponent>
{
    public static Parameter<ComponentMutator<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>, IOperator<Mutation, TComponent>> MutatorParameter { get; } =
        new(nameof(Mutator), static mutator => mutator.Mutator, static (mutator, value) => mutator with { Mutator = value })
        {
            ChildExecution = ComponentOperation.ChildExecution<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>
        };

    public static IReadOnlyList<IParameter> Parameters { get; } = [MutatorParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public bool? Ensures(ICandidateInvariant<TCompositeCandidate> invariant) => ComponentOperation.Ensures(Component, Mutator, invariant);

    public ValueArray<ICandidateInvariant<TCompositeCandidate>> Requires => ComponentOperation.Requires(Component, Mutator);

    protected override IMutationExecutor<TCompositeCandidate> CreateExecutor<TSearchState>(ResolutionScope<TCompositeCandidate, TCompositeSearchSpace, IProblem<TCompositeCandidate, TCompositeSearchSpace>, TSearchState> scope)
    {
        var mutator = ComponentOperation.Scope<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace, TSearchState>(scope, Component).Resolve(Mutator);
        return new Executor(Component, mutator);
    }

    private sealed class Executor(ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> component, IMutationExecutor<TComponent> mutator)
        : MutationExecutor<TCompositeCandidate>
    {
        public override IReadOnlyList<TCompositeCandidate> Mutate(IReadOnlyList<TCompositeCandidate> parents, IRandomNumberGenerator random)
        {
            var mutated = mutator.Mutate([.. parents.Select(component.Get)], random);
            return [.. parents.Zip(mutated, component.With)];
        }
    }
}

/// <summary>
/// Crosses one component of composite parents with a crossover of that component and takes every other component
/// from the first parent.
/// </summary>
/// <remarks>Cross several components with <see cref="ComponentwiseCrossover{TCompositeCandidate, TCompositeSearchSpace}"/> over component crossovers.</remarks>
public sealed record ComponentCrossover<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>(
    ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> Component,
    IOperator<Crossover, TComponent> Crossover)
    : Crossover<TCompositeCandidate, TCompositeSearchSpace>, IComponentCrossover<TCompositeCandidate, TCompositeSearchSpace>, IOperatorContract<TCompositeCandidate>
    where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
    where TComponentSearchSpace : class, ISearchSpace<TComponent>
{
    object IComponentCrossover<TCompositeCandidate, TCompositeSearchSpace>.Component => Component;

    public static Parameter<ComponentCrossover<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>, IOperator<Crossover, TComponent>> CrossoverParameter { get; } =
        new(nameof(Crossover), static crossover => crossover.Crossover, static (crossover, value) => crossover with { Crossover = value })
        {
            ChildExecution = ComponentOperation.ChildExecution<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>
        };

    public static IReadOnlyList<IParameter> Parameters { get; } = [CrossoverParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public bool? Ensures(ICandidateInvariant<TCompositeCandidate> invariant) => ComponentOperation.Ensures(Component, Crossover, invariant);

    public ValueArray<ICandidateInvariant<TCompositeCandidate>> Requires => ComponentOperation.Requires(Component, Crossover);

    protected override ICrossoverExecutor<TCompositeCandidate> CreateExecutor<TSearchState>(ResolutionScope<TCompositeCandidate, TCompositeSearchSpace, IProblem<TCompositeCandidate, TCompositeSearchSpace>, TSearchState> scope)
    {
        var crossover = ComponentOperation.Scope<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace, TSearchState>(scope, Component).Resolve(Crossover);
        return new Executor(Component, crossover);
    }

    private sealed class Executor(ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> component, ICrossoverExecutor<TComponent> crossover)
        : CrossoverExecutor<TCompositeCandidate>
    {
        public override IReadOnlyList<TCompositeCandidate> Cross(IReadOnlyList<Parents<TCompositeCandidate>> parents, IRandomNumberGenerator random)
        {
            var crossed = crossover.Cross([.. parents.Select(pair => Parents.From(component.Get(pair.Parent1), component.Get(pair.Parent2)))], random);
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

/// <summary>What every operator on a component shares: its child's execution, binding and invariant contract.</summary>
public static class ComponentOperation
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
    /// Answers for an invariant of the component with the component operator's own answer, and states nothing about
    /// any other invariant.
    /// </summary>
    public static bool? Ensures<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>(ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> component, IOperator componentOperator, ICandidateInvariant<TCompositeCandidate> invariant)
        where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
        where TComponentSearchSpace : class, ISearchSpace<TComponent>
    {
        if (invariant is ComponentInvariant<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> componentInvariant && Equals(componentInvariant.Component, component))
        {
            return (componentOperator as IOperatorContract<TComponent>)?.Ensures(componentInvariant.Invariant);
        }

        return null;
    }

    /// <summary>Throws when two of <paramref name="components"/> are the same component.</summary>
    internal static void ThrowIfAComponentRepeats(IEnumerable<object> components, string operatorRole, string parameterName)
    {
        var repeated = components.GroupBy(component => component).FirstOrDefault(group => group.Count() > 1);
        if (repeated is not null)
        {
            throw new ArgumentException($"The component {repeated.Key} has more than one {operatorRole}.", parameterName);
        }
    }

    /// <summary>States what the component operator requires of its input as requirements on the component.</summary>
    public static ValueArray<ICandidateInvariant<TCompositeCandidate>> Requires<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>(ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> component, IOperator componentOperator)
        where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
        where TComponentSearchSpace : class, ISearchSpace<TComponent>
    {
        var requirements = (componentOperator as IOperatorContract<TComponent>)?.Requires ?? [];
        return requirements
            .Select(requirement => (ICandidateInvariant<TCompositeCandidate>)new ComponentInvariant<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>(component, requirement))
            .ToValueArray();
    }
}
