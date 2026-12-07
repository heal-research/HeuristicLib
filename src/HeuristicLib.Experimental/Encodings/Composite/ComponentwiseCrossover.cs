using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Crossovers;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Encodings.Composite;

/// <summary>A crossover of one component of composite candidates, as a part of a <see cref="ComponentwiseCrossover{TCompositeCandidate, TCompositeSearchSpace}"/>.</summary>
/// <remarks>
/// Create one with <see cref="ComponentOperatorExtensions"/>: <c>crossover.On(component)</c> returns a
/// <see cref="ComponentCrossover{TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace}"/>.
/// <typeparamref name="TCompositeSearchSpace"/> is the search space the component belongs to, so the crossovers of one
/// <see cref="ComponentwiseCrossover{TCompositeCandidate, TCompositeSearchSpace}"/> are of components of one search space.
/// </remarks>
#pragma warning disable S2326 // The search space type parameter only ties component crossovers to one composite search space.
public interface IComponentCrossover<TCompositeCandidate, TCompositeSearchSpace> : IOperator<Crossover, TCompositeCandidate>
    where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
#pragma warning restore S2326
{
    /// <summary>Gets the component this crossover crosses, which compares by value.</summary>
    object Component { get; }
}

/// <summary>
/// Crosses every component of composite parents with the crossover of that component. A component without a crossover
/// comes from the first parent.
/// </summary>
/// <remarks>
/// Each component crossover takes every other component from its first parent, so crossing with them in turn, each
/// result being the next first parent, crosses every component of the parents. This holds when the components are
/// independent, as the fields of a record are. A component may have one crossover only.
/// </remarks>
public sealed record ComponentwiseCrossover<TCompositeCandidate, TCompositeSearchSpace>
    : Crossover<TCompositeCandidate, TCompositeSearchSpace>, IOperatorContract<TCompositeCandidate>
    where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
{
    /// <exception cref="ArgumentException">Two crossovers cross the same component.</exception>
    public ComponentwiseCrossover(ValueArray<IComponentCrossover<TCompositeCandidate, TCompositeSearchSpace>> componentCrossovers)
    {
        ComponentCrossovers = componentCrossovers;
    }

    /// <summary>Gets the crossover of each component, at most one per component.</summary>
    /// <exception cref="ArgumentException">Two crossovers cross the same component.</exception>
    public ValueArray<IComponentCrossover<TCompositeCandidate, TCompositeSearchSpace>> ComponentCrossovers
    {
        get;
        init
        {
            ComponentOperation.ThrowIfAComponentRepeats(value.Select(componentCrossover => componentCrossover.Component), "crossover", nameof(ComponentCrossovers));
            field = value;
        }
    }

    public static ListParameter<ComponentwiseCrossover<TCompositeCandidate, TCompositeSearchSpace>, IComponentCrossover<TCompositeCandidate, TCompositeSearchSpace>> ComponentCrossoversParameter { get; } =
        new(nameof(ComponentCrossovers), static crossover => crossover.ComponentCrossovers, static (crossover, value) => crossover with { ComponentCrossovers = value.ToValueArray() });

    public static IReadOnlyList<IParameter> Parameters { get; } = [ComponentCrossoversParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    /// <summary>Answers for an invariant of a component with the answer of that component's crossover.</summary>
    public bool? Ensures(ICandidateInvariant<TCompositeCandidate> invariant)
    {
        return ComponentCrossovers
            .Select(componentCrossover => (componentCrossover as IOperatorContract<TCompositeCandidate>)?.Ensures(invariant))
            .FirstOrDefault(answer => answer.HasValue);
    }

    /// <summary>Requires what the crossover of each component requires.</summary>
    public ValueArray<ICandidateInvariant<TCompositeCandidate>> Requires
    {
        get
        {
            return ComponentCrossovers.OfType<IOperatorContract<TCompositeCandidate>>().SelectMany(contract => contract.Requires).ToValueArray();
        }
    }

    protected override ICrossoverExecutor<TCompositeCandidate> CreateExecutor<TSearchState>(ResolutionScope<TCompositeCandidate, TCompositeSearchSpace, IProblem<TCompositeCandidate, TCompositeSearchSpace>, TSearchState> scope)
    {
        ImmutableArray<ICrossoverExecutor<TCompositeCandidate>> componentCrossovers = [.. ComponentCrossovers.Select(componentCrossover => scope.Resolve(componentCrossover))];
        return new Executor(componentCrossovers);
    }

    private sealed class Executor(ImmutableArray<ICrossoverExecutor<TCompositeCandidate>> componentCrossovers)
        : CrossoverExecutor<TCompositeCandidate>
    {
        public override IReadOnlyList<TCompositeCandidate> Cross(IReadOnlyList<Parents<TCompositeCandidate>> parents, IRandomNumberGenerator random)
        {
            IReadOnlyList<TCompositeCandidate> children = [.. parents.Select(pair => pair.Parent1)];
            foreach (var componentCrossover in componentCrossovers)
            {
                children = componentCrossover.Cross([.. children.Zip(parents, (child, pair) => Parents.From(child, pair.Parent2))], random);
            }

            return children;
        }
    }
}

public static class ComponentwiseCrossover
{
    /// <exception cref="ArgumentException">Two crossovers cross the same component.</exception>
    public static ComponentwiseCrossover<TCompositeCandidate, TCompositeSearchSpace> Create<TCompositeCandidate, TCompositeSearchSpace>(
        params IReadOnlyList<IComponentCrossover<TCompositeCandidate, TCompositeSearchSpace>> componentCrossovers)
        where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
    {
        return new(componentCrossovers.ToValueArray());
    }
}
