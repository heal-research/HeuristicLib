using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Operators.Mutators;

public abstract record SingleCandidateMutator<TCandidate, TSearchSpace, TProblem>
    : StatelessMutator<TCandidate, TSearchSpace, TProblem>
    where TSearchSpace : class, ISearchSpace<TCandidate>
    where TProblem : class, IProblem<TCandidate, TSearchSpace>
{
    public ExecutionConcurrency Concurrency { get; init; } = ExecutionConcurrency.Sequential();

    public static Parameter<SingleCandidateMutator<TCandidate, TSearchSpace, TProblem>, ExecutionConcurrency> ConcurrencyParameter { get; } =
        new(nameof(Concurrency), static mutator => mutator.Concurrency, static (mutator, value) => mutator with { Concurrency = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [ConcurrencyParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public abstract TCandidate MutateCandidate(TCandidate parent, IRandomNumberGenerator random, TSearchSpace searchSpace, TProblem problem);

    public sealed override IReadOnlyList<TCandidate> Mutate(IReadOnlyList<TCandidate> parents, IRandomNumberGenerator random, TSearchSpace searchSpace, TProblem problem) =>
        Mutate(parents, random, searchSpace, problem, CancellationToken.None);

    private protected sealed override IMutationExecutor<TCandidate> CreateExecutor(TProblem problem, CancellationToken cancellationToken) => new Executor(this, problem, cancellationToken);

    private IReadOnlyList<TCandidate> Mutate(IReadOnlyList<TCandidate> parents, IRandomNumberGenerator random, TSearchSpace searchSpace, TProblem problem, CancellationToken cancellationToken)
    {
        return BatchExecution.Execute(
            parents,
            (mutator: this, searchSpace, problem),
            static (parent, itemRandom, state) => state.mutator.MutateCandidate(parent, itemRandom, state.searchSpace, state.problem),
            random,
            Concurrency,
            cancellationToken);
    }

    private sealed class Executor(SingleCandidateMutator<TCandidate, TSearchSpace, TProblem> configuration, TProblem problem, CancellationToken cancellationToken) : MutationExecutor<TCandidate>
    {
        public override IReadOnlyList<TCandidate> Mutate(IReadOnlyList<TCandidate> parents, IRandomNumberGenerator random) => configuration.Mutate(parents, random, problem.SearchSpace, problem, cancellationToken);
    }
}

public abstract record SingleCandidateMutator<TCandidate, TSearchSpace>
    : StatelessMutator<TCandidate, TSearchSpace>
    where TSearchSpace : class, ISearchSpace<TCandidate>
{
    public ExecutionConcurrency Concurrency { get; init; } = ExecutionConcurrency.Sequential();

    public static Parameter<SingleCandidateMutator<TCandidate, TSearchSpace>, ExecutionConcurrency> ConcurrencyParameter { get; } =
        new(nameof(Concurrency), static mutator => mutator.Concurrency, static (mutator, value) => mutator with { Concurrency = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [ConcurrencyParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public abstract TCandidate MutateCandidate(TCandidate parent, IRandomNumberGenerator random, TSearchSpace searchSpace);

    public sealed override IReadOnlyList<TCandidate> Mutate(IReadOnlyList<TCandidate> parents, IRandomNumberGenerator random, TSearchSpace searchSpace) =>
        Mutate(parents, random, searchSpace, CancellationToken.None);

    private protected sealed override IMutationExecutor<TCandidate> CreateExecutor(TSearchSpace searchSpace, CancellationToken cancellationToken) => new Executor(this, searchSpace, cancellationToken);

    private IReadOnlyList<TCandidate> Mutate(IReadOnlyList<TCandidate> parents, IRandomNumberGenerator random, TSearchSpace searchSpace, CancellationToken cancellationToken)
    {
        return BatchExecution.Execute(
            parents,
            (mutator: this, searchSpace),
            static (parent, itemRandom, state) => state.mutator.MutateCandidate(parent, itemRandom, state.searchSpace),
            random,
            Concurrency,
            cancellationToken);
    }

    private sealed class Executor(SingleCandidateMutator<TCandidate, TSearchSpace> configuration, TSearchSpace searchSpace, CancellationToken cancellationToken) : MutationExecutor<TCandidate>
    {
        public override IReadOnlyList<TCandidate> Mutate(IReadOnlyList<TCandidate> parents, IRandomNumberGenerator random) => configuration.Mutate(parents, random, searchSpace, cancellationToken);
    }
}

public abstract record SingleCandidateMutator<TCandidate>
    : StatelessMutator<TCandidate>
{
    public ExecutionConcurrency Concurrency { get; init; } = ExecutionConcurrency.Sequential();

    public static Parameter<SingleCandidateMutator<TCandidate>, ExecutionConcurrency> ConcurrencyParameter { get; } =
        new(nameof(Concurrency), static mutator => mutator.Concurrency, static (mutator, value) => mutator with { Concurrency = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [ConcurrencyParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public abstract TCandidate MutateCandidate(TCandidate parent, IRandomNumberGenerator random);

    public sealed override IReadOnlyList<TCandidate> Mutate(IReadOnlyList<TCandidate> parents, IRandomNumberGenerator random) =>
        Mutate(parents, random, CancellationToken.None);

    private protected sealed override IMutationExecutor<TCandidate> CreateExecutor(CancellationToken cancellationToken) => new Executor(this, cancellationToken);

    private IReadOnlyList<TCandidate> Mutate(IReadOnlyList<TCandidate> parents, IRandomNumberGenerator random, CancellationToken cancellationToken)
    {
        return BatchExecution.Execute(
            parents,
            this,
            static (parent, itemRandom, mutator) => mutator.MutateCandidate(parent, itemRandom),
            random,
            Concurrency,
            cancellationToken);
    }

    private sealed class Executor(SingleCandidateMutator<TCandidate> configuration, CancellationToken cancellationToken) : MutationExecutor<TCandidate>
    {
        public override IReadOnlyList<TCandidate> Mutate(IReadOnlyList<TCandidate> parents, IRandomNumberGenerator random) => configuration.Mutate(parents, random, cancellationToken);
    }
}
