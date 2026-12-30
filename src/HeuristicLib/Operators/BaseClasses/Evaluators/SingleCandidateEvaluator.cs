using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib.Operators;

public abstract record SingleCandidateEvaluator<TCandidate, TSearchSpace, TProblem>
    : StatelessEvaluator<TCandidate, TSearchSpace, TProblem>
    where TSearchSpace : class, ISearchSpace<TCandidate>
    where TProblem : class, IProblem<TCandidate, TSearchSpace>
{
    /// <summary>The most batch items processed at once: 1 processes them in order, -1 lets the runtime decide, as for <see cref="ParallelOptions.MaxDegreeOfParallelism"/>.</summary>
    public int MaxDegreeOfParallelism { get; init; } = 1;

    public static Parameter<SingleCandidateEvaluator<TCandidate, TSearchSpace, TProblem>, int> MaxDegreeOfParallelismParameter { get; } =
        new(nameof(MaxDegreeOfParallelism), static evaluator => evaluator.MaxDegreeOfParallelism, static (evaluator, value) => evaluator with { MaxDegreeOfParallelism = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [MaxDegreeOfParallelismParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        context.Require(BatchExecution.IsValidMaxDegreeOfParallelism(MaxDegreeOfParallelism), MaxDegreeOfParallelismParameter, "must be positive or -1");
    }

    public abstract ObjectiveVector EvaluateCandidate(TCandidate candidate, IRandomNumberGenerator random, TSearchSpace searchSpace, TProblem problem);

    public sealed override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random, TSearchSpace searchSpace, TProblem problem) =>
        Evaluate(candidates, random, searchSpace, problem, CancellationToken.None);

    private protected sealed override IEvaluationExecutor<TCandidate> CreateExecutor(TProblem problem, CancellationToken cancellationToken) => new Executor(this, problem, cancellationToken);

    private IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random, TSearchSpace searchSpace, TProblem problem, CancellationToken cancellationToken)
    {
        return BatchExecution.Execute(
            candidates,
            (evaluator: this, searchSpace, problem),
            static (candidate, itemRandom, state) => state.evaluator.EvaluateCandidate(candidate, itemRandom, state.searchSpace, state.problem),
            random,
            MaxDegreeOfParallelism,
            cancellationToken);
    }

    private sealed class Executor(SingleCandidateEvaluator<TCandidate, TSearchSpace, TProblem> configuration, TProblem problem, CancellationToken cancellationToken) : EvaluationExecutor<TCandidate>
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random) => configuration.Evaluate(candidates, random, problem.SearchSpace, problem, cancellationToken);
        public override IReadOnlyList<ObjectiveVector>? TryScore(
            Neighbors<TCandidate> neighbors, ObjectiveVector quality, IRandomNumberGenerator random)
        {
            return null;
        }
        public override IReadOnlyList<ObjectiveVector> EvaluateWithinLimit(
            IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random)
        {
            return Evaluate(candidates, random);
        }
    }
}

