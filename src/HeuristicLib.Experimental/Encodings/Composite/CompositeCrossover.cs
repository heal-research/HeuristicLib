using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Crossovers;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Encodings.Composite;

/// <summary>A crossover of one component of composite candidates, as a part of a <see cref="CompositeCrossover{TCompositeCandidate, TCompositeSearchSpace}"/>.</summary>
/// <remarks>
/// Create one with <c>crossover.On(component)</c>. It is a crossover of whole candidates that works on
/// <see cref="CrossedComponent"/> only, so it can also be used alone.
/// <para>
/// Derive from it for a crossover that binds to its component in another way. A derived crossover returns one result per
/// input in the same order, computes it from the values of its own component only, and
/// takes every other component from the first parent. It must not read other components, because a composite
/// crossover passes it candidates whose other components may already have changed. One that needs a concrete problem type
/// overrides <see cref="IConfigurationNode.Supports"/> to require it and casts the problem of its scope.
/// </para>
/// </remarks>
public abstract record ComponentCrossover<TCompositeCandidate, TCompositeSearchSpace> : Crossover<TCompositeCandidate, TCompositeSearchSpace>
    where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
{
    /// <summary>Gets the component this crossover works on, which compares by value.</summary>
    public abstract ICandidateComponent CrossedComponent { get; }
}

/// <summary>
/// Crosses one component of composite parents with a crossover of that component and takes every other component
/// from the first parent.
/// </summary>
/// <remarks>
/// Create one with <c>crossover.On(component)</c>. It is a crossover of whole candidates, so use it alone or cross every
/// component with a <see cref="CompositeCrossover{TCompositeCandidate, TCompositeSearchSpace}"/>.
/// <para>
/// <see cref="Crossover"/> binds to the
/// <see cref="ComponentProblem{TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace}"/> of the run's
/// problem, so it sees the component's search space, and validation checks it against that search space.
/// </para>
/// <para>
/// Each executor of this crossover binds <see cref="Crossover"/> to a component problem of its own. To keep an executor
/// across child scopes, such as the turns of a cycle, share this crossover. Sharing <see cref="Crossover"/> alone has no
/// effect there.
/// </para>
/// </remarks>
public sealed record ComponentCrossover<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>(
    ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> Component,
    IOperator<Crossover, TComponent> Crossover)
    : ComponentCrossover<TCompositeCandidate, TCompositeSearchSpace>
    where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
    where TComponentSearchSpace : class, ISearchSpace<TComponent>
{
    public override ICandidateComponent CrossedComponent => Component;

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

/// <summary>Crosses every component of composite parents with the crossover of that component.</summary>
/// <remarks>
/// <para>
/// Each of the search space's <see cref="ICompositeSearchSpace{TCompositeCandidate}.Components"/> needs exactly one
/// crossover, which validation checks. Keep a component of the first parent with
/// <see cref="SelectFirstParentCrossover{TCandidate}"/> on it, and cross one component alone with its component
/// crossover.
/// </para>
/// <para>
/// Each crossover works on its own component of both parents, so their order decides only which random stream each one
/// draws from, forked by its position. This holds when the components are independent, as the properties of a record are.
/// Validation checks each component's crossover against the component's search space.
/// </para>
/// <para>
/// Its entries are component crossovers. To name, time, count or observe one, wrap the crossover it lifts, as in
/// <c>crossover.Named("order").On(component)</c>. A substitution that replaces an entry with a wrapper throws.
/// </para>
/// </remarks>
public sealed record CompositeCrossover<TCompositeCandidate, TCompositeSearchSpace>(ValueArray<ComponentCrossover<TCompositeCandidate, TCompositeSearchSpace>> ComponentCrossovers)
    : Crossover<TCompositeCandidate, TCompositeSearchSpace>
    where TCompositeSearchSpace : class, ICompositeSearchSpace<TCompositeCandidate>
{
    public static ListParameter<CompositeCrossover<TCompositeCandidate, TCompositeSearchSpace>, ComponentCrossover<TCompositeCandidate, TCompositeSearchSpace>> ComponentCrossoversParameter { get; } =
        new(nameof(ComponentCrossovers), static crossover => crossover.ComponentCrossovers, static (crossover, value) => crossover with { ComponentCrossovers = value.ToValueArray() });

    public static IReadOnlyList<IParameter> Parameters { get; } = [ComponentCrossoversParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        ComponentExecution.RequireOneOperatorPerComponent<TCompositeCandidate>(context, [.. ComponentCrossovers.Select(componentCrossover => componentCrossover.CrossedComponent)], ComponentCrossoversParameter, "crossover");
    }

    protected override ICrossoverExecutor<TCompositeCandidate> CreateExecutor<TSearchState>(ResolutionScope<TCompositeCandidate, TCompositeSearchSpace, IProblem<TCompositeCandidate, TCompositeSearchSpace>, TSearchState> scope)
    {
        ImmutableArray<(ICandidateComponent Component, ICrossoverExecutor<TCompositeCandidate> Crossover)> componentCrossovers =
            [.. ComponentCrossovers.Select(componentCrossover => (componentCrossover.CrossedComponent, scope.Resolve(componentCrossover)))];
        return new Executor(componentCrossovers);
    }

    private sealed class Executor(ImmutableArray<(ICandidateComponent Component, ICrossoverExecutor<TCompositeCandidate> Crossover)> componentCrossovers)
        : CrossoverExecutor<TCompositeCandidate>
    {
        public override IReadOnlyList<TCompositeCandidate> Cross(IReadOnlyList<Parents<TCompositeCandidate>> parents, IRandomNumberGenerator random)
        {
            IReadOnlyList<TCompositeCandidate> children = [.. parents.Select(pair => pair.Parent1)];
            foreach (var (component, crossover, index) in componentCrossovers.Select((entry, index) => (entry.Component, entry.Crossover, index)))
            {
                children = crossover.Cross([.. children.Zip(parents, (child, pair) => Parents.From(child, pair.Parent2))], random.Fork(index));
                ComponentExecution.ThrowIfCountDiffers(children.Count, parents.Count, component, "crossover");
            }

            return children;
        }
    }
}

public static class CompositeCrossover
{
    public static CompositeCrossover<TCompositeCandidate, TCompositeSearchSpace> Create<TCompositeCandidate, TCompositeSearchSpace>(
        params IReadOnlyList<ComponentCrossover<TCompositeCandidate, TCompositeSearchSpace>> componentCrossovers)
        where TCompositeSearchSpace : class, ICompositeSearchSpace<TCompositeCandidate>
    {
        return new(componentCrossovers.ToValueArray());
    }
}
