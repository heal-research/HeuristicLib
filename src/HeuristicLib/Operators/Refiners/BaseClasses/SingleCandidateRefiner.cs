using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Operators.Refiners;

public abstract record SingleCandidateRefiner<TCandidate, TSearchSpace, TProblem>
    : StatelessRefiner<TCandidate, TSearchSpace, TProblem>
    where TSearchSpace : class, ISearchSpace<TCandidate>
    where TProblem : class, IProblem<TCandidate, TSearchSpace>
{
    public ExecutionConcurrency Concurrency { get; init; } = ExecutionConcurrency.Sequential();

    public static Parameter<SingleCandidateRefiner<TCandidate, TSearchSpace, TProblem>, ExecutionConcurrency> ConcurrencyParameter { get; } =
        new(nameof(Concurrency), static refiner => refiner.Concurrency, static (refiner, value) => refiner with { Concurrency = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [ConcurrencyParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public abstract TCandidate RefineCandidate(TCandidate candidate, IRandomNumberGenerator random, TSearchSpace searchSpace, TProblem problem);

    public sealed override IReadOnlyList<TCandidate> Refine(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random, TSearchSpace searchSpace, TProblem problem) =>
        Refine(candidates, random, searchSpace, problem, CancellationToken.None);

    private protected sealed override IRefinementExecutor<TCandidate> CreateExecutor(TProblem problem, CancellationToken cancellationToken) => new Executor(this, problem, cancellationToken);

    private IReadOnlyList<TCandidate> Refine(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random, TSearchSpace searchSpace, TProblem problem, CancellationToken cancellationToken)
    {
        return BatchExecution.Execute(
            candidates,
            (refiner: this, searchSpace, problem),
            static (candidate, itemRandom, state) => state.refiner.RefineCandidate(candidate, itemRandom, state.searchSpace, state.problem),
            random,
            Concurrency,
            cancellationToken);
    }

    private sealed class Executor(SingleCandidateRefiner<TCandidate, TSearchSpace, TProblem> configuration, TProblem problem, CancellationToken cancellationToken) : RefinementExecutor<TCandidate>
    {
        public override IReadOnlyList<TCandidate> Refine(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random) => configuration.Refine(candidates, random, problem.SearchSpace, problem, cancellationToken);
    }
}

public abstract record SingleCandidateRefiner<TCandidate, TSearchSpace>
    : StatelessRefiner<TCandidate, TSearchSpace>
    where TSearchSpace : class, ISearchSpace<TCandidate>
{
    public ExecutionConcurrency Concurrency { get; init; } = ExecutionConcurrency.Sequential();

    public static Parameter<SingleCandidateRefiner<TCandidate, TSearchSpace>, ExecutionConcurrency> ConcurrencyParameter { get; } =
        new(nameof(Concurrency), static refiner => refiner.Concurrency, static (refiner, value) => refiner with { Concurrency = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [ConcurrencyParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public abstract TCandidate RefineCandidate(TCandidate candidate, IRandomNumberGenerator random, TSearchSpace searchSpace);

    public sealed override IReadOnlyList<TCandidate> Refine(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random, TSearchSpace searchSpace) =>
        Refine(candidates, random, searchSpace, CancellationToken.None);

    private protected sealed override IRefinementExecutor<TCandidate> CreateExecutor(TSearchSpace searchSpace, CancellationToken cancellationToken) => new Executor(this, searchSpace, cancellationToken);

    private IReadOnlyList<TCandidate> Refine(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random, TSearchSpace searchSpace, CancellationToken cancellationToken)
    {
        return BatchExecution.Execute(
            candidates,
            (refiner: this, searchSpace),
            static (candidate, itemRandom, state) => state.refiner.RefineCandidate(candidate, itemRandom, state.searchSpace),
            random,
            Concurrency,
            cancellationToken);
    }

    private sealed class Executor(SingleCandidateRefiner<TCandidate, TSearchSpace> configuration, TSearchSpace searchSpace, CancellationToken cancellationToken) : RefinementExecutor<TCandidate>
    {
        public override IReadOnlyList<TCandidate> Refine(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random) => configuration.Refine(candidates, random, searchSpace, cancellationToken);
    }
}

public abstract record SingleCandidateRefiner<TCandidate>
    : StatelessRefiner<TCandidate>
{
    public ExecutionConcurrency Concurrency { get; init; } = ExecutionConcurrency.Sequential();

    public static Parameter<SingleCandidateRefiner<TCandidate>, ExecutionConcurrency> ConcurrencyParameter { get; } =
        new(nameof(Concurrency), static refiner => refiner.Concurrency, static (refiner, value) => refiner with { Concurrency = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [ConcurrencyParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public abstract TCandidate RefineCandidate(TCandidate candidate, IRandomNumberGenerator random);

    public sealed override IReadOnlyList<TCandidate> Refine(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random) =>
        Refine(candidates, random, CancellationToken.None);

    private protected sealed override IRefinementExecutor<TCandidate> CreateExecutor(CancellationToken cancellationToken) => new Executor(this, cancellationToken);

    private IReadOnlyList<TCandidate> Refine(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random, CancellationToken cancellationToken)
    {
        return BatchExecution.Execute(
            candidates,
            this,
            static (candidate, itemRandom, refiner) => refiner.RefineCandidate(candidate, itemRandom),
            random,
            Concurrency,
            cancellationToken);
    }

    private sealed class Executor(SingleCandidateRefiner<TCandidate> configuration, CancellationToken cancellationToken) : RefinementExecutor<TCandidate>
    {
        public override IReadOnlyList<TCandidate> Refine(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random) => configuration.Refine(candidates, random, cancellationToken);
    }
}
