using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib.Operators;

public abstract record SingleCandidateMutator<TCandidate, TSearchSpace, TProblem>
    : StatelessMutator<TCandidate, TSearchSpace, TProblem>
    where TSearchSpace : class, ISearchSpace<TCandidate>
    where TProblem : class, IProblem<TCandidate, TSearchSpace>
{
    /// <summary>The most batch items processed at once: 1 processes them in order, -1 lets the runtime decide, as for <see cref="ParallelOptions.MaxDegreeOfParallelism"/>.</summary>
    public int MaxDegreeOfParallelism { get; init; } = 1;

    public static Parameter<SingleCandidateMutator<TCandidate, TSearchSpace, TProblem>, int> MaxDegreeOfParallelismParameter { get; } =
        new(nameof(MaxDegreeOfParallelism), static mutator => mutator.MaxDegreeOfParallelism, static (mutator, value) => mutator with { MaxDegreeOfParallelism = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [MaxDegreeOfParallelismParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        context.Require(BatchExecution.IsValidMaxDegreeOfParallelism(MaxDegreeOfParallelism), MaxDegreeOfParallelismParameter, "must be positive or -1");
    }

    public abstract TCandidate MutateCandidate(TCandidate parent, IRandomNumberGenerator random, TSearchSpace searchSpace, TProblem problem);

    public sealed override IReadOnlyList<TCandidate> Mutate(
        IReadOnlyList<TCandidate> parents, IRandomNumberGenerator random, TSearchSpace searchSpace, TProblem problem)
    {
        return MutateAll(parents, random, searchSpace, problem, CancellationToken.None);
    }

    private protected override IMutationExecutor<TCandidate> CreateExecutor(TProblem problem, CancellationToken cancellationToken)
    {
        return new Executor(this, problem, cancellationToken);
    }

    private protected IReadOnlyList<TCandidate> MutateAll(
        IReadOnlyList<TCandidate> parents, IRandomNumberGenerator random, TSearchSpace searchSpace, TProblem problem,
        CancellationToken cancellationToken)
    {
        return BatchExecution.Execute(
            parents,
            (mutator: this, searchSpace, problem),
            static (parent, itemRandom, state) => state.mutator.MutateCandidate(parent, itemRandom, state.searchSpace, state.problem),
            random,
            MaxDegreeOfParallelism,
            cancellationToken);
    }

    private sealed class Executor(SingleCandidateMutator<TCandidate, TSearchSpace, TProblem> configuration, TProblem problem, CancellationToken cancellationToken) : MutationExecutor<TCandidate>
    {
        public override IReadOnlyList<TCandidate> Mutate(IReadOnlyList<TCandidate> parents, IRandomNumberGenerator random)
        {
            return configuration.MutateAll(parents, random, problem.SearchSpace, problem, cancellationToken);
        }
    }
}

public abstract record SingleCandidateMutator<TCandidate, TSearchSpace>
    : StatelessMutator<TCandidate, TSearchSpace>
    where TSearchSpace : class, ISearchSpace<TCandidate>
{
    /// <summary>The most batch items processed at once: 1 processes them in order, -1 lets the runtime decide, as for <see cref="ParallelOptions.MaxDegreeOfParallelism"/>.</summary>
    public int MaxDegreeOfParallelism { get; init; } = 1;

    public static Parameter<SingleCandidateMutator<TCandidate, TSearchSpace>, int> MaxDegreeOfParallelismParameter { get; } =
        new(nameof(MaxDegreeOfParallelism), static mutator => mutator.MaxDegreeOfParallelism, static (mutator, value) => mutator with { MaxDegreeOfParallelism = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [MaxDegreeOfParallelismParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        context.Require(BatchExecution.IsValidMaxDegreeOfParallelism(MaxDegreeOfParallelism), MaxDegreeOfParallelismParameter, "must be positive or -1");
    }

    public abstract TCandidate MutateCandidate(TCandidate parent, IRandomNumberGenerator random, TSearchSpace searchSpace);

    public sealed override IReadOnlyList<TCandidate> Mutate(
        IReadOnlyList<TCandidate> parents, IRandomNumberGenerator random, TSearchSpace searchSpace)
    {
        return MutateAll(parents, random, searchSpace, CancellationToken.None);
    }

    private protected override IMutationExecutor<TCandidate> CreateExecutor(
        IProblem<TCandidate, TSearchSpace> problem, CancellationToken cancellationToken)
    {
        return new Executor(this, problem.SearchSpace, cancellationToken);
    }

    private protected IReadOnlyList<TCandidate> MutateAll(
        IReadOnlyList<TCandidate> parents, IRandomNumberGenerator random, TSearchSpace searchSpace, CancellationToken cancellationToken)
    {
        return BatchExecution.Execute(
            parents,
            (mutator: this, searchSpace),
            static (parent, itemRandom, state) => state.mutator.MutateCandidate(parent, itemRandom, state.searchSpace),
            random,
            MaxDegreeOfParallelism,
            cancellationToken);
    }

    private sealed class Executor(SingleCandidateMutator<TCandidate, TSearchSpace> configuration, TSearchSpace searchSpace, CancellationToken cancellationToken) : MutationExecutor<TCandidate>
    {
        public override IReadOnlyList<TCandidate> Mutate(IReadOnlyList<TCandidate> parents, IRandomNumberGenerator random)
        {
            return configuration.MutateAll(parents, random, searchSpace, cancellationToken);
        }
    }
}

public abstract record SingleCandidateMutator<TCandidate>
    : StatelessMutator<TCandidate>
{
    /// <summary>The most batch items processed at once: 1 processes them in order, -1 lets the runtime decide, as for <see cref="ParallelOptions.MaxDegreeOfParallelism"/>.</summary>
    public int MaxDegreeOfParallelism { get; init; } = 1;

    public static Parameter<SingleCandidateMutator<TCandidate>, int> MaxDegreeOfParallelismParameter { get; } =
        new(nameof(MaxDegreeOfParallelism), static mutator => mutator.MaxDegreeOfParallelism, static (mutator, value) => mutator with { MaxDegreeOfParallelism = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [MaxDegreeOfParallelismParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        context.Require(BatchExecution.IsValidMaxDegreeOfParallelism(MaxDegreeOfParallelism), MaxDegreeOfParallelismParameter, "must be positive or -1");
    }

    public abstract TCandidate MutateCandidate(TCandidate parent, IRandomNumberGenerator random);

    public sealed override IReadOnlyList<TCandidate> Mutate(IReadOnlyList<TCandidate> parents, IRandomNumberGenerator random)
    {
        return MutateAll(parents, random, CancellationToken.None);
    }

    private protected override IMutationExecutor<TCandidate> CreateExecutor(
        IProblem<TCandidate, ISearchSpace<TCandidate>> problem, CancellationToken cancellationToken)
    {
        return new Executor(this, cancellationToken);
    }

    private protected IReadOnlyList<TCandidate> MutateAll(
        IReadOnlyList<TCandidate> parents, IRandomNumberGenerator random, CancellationToken cancellationToken)
    {
        return BatchExecution.Execute(
            parents,
            this,
            static (parent, itemRandom, mutator) => mutator.MutateCandidate(parent, itemRandom),
            random,
            MaxDegreeOfParallelism,
            cancellationToken);
    }

    private sealed class Executor(SingleCandidateMutator<TCandidate> configuration, CancellationToken cancellationToken) : MutationExecutor<TCandidate>
    {
        public override IReadOnlyList<TCandidate> Mutate(IReadOnlyList<TCandidate> parents, IRandomNumberGenerator random)
        {
            return configuration.MutateAll(parents, random, cancellationToken);
        }
    }
}
