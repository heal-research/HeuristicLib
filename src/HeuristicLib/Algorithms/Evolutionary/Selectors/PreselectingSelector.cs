using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Evolutionary;

/// <summary>Selects only among the members that another selector chose first.</summary>
/// <remarks>
/// A <see cref="RandomSelector{TCandidate}"/> among the best half of the population is truncation selection, described by
/// Mühlenbein and Schlierkamp-Voosen (1993).
/// </remarks>
[Configuration("PreselectingSelector")]
public sealed record PreselectingSelector<TCandidate> : Operator<Selection, TCandidate>
{
    public PreselectingSelector(IOperator<Selection, TCandidate> selector, IOperator<Selection, TCandidate> preselector, CountOrFraction poolSize)
    {
        Selector = selector;
        Preselector = preselector;
        PoolSize = poolSize;
    }

    /// <summary>Selects the requested number of members from the pool.</summary>
    public IOperator<Selection, TCandidate> Selector { get; init; }

    /// <summary>Selects the pool from the population.</summary>
    public IOperator<Selection, TCandidate> Preselector { get; init; }

    /// <summary>The size of the pool. A fraction is a share of the population, rounded up. A larger value is capped at the population size.</summary>
    public CountOrFraction PoolSize { get; init; }

    public static Parameter<PreselectingSelector<TCandidate>, IOperator<Selection, TCandidate>> SelectorParameter { get; } =
        new(nameof(Selector), static owner => owner.Selector, static (owner, value) => owner with { Selector = value });

    public static Parameter<PreselectingSelector<TCandidate>, IOperator<Selection, TCandidate>> PreselectorParameter { get; } =
        new(nameof(Preselector), static owner => owner.Preselector, static (owner, value) => owner with { Preselector = value });

    public static Parameter<PreselectingSelector<TCandidate>, CountOrFraction> PoolSizeParameter { get; } =
        new(nameof(PoolSize), static owner => owner.PoolSize, static (owner, value) => owner with { PoolSize = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [SelectorParameter, PreselectorParameter, PoolSizeParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        context.Require(PoolSize.ToCount(referenceCount: 1) > 0, PoolSizeParameter, "must be positive");
    }

    protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope) =>
        new Executor(scope.Resolve(Selector), scope.Resolve(Preselector), PoolSize);

    private sealed class Executor(ISelectionExecutor<TCandidate> selector, ISelectionExecutor<TCandidate> preselector, CountOrFraction poolSize) : SelectionExecutor<TCandidate>
    {
        public override IReadOnlyList<EvaluatedCandidate<TCandidate>> Select(IReadOnlyList<EvaluatedCandidate<TCandidate>> population, int count, IRandomNumberGenerator random)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(count);
            var size = Math.Min(poolSize.ToCount(population.Count), population.Count);
            var pool = preselector.Select(population, size, random.Fork(nameof(Preselector)));
            return selector.Select(pool, count, random.Fork(nameof(Selector)));
        }
    }
}

public static class PreselectingSelector
{
    public static PreselectingSelector<TCandidate> Create<TCandidate>(IOperator<Selection, TCandidate> selector, IOperator<Selection, TCandidate> preselector, CountOrFraction poolSize) =>
        new(selector, preselector, poolSize);
}

public static class PreselectingSelectorExtensions
{
    extension<TCandidate>(IOperator<Selection, TCandidate> selector)
    {
        /// <summary>Selects only among the members that the preselector chooses, a count or a share of the population.</summary>
        public PreselectingSelector<TCandidate> Among(IOperator<Selection, TCandidate> preselector, CountOrFraction poolSize) => new(selector, preselector, poolSize);
    }
}
