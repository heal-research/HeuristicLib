using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Operators.Crossovers;

public abstract record SingleCandidateCrossover<TCandidate, TSearchSpace, TProblem>
    : StatelessCrossover<TCandidate, TSearchSpace, TProblem>
    where TSearchSpace : class, ISearchSpace<TCandidate>
    where TProblem : class, IProblem<TCandidate, TSearchSpace>
{
    public ExecutionConcurrency Concurrency { get; init; } = ExecutionConcurrency.Sequential();

    public static Parameter<SingleCandidateCrossover<TCandidate, TSearchSpace, TProblem>, ExecutionConcurrency> ConcurrencyParameter { get; } =
        new(nameof(Concurrency), static crossover => crossover.Concurrency, static (crossover, value) => crossover with { Concurrency = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [ConcurrencyParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public abstract TCandidate CrossParents(Parents<TCandidate> parents, IRandomNumberGenerator random, TSearchSpace searchSpace, TProblem problem);

    public sealed override IReadOnlyList<TCandidate> Cross(IReadOnlyList<Parents<TCandidate>> parents, IRandomNumberGenerator random, TSearchSpace searchSpace, TProblem problem) =>
        Cross(parents, random, searchSpace, problem, CancellationToken.None);

    private protected sealed override ICrossoverExecutor<TCandidate> CreateExecutor(TProblem problem, CancellationToken cancellationToken) => new Executor(this, problem, cancellationToken);

    private IReadOnlyList<TCandidate> Cross(IReadOnlyList<Parents<TCandidate>> parents, IRandomNumberGenerator random, TSearchSpace searchSpace, TProblem problem, CancellationToken cancellationToken)
    {
        return BatchExecution.Execute(
            parents,
            (crossover: this, searchSpace, problem),
            static (parentGroup, itemRandom, state) => state.crossover.CrossParents(parentGroup, itemRandom, state.searchSpace, state.problem),
            random,
            Concurrency,
            cancellationToken);
    }

    private sealed class Executor(SingleCandidateCrossover<TCandidate, TSearchSpace, TProblem> configuration, TProblem problem, CancellationToken cancellationToken) : CrossoverExecutor<TCandidate>
    {
        public override IReadOnlyList<TCandidate> Cross(IReadOnlyList<Parents<TCandidate>> parents, IRandomNumberGenerator random) => configuration.Cross(parents, random, problem.SearchSpace, problem, cancellationToken);
    }
}

public abstract record SingleCandidateCrossover<TCandidate, TSearchSpace>
    : StatelessCrossover<TCandidate, TSearchSpace>
    where TSearchSpace : class, ISearchSpace<TCandidate>
{
    public ExecutionConcurrency Concurrency { get; init; } = ExecutionConcurrency.Sequential();

    public static Parameter<SingleCandidateCrossover<TCandidate, TSearchSpace>, ExecutionConcurrency> ConcurrencyParameter { get; } =
        new(nameof(Concurrency), static crossover => crossover.Concurrency, static (crossover, value) => crossover with { Concurrency = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [ConcurrencyParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public abstract TCandidate CrossParents(Parents<TCandidate> parents, IRandomNumberGenerator random, TSearchSpace searchSpace);

    public sealed override IReadOnlyList<TCandidate> Cross(IReadOnlyList<Parents<TCandidate>> parents, IRandomNumberGenerator random, TSearchSpace searchSpace) =>
        Cross(parents, random, searchSpace, CancellationToken.None);

    private protected sealed override ICrossoverExecutor<TCandidate> CreateExecutor(TSearchSpace searchSpace, CancellationToken cancellationToken) => new Executor(this, searchSpace, cancellationToken);

    private IReadOnlyList<TCandidate> Cross(IReadOnlyList<Parents<TCandidate>> parents, IRandomNumberGenerator random, TSearchSpace searchSpace, CancellationToken cancellationToken)
    {
        return BatchExecution.Execute(
            parents,
            (crossover: this, searchSpace),
            static (parentGroup, itemRandom, state) => state.crossover.CrossParents(parentGroup, itemRandom, state.searchSpace),
            random,
            Concurrency,
            cancellationToken);
    }

    private sealed class Executor(SingleCandidateCrossover<TCandidate, TSearchSpace> configuration, TSearchSpace searchSpace, CancellationToken cancellationToken) : CrossoverExecutor<TCandidate>
    {
        public override IReadOnlyList<TCandidate> Cross(IReadOnlyList<Parents<TCandidate>> parents, IRandomNumberGenerator random) => configuration.Cross(parents, random, searchSpace, cancellationToken);
    }
}

public abstract record SingleCandidateCrossover<TCandidate>
    : StatelessCrossover<TCandidate>
{
    public ExecutionConcurrency Concurrency { get; init; } = ExecutionConcurrency.Sequential();

    public static Parameter<SingleCandidateCrossover<TCandidate>, ExecutionConcurrency> ConcurrencyParameter { get; } =
        new(nameof(Concurrency), static crossover => crossover.Concurrency, static (crossover, value) => crossover with { Concurrency = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [ConcurrencyParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public abstract TCandidate CrossParents(Parents<TCandidate> parents, IRandomNumberGenerator random);

    public sealed override IReadOnlyList<TCandidate> Cross(IReadOnlyList<Parents<TCandidate>> parents, IRandomNumberGenerator random) =>
        Cross(parents, random, CancellationToken.None);

    private protected sealed override ICrossoverExecutor<TCandidate> CreateExecutor(CancellationToken cancellationToken) => new Executor(this, cancellationToken);

    private IReadOnlyList<TCandidate> Cross(IReadOnlyList<Parents<TCandidate>> parents, IRandomNumberGenerator random, CancellationToken cancellationToken)
    {
        return BatchExecution.Execute(
            parents,
            this,
            static (parentGroup, itemRandom, crossover) => crossover.CrossParents(parentGroup, itemRandom),
            random,
            Concurrency,
            cancellationToken);
    }

    private sealed class Executor(SingleCandidateCrossover<TCandidate> configuration, CancellationToken cancellationToken) : CrossoverExecutor<TCandidate>
    {
        public override IReadOnlyList<TCandidate> Cross(IReadOnlyList<Parents<TCandidate>> parents, IRandomNumberGenerator random) => configuration.Cross(parents, random, cancellationToken);
    }
}