public abstract record SingleCandidateEvaluator<TCandidate, TSearchSpace>
    : StatelessEvaluator<TCandidate, TSearchSpace>
    where TSearchSpace : class, ISearchSpace<TCandidate>
{
    /// <summary>The most batch items processed at once: 1 processes them in order, -1 lets the runtime decide, as for <see cref="ParallelOptions.MaxDegreeOfParallelism"/>.</summary>
    public int MaxDegreeOfParallelism { get; init; } = 1;

    public static Parameter<SingleCandidateEvaluator<TCandidate, TSearchSpace>, int> MaxDegreeOfParallelismParameter { get; } =
        new(nameof(MaxDegreeOfParallelism), static evaluator => evaluator.MaxDegreeOfParallelism, static (evaluator, value) => evaluator with { MaxDegreeOfParallelism = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [MaxDegreeOfParallelismParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        context.Require(BatchExecution.IsValidMaxDegreeOfParallelism(MaxDegreeOfParallelism), MaxDegreeOfParallelismParameter, "must be positive or -1");
    }

    public abstract ObjectiveVector EvaluateCandidate(TCandidate candidate, IRandomNumberGenerator random, TSearchSpace searchSpace);

    public sealed override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random, TSearchSpace searchSpace) =>
        Evaluate(candidates, random, searchSpace, CancellationToken.None);

    private protected sealed override IEvaluationExecutor<TCandidate> CreateExecutor(TSearchSpace searchSpace, CancellationToken cancellationToken) => new Executor(this, searchSpace, cancellationToken);

    private IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random, TSearchSpace searchSpace, CancellationToken cancellationToken)
    {
        return BatchExecution.Execute(
            candidates,
            (evaluator: this, searchSpace),
            static (candidate, itemRandom, state) => state.evaluator.EvaluateCandidate(candidate, itemRandom, state.searchSpace),
            random,
            MaxDegreeOfParallelism,
            cancellationToken);
    }

    private sealed class Executor(SingleCandidateEvaluator<TCandidate, TSearchSpace> configuration, TSearchSpace searchSpace, CancellationToken cancellationToken) : EvaluationExecutor<TCandidate>
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random) => configuration.Evaluate(candidates, random, searchSpace, cancellationToken);
        public override IReadOnlyList<ObjectiveVector>? TryScore(
            Neighbors<TCandidate> neighbors, ObjectiveVector quality, IRandomNumberGenerator random)
        {
            return null;
        }
        public override IReadOnlyList<ObjectiveVector> EvaluateWithinLimit(
            IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random)
        {
            return Evaluate(candidates, random);
        }
    }
}

public abstract record SingleCandidateEvaluator<TCandidate>
    : StatelessEvaluator<TCandidate>
{
    /// <summary>The most batch items processed at once: 1 processes them in order, -1 lets the runtime decide, as for <see cref="ParallelOptions.MaxDegreeOfParallelism"/>.</summary>
    public int MaxDegreeOfParallelism { get; init; } = 1;

    public static Parameter<SingleCandidateEvaluator<TCandidate>, int> MaxDegreeOfParallelismParameter { get; } =
        new(nameof(MaxDegreeOfParallelism), static evaluator => evaluator.MaxDegreeOfParallelism, static (evaluator, value) => evaluator with { MaxDegreeOfParallelism = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [MaxDegreeOfParallelismParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        context.Require(BatchExecution.IsValidMaxDegreeOfParallelism(MaxDegreeOfParallelism), MaxDegreeOfParallelismParameter, "must be positive or -1");
    }

    public abstract ObjectiveVector EvaluateCandidate(TCandidate candidate, IRandomNumberGenerator random);

    public sealed override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random) =>
        Evaluate(candidates, random, CancellationToken.None);

    private protected sealed override IEvaluationExecutor<TCandidate> CreateExecutor(CancellationToken cancellationToken) => new Executor(this, cancellationToken);

    private IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random, CancellationToken cancellationToken)
    {
        return BatchExecution.Execute(
            candidates,
            this,
            static (candidate, itemRandom, evaluator) => evaluator.EvaluateCandidate(candidate, itemRandom),
            random,
            MaxDegreeOfParallelism,
            cancellationToken);
    }

    private sealed class Executor(SingleCandidateEvaluator<TCandidate> configuration, CancellationToken cancellationToken) : EvaluationExecutor<TCandidate>
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random) => configuration.Evaluate(candidates, random, cancellationToken);
        public override IReadOnlyList<ObjectiveVector>? TryScore(
            Neighbors<TCandidate> neighbors, ObjectiveVector quality, IRandomNumberGenerator random)
        {
            return null;
        }
        public override IReadOnlyList<ObjectiveVector> EvaluateWithinLimit(
            IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random)
        {
            return Evaluate(candidates, random);
        }
    }
}
