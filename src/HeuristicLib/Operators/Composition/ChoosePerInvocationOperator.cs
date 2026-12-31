using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Composition;

/// <summary>Chooses one child by weight for each complete call and runs that call on it.</summary>
/// <remarks>
/// Each call samples its child with the call's random number generator and then runs on that child with the same
/// generator. Per-item routing, which splits one call's items among children, is a different composition.
/// </remarks>
[Configuration("ChoosePerInvocationOperator")]
public sealed record ChoosePerInvocationOperator<TOperation, TCandidate> : MultiOperator<TOperation, TCandidate>
    where TOperation : IOperation<TOperation>
{
    public ChoosePerInvocationOperator(IReadOnlyList<IOperator<TOperation, TCandidate>> childOperators)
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

    public static Parameter<ChoosePerInvocationOperator<TOperation, TCandidate>, ValueArray<double>> WeightsParameter { get; } =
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
        var children = WeightedChoice.ResolveChildren(ChildOperators, scope);
        return TOperation.Wrap<TCandidate, TSearchState, ChoiceWrapper>(children[0], new ChoiceWrapper(new WeightedItemSampler<IExecutor>(children, Weights)));
    }
}

/// <summary>Runs each call on a child sampled with the call's random number generator.</summary>
file readonly struct ChoiceWrapper(WeightedItemSampler<IExecutor> sampler) : IInvocationWrapper
{
    public TResult Invoke<TInvocation, TResult>(TInvocation invocation) where TInvocation : struct, IInvocation<TResult>
    {
        return invocation.Proceed(sampler.Sample(invocation.Random));
    }
}

/// <summary>What <see cref="ChoosePerInvocationOperator{TOperation, TCandidate}"/> and <see cref="ChoosePerItemOperator{TOperation, TCandidate}"/> share.</summary>
internal static class WeightedChoice
{
    /// <summary>Resolves every child in child order.</summary>
    internal static IExecutor[] ResolveChildren<TOperation, TCandidate, TSearchSpace, TProblem, TSearchState>(
        ValueArray<IOperator<TOperation, TCandidate>> childOperators,
        ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope)
        where TOperation : IOperation<TOperation>
        where TSearchSpace : class, ISearchSpace<TCandidate>
        where TProblem : class, IProblem<TCandidate, TSearchSpace>
        where TSearchState : class, ISearchState
    {
        var children = new IExecutor[childOperators.Count];
        for (var i = 0; i < children.Length; i++)
            children[i] = scope.ResolveOperator(childOperators[i]);
        return children;
    }
}

public static class ChoosePerInvocationOperator
{
    public static ChoosePerInvocationOperator<TOperation, TCandidate> Create<TOperation, TCandidate>(params IReadOnlyList<IOperator<TOperation, TCandidate>> childOperators)
        where TOperation : IOperation<TOperation> => new(childOperators);

    public static ChoosePerInvocationOperator<TOperation, TCandidate> Create<TOperation, TCandidate>(IReadOnlyList<IOperator<TOperation, TCandidate>> childOperators, IReadOnlyList<double> weights)
        where TOperation : IOperation<TOperation> => new(childOperators) { Weights = weights.ToValueArray() };
}

public static class ChoosePerInvocationOperatorExtensions
{
    extension<TCandidate, TSearchState>(IOperator<Interception<TSearchState>, TCandidate> interceptor)
        where TSearchState : class, ISearchState
    {
        /// <summary>Transforms the state with the given probability and otherwise keeps it.</summary>
        public ChoosePerInvocationOperator<Interception<TSearchState>, TCandidate> AppliedAtRate(double interceptionRate) =>
            ChoosePerInvocationOperator.Create([interceptor, new NoChangeOperator<Interception<TSearchState>, TCandidate>()], WeightedRouter.RateWeights(interceptionRate));
    }
}
