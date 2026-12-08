using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Crossovers;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Encodings.Composite;

/// <summary>A crossover of one component of composite candidates, as a part of a <see cref="CompositeCrossover{TCompositeCandidate, TCompositeSearchSpace}"/>.</summary>
/// <remarks>
/// Create one with <see cref="ComponentOperatorExtensions"/>: <c>crossover.On(component)</c> returns a
/// <see cref="ComponentCrossover{TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace}"/>.
/// <typeparamref name="TCompositeSearchSpace"/> is the search space the component belongs to, so the crossovers of one
/// <see cref="CompositeCrossover{TCompositeCandidate, TCompositeSearchSpace}"/> are of components of one search space.
/// </remarks>
#pragma warning disable S2326 // The search space type parameter only ties component crossovers to one composite search space.
public interface IComponentCrossover<TCompositeCandidate, TCompositeSearchSpace> : IOperator<Crossover, TCompositeCandidate>
    where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
#pragma warning restore S2326
{
    /// <summary>Gets the component this crossover crosses, which compares by value.</summary>
    ICandidateComponent Component { get; }
}

/// <summary>
/// Crosses one component of composite parents with a crossover of that component and takes every other component
/// from the first parent.
/// </summary>
/// <remarks>
/// Validation checks the component crossover against the component's search space. Cross every component with a
/// <see cref="CompositeCrossover{TCompositeCandidate, TCompositeSearchSpace}"/> of one component crossover per
/// component.
/// <para>
/// Each executor of this crossover binds <see cref="Crossover"/> to a component problem of its own. To keep an executor
/// across child scopes, such as the turns of a cycle, share this crossover. Sharing <see cref="Crossover"/> alone has no
/// effect there.
/// </para>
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

/// <summary>Crosses every component of composite parents with the crossover of that component.</summary>
/// <remarks>
/// <para>
/// Each of the search space's <see cref="ICompositeSearchSpace{TCompositeCandidate}.Components"/> needs exactly one
/// crossover, which validation checks. Keep a component of the first parent with
/// <see cref="SelectFirstParentCrossover{TCandidate}"/> on it, and cross one component alone with its component
/// crossover.
/// </para>
/// <para>
/// Each component crossover takes every other component from its first parent, so crossing with them in turn, each
/// result being the next first parent, crosses every component of the parents. This holds when the components are
/// independent, as the fields of a record are. Each component crossover draws from its own random stream, forked by its
/// position. Validation checks each component's crossover against the component's search space.
/// </para>
/// <para>
/// Its entries are component crossovers. To name, time, count or observe one, wrap the crossover it lifts, as in
/// <c>crossover.Named("order").On(component)</c>. A substitution that replaces an entry with a wrapper throws.
/// </para>
/// </remarks>
public sealed record CompositeCrossover<TCompositeCandidate, TCompositeSearchSpace>(ValueArray<IComponentCrossover<TCompositeCandidate, TCompositeSearchSpace>> ComponentCrossovers)
    : Crossover<TCompositeCandidate, TCompositeSearchSpace>
    where TCompositeSearchSpace : class, ICompositeSearchSpace<TCompositeCandidate>
{
    public static ListParameter<CompositeCrossover<TCompositeCandidate, TCompositeSearchSpace>, IComponentCrossover<TCompositeCandidate, TCompositeSearchSpace>> ComponentCrossoversParameter { get; } =
        new(nameof(ComponentCrossovers), static crossover => crossover.ComponentCrossovers, static (crossover, value) => crossover with { ComponentCrossovers = value.ToValueArray() });

    public static IReadOnlyList<IParameter> Parameters { get; } = [ComponentCrossoversParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        ComponentExecution.RequireOneOperatorPerComponent<TCompositeCandidate>(context, [.. ComponentCrossovers.Select(componentCrossover => componentCrossover.Component)], ComponentCrossoversParameter, "crossover");
    }

    protected override ICrossoverExecutor<TCompositeCandidate> CreateExecutor<TSearchState>(ResolutionScope<TCompositeCandidate, TCompositeSearchSpace, IProblem<TCompositeCandidate, TCompositeSearchSpace>, TSearchState> scope)
    {
        ImmutableArray<(ICandidateComponent Component, ICrossoverExecutor<TCompositeCandidate> Crossover)> componentCrossovers =
            [.. ComponentCrossovers.Select(componentCrossover => (componentCrossover.Component, scope.Resolve(componentCrossover)))];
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
        params IReadOnlyList<IComponentCrossover<TCompositeCandidate, TCompositeSearchSpace>> componentCrossovers)
        where TCompositeSearchSpace : class, ICompositeSearchSpace<TCompositeCandidate>
    {
        return new(componentCrossovers.ToValueArray());
    }
}
