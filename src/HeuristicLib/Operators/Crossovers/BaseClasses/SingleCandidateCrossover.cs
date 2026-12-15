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
    /// <summary>The most batch items processed at once: 1 processes them in order, -1 lets the runtime decide, as for <see cref="ParallelOptions.MaxDegreeOfParallelism"/>.</summary>
    public int MaxDegreeOfParallelism { get; init; } = 1;

    public static Parameter<SingleCandidateCrossover<TCandidate, TSearchSpace, TProblem>, int> MaxDegreeOfParallelismParameter { get; } =
        new(nameof(MaxDegreeOfParallelism), static crossover => crossover.MaxDegreeOfParallelism, static (crossover, value) => crossover with { MaxDegreeOfParallelism = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [MaxDegreeOfParallelismParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        context.Require(BatchExecution.IsValidMaxDegreeOfParallelism(MaxDegreeOfParallelism), MaxDegreeOfParallelismParameter, "must be positive or -1");
    }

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
            MaxDegreeOfParallelism,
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
    /// <summary>The most batch items processed at once: 1 processes them in order, -1 lets the runtime decide, as for <see cref="ParallelOptions.MaxDegreeOfParallelism"/>.</summary>
    public int MaxDegreeOfParallelism { get; init; } = 1;

    public static Parameter<SingleCandidateCrossover<TCandidate, TSearchSpace>, int> MaxDegreeOfParallelismParameter { get; } =
        new(nameof(MaxDegreeOfParallelism), static crossover => crossover.MaxDegreeOfParallelism, static (crossover, value) => crossover with { MaxDegreeOfParallelism = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [MaxDegreeOfParallelismParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        context.Require(BatchExecution.IsValidMaxDegreeOfParallelism(MaxDegreeOfParallelism), MaxDegreeOfParallelismParameter, "must be positive or -1");
    }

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
            MaxDegreeOfParallelism,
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
    /// <summary>The most batch items processed at once: 1 processes them in order, -1 lets the runtime decide, as for <see cref="ParallelOptions.MaxDegreeOfParallelism"/>.</summary>
    public int MaxDegreeOfParallelism { get; init; } = 1;

    public static Parameter<SingleCandidateCrossover<TCandidate>, int> MaxDegreeOfParallelismParameter { get; } =
        new(nameof(MaxDegreeOfParallelism), static crossover => crossover.MaxDegreeOfParallelism, static (crossover, value) => crossover with { MaxDegreeOfParallelism = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [MaxDegreeOfParallelismParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        context.Require(BatchExecution.IsValidMaxDegreeOfParallelism(MaxDegreeOfParallelism), MaxDegreeOfParallelismParameter, "must be positive or -1");
    }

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
            MaxDegreeOfParallelism,
            cancellationToken);
    }

    private sealed class Executor(SingleCandidateCrossover<TCandidate> configuration, CancellationToken cancellationToken) : CrossoverExecutor<TCandidate>
    {
        public override IReadOnlyList<TCandidate> Cross(IReadOnlyList<Parents<TCandidate>> parents, IRandomNumberGenerator random) => configuration.Cross(parents, random, cancellationToken);
    }
}
