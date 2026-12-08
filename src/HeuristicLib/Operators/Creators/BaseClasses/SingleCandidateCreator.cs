using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Operators.Creators;

public abstract record SingleCandidateCreator<TCandidate, TSearchSpace, TProblem>
    : StatelessCreator<TCandidate, TSearchSpace, TProblem>
    where TSearchSpace : class, ISearchSpace<TCandidate>
    where TProblem : class, IProblem<TCandidate, TSearchSpace>
{
    public ExecutionConcurrency Concurrency { get; init; } = ExecutionConcurrency.Sequential();

    public static Parameter<SingleCandidateCreator<TCandidate, TSearchSpace, TProblem>, ExecutionConcurrency> ConcurrencyParameter { get; } =
        new(nameof(Concurrency), static creator => creator.Concurrency, static (creator, value) => creator with { Concurrency = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [ConcurrencyParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public abstract TCandidate CreateCandidate(IRandomNumberGenerator random, TSearchSpace searchSpace, TProblem problem);

    public sealed override IReadOnlyList<TCandidate> Create(int count, IRandomNumberGenerator random, TSearchSpace searchSpace, TProblem problem) =>
        Create(count, random, searchSpace, problem, CancellationToken.None);

    private protected sealed override ICreationExecutor<TCandidate> CreateExecutor(TProblem problem, CancellationToken cancellationToken) => new Executor(this, problem, cancellationToken);

    private IReadOnlyList<TCandidate> Create(int count, IRandomNumberGenerator random, TSearchSpace searchSpace, TProblem problem, CancellationToken cancellationToken)
    {
        return BatchExecution.Execute(
            count,
            (creator: this, searchSpace, problem),
            static (itemRandom, state) => state.creator.CreateCandidate(itemRandom, state.searchSpace, state.problem),
            random,
            Concurrency,
            cancellationToken);
    }

    private sealed class Executor(SingleCandidateCreator<TCandidate, TSearchSpace, TProblem> configuration, TProblem problem, CancellationToken cancellationToken) : CreationExecutor<TCandidate>
    {
        public override IReadOnlyList<TCandidate> Create(int count, IRandomNumberGenerator random) => configuration.Create(count, random, problem.SearchSpace, problem, cancellationToken);
    }
}

public abstract record SingleCandidateCreator<TCandidate, TSearchSpace>
    : StatelessCreator<TCandidate, TSearchSpace>
    where TSearchSpace : class, ISearchSpace<TCandidate>
{
    public ExecutionConcurrency Concurrency { get; init; } = ExecutionConcurrency.Sequential();

    public static Parameter<SingleCandidateCreator<TCandidate, TSearchSpace>, ExecutionConcurrency> ConcurrencyParameter { get; } =
        new(nameof(Concurrency), static creator => creator.Concurrency, static (creator, value) => creator with { Concurrency = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [ConcurrencyParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public abstract TCandidate CreateCandidate(IRandomNumberGenerator random, TSearchSpace searchSpace);

    public sealed override IReadOnlyList<TCandidate> Create(int count, IRandomNumberGenerator random, TSearchSpace searchSpace) =>
        Create(count, random, searchSpace, CancellationToken.None);

    private protected sealed override ICreationExecutor<TCandidate> CreateExecutor(TSearchSpace searchSpace, CancellationToken cancellationToken) => new Executor(this, searchSpace, cancellationToken);

    private IReadOnlyList<TCandidate> Create(int count, IRandomNumberGenerator random, TSearchSpace searchSpace, CancellationToken cancellationToken)
    {
        return BatchExecution.Execute(
            count,
            (creator: this, searchSpace),
            static (itemRandom, state) => state.creator.CreateCandidate(itemRandom, state.searchSpace),
            random,
            Concurrency,
            cancellationToken);
    }

    private sealed class Executor(SingleCandidateCreator<TCandidate, TSearchSpace> configuration, TSearchSpace searchSpace, CancellationToken cancellationToken) : CreationExecutor<TCandidate>
    {
        public override IReadOnlyList<TCandidate> Create(int count, IRandomNumberGenerator random) => configuration.Create(count, random, searchSpace, cancellationToken);
    }
}

public abstract record SingleCandidateCreator<TCandidate>
    : StatelessCreator<TCandidate>
{
    public ExecutionConcurrency Concurrency { get; init; } = ExecutionConcurrency.Sequential();

    public static Parameter<SingleCandidateCreator<TCandidate>, ExecutionConcurrency> ConcurrencyParameter { get; } =
        new(nameof(Concurrency), static creator => creator.Concurrency, static (creator, value) => creator with { Concurrency = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [ConcurrencyParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public abstract TCandidate CreateCandidate(IRandomNumberGenerator random);

    public sealed override IReadOnlyList<TCandidate> Create(int count, IRandomNumberGenerator random) =>
        Create(count, random, CancellationToken.None);

    private protected sealed override ICreationExecutor<TCandidate> CreateExecutor(CancellationToken cancellationToken) => new Executor(this, cancellationToken);

    private IReadOnlyList<TCandidate> Create(int count, IRandomNumberGenerator random, CancellationToken cancellationToken)
    {
        return BatchExecution.Execute(
            count,
            this,
            static (itemRandom, creator) => creator.CreateCandidate(itemRandom),
            random,
            Concurrency,
            cancellationToken);
    }

    private sealed class Executor(SingleCandidateCreator<TCandidate> configuration, CancellationToken cancellationToken) : CreationExecutor<TCandidate>
    {
        public override IReadOnlyList<TCandidate> Create(int count, IRandomNumberGenerator random) => configuration.Create(count, random, cancellationToken);
    }
}
