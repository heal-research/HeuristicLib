using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Problems.Dynamic.Operators;

/// <summary>
/// Applies a child mutator with a dynamic rate that temporarily changes after dynamic problem epoch changes.
/// </summary>
public sealed record DynamicRateMutator<TCandidate, TSearchSpace, TProblem>
    : Mutator<TCandidate, TSearchSpace, TProblem>
    where TSearchSpace : class, ISearchSpace<TCandidate>
    where TProblem : DynamicProblem<TProblem, TCandidate, TSearchSpace>
{
    private readonly int responseDuration = 1;

    public DynamicRateMutator(IOperator<Mutation, TCandidate> childMutator)
    {
        ChildMutator = childMutator;
    }

    public IOperator<Mutation, TCandidate> ChildMutator { get; init; }

    /// <summary>
    /// Gets the ordinary mutation rate. The expected value is in <c>[0, 1]</c>.
    /// </summary>
    public double BaseRate { get; init; } = 0.1;

    /// <summary>
    /// Gets the mutation rate used while the dynamic response is active. The expected value is in <c>[0, 1]</c>.
    /// </summary>
    public double ResponseRate { get; init; } = 1.0;

    /// <summary>
    /// Gets the number of mutation calls after an epoch change that use <see cref="ResponseRate"/>.
    /// </summary>
    public int ResponseDuration
    {
        get => responseDuration;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            responseDuration = value;
        }
    }

    public static Parameter<DynamicRateMutator<TCandidate, TSearchSpace, TProblem>, IOperator<Mutation, TCandidate>> ChildMutatorParameter { get; } =
        new(nameof(ChildMutator), static mutator => mutator.ChildMutator, static (mutator, value) => mutator with { ChildMutator = value });
    public static Parameter<DynamicRateMutator<TCandidate, TSearchSpace, TProblem>, double> BaseRateParameter { get; } =
        new(nameof(BaseRate), static mutator => mutator.BaseRate, static (mutator, value) => mutator with { BaseRate = value });
    public static Parameter<DynamicRateMutator<TCandidate, TSearchSpace, TProblem>, double> ResponseRateParameter { get; } =
        new(nameof(ResponseRate), static mutator => mutator.ResponseRate, static (mutator, value) => mutator with { ResponseRate = value });
    public static Parameter<DynamicRateMutator<TCandidate, TSearchSpace, TProblem>, int> ResponseDurationParameter { get; } =
        new(nameof(ResponseDuration), static mutator => mutator.ResponseDuration, static (mutator, value) => mutator with { ResponseDuration = value });
    public static IReadOnlyList<IParameter> Parameters { get; } = [ChildMutatorParameter, BaseRateParameter, ResponseRateParameter, ResponseDurationParameter];
    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override IMutationExecutor<TCandidate> CreateExecutor<TSearchState>(ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope) =>
        new Executor(this, scope.Resolve(ChildMutator), scope.Problem);

    private sealed class Executor(DynamicRateMutator<TCandidate, TSearchSpace, TProblem> configuration,
        IMutationExecutor<TCandidate> childMutator, TProblem problem, int? initialEpoch = null, int initialRemainingCalls = 0)
        : MutationExecutor<TCandidate>, IForkableExecutionNode
    {
        private int? lastObservedEpoch = initialEpoch;
        private int remainingResponseCalls = initialRemainingCalls;

        public override IReadOnlyList<TCandidate> Mutate(IReadOnlyList<TCandidate> parents, IRandomNumberGenerator random)
        {
            var epoch = problem.CurrentEpoch;
            if (lastObservedEpoch is null)
                lastObservedEpoch = epoch;
            else if (epoch != lastObservedEpoch)
            {
                lastObservedEpoch = epoch;
                remainingResponseCalls = configuration.ResponseDuration;
            }
            var rate = remainingResponseCalls > 0 ? configuration.ResponseRate : configuration.BaseRate;
            var router = WeightedRouter.AtRate(childMutator, rate);
            var result = router.Route(parents, random, (selected, batch, batchRandom) =>
                selected is null ? batch : selected.Mutate(batch, batchRandom));
            if (remainingResponseCalls > 0)
                remainingResponseCalls--;
            return result;
        }

        public Func<ResolutionScope, IExecutionNode> Capture()
        {
            var epoch = lastObservedEpoch;
            var remaining = remainingResponseCalls;
            return scope => new Executor(configuration,
                scope.For<TCandidate, TSearchSpace, TProblem>(problem).Resolve(configuration.ChildMutator),
                problem, epoch, remaining);
        }
    }

}

public static class DynamicRateMutatorExtensions
{
    public static DynamicRateMutator<TCandidate, TSearchSpace, TProblem> WithDynamicRate<TCandidate, TSearchSpace, TProblem>(
        this IOperator<Mutation, TCandidate> mutator,
        DynamicProblem<TProblem, TCandidate, TSearchSpace> problem,
        double baseRate,
        double responseRate,
        int responseDuration)
        where TSearchSpace : class, ISearchSpace<TCandidate>
        where TProblem : DynamicProblem<TProblem, TCandidate, TSearchSpace> =>
        new(mutator)
        {
            BaseRate = baseRate,
            ResponseRate = responseRate,
            ResponseDuration = responseDuration
        };
}
