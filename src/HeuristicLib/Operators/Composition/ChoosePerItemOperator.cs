using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Composition;

/// <summary>
/// Chooses one child by weight for each item of a call, such as each mutated parent, crossed parent group, evaluated
/// candidate or requested candidate, and returns the item results in order.
/// </summary>
/// <remarks>
/// Each call assigns all its items with the call's random number generator before any child runs. The items assigned to
/// one child run as one call on it, in item order and with that child's own fork of the generator; a child assigned every
/// item receives the original call. Each child must return one result per item it receives. Only operations marked with
/// <see cref="IItemOperation{TSelf}"/> support this.
/// Per-invocation choice is <see cref="ChoosePerInvocationOperator{TOperation, TCandidate}"/>. The choice exposes no
/// controls of its children.
/// </remarks>
[Configuration("ChoosePerItemOperator")]
public sealed record ChoosePerItemOperator<TOperation, TCandidate> : MultiOperator<TOperation, TCandidate>
    where TOperation : IItemOperation<TOperation>
{
    public ChoosePerItemOperator(IReadOnlyList<IOperator<TOperation, TCandidate>> childOperators)
        : base(childOperators)
    {
    }

    /// <summary>
    /// Relative weight of each child, in child order, expected to be finite and nonnegative. An empty collection
    /// chooses every child uniformly.
    /// </summary>
    /// <remarks>
    /// Weights are retained exactly as configured and follow <see cref="WeightedIndexSampler"/> semantics for zero,
    /// negative, infinite and NaN values.
    /// </remarks>
    public ValueArray<double> Weights { get; init; }

    public static Parameter<ChoosePerItemOperator<TOperation, TCandidate>, ValueArray<double>> WeightsParameter { get; } =
        new(nameof(Weights), static choice => choice.Weights, static (choice, value) => choice with { Weights = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [WeightsParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        context.RequireWeightedChoice(ChildOperators, ChildOperatorsParameter, Weights, WeightsParameter);
    }

    protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope)
    {
        return TOperation.Route<TCandidate, TSearchState>(
            new WeightedRouter<IExecutor>(WeightedChoice.ResolveChildren(ChildOperators, scope), Weights));
    }
}

public static class ChoosePerItemOperator
{
    public static ChoosePerItemOperator<TOperation, TCandidate> Create<TOperation, TCandidate>(params IReadOnlyList<IOperator<TOperation, TCandidate>> childOperators)
        where TOperation : IItemOperation<TOperation> => new(childOperators);

    public static ChoosePerItemOperator<TOperation, TCandidate> Create<TOperation, TCandidate>(IReadOnlyList<IOperator<TOperation, TCandidate>> childOperators, IReadOnlyList<double> weights)
        where TOperation : IItemOperation<TOperation> => new(childOperators) { Weights = weights.ToValueArray() };
}

public static class ChoosePerItemOperatorExtensions
{
    extension<TCandidate>(IOperator<Crossover, TCandidate> crossover)
    {
        /// <summary>Crosses each parent group with the given probability and otherwise keeps its first parent.</summary>
        public ChoosePerItemOperator<Crossover, TCandidate> AppliedAtRate(double crossoverRate)
        {
            return ChoosePerItemOperator.Create([crossover, SelectFirstParentCrossover<TCandidate>.Instance], WeightedRouter.RateWeights(crossoverRate));
        }
    }

    extension<TCandidate>(IOperator<Mutation, TCandidate> mutator)
    {
        /// <summary>Mutates each parent with the given probability and otherwise keeps it unchanged.</summary>
        public ChoosePerItemOperator<Mutation, TCandidate> AppliedAtRate(double mutationRate)
        {
            return ChoosePerItemOperator.Create([mutator, new NoChangeMutator<TCandidate>()], WeightedRouter.RateWeights(mutationRate));
        }
    }

    extension<TCandidate>(IOperator<Refinement, TCandidate> refiner)
    {
        /// <summary>Refines each candidate with the given probability and otherwise keeps it unchanged.</summary>
        public ChoosePerItemOperator<Refinement, TCandidate> AppliedAtRate(double refinementRate)
        {
            return ChoosePerItemOperator.Create([refiner, NoChangeRefiner<TCandidate>.Instance], WeightedRouter.RateWeights(refinementRate));
        }
    }
}
