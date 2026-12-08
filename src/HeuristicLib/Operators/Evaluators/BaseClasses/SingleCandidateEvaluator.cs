using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Operators.Evaluators;

public abstract record SingleCandidateEvaluator<TCandidate, TSearchSpace, TProblem>
    : StatelessEvaluator<TCandidate, TSearchSpace, TProblem>
    where TSearchSpace : class, ISearchSpace<TCandidate>
    where TProblem : class, IProblem<TCandidate, TSearchSpace>
{
    public ExecutionConcurrency Concurrency { get; init; } = ExecutionConcurrency.Sequential();

    public static Parameter<SingleCandidateEvaluator<TCandidate, TSearchSpace, TProblem>, ExecutionConcurrency> ConcurrencyParameter { get; } =
        new(nameof(Concurrency), static evaluator => evaluator.Concurrency, static (evaluator, value) => evaluator with { Concurrency = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [ConcurrencyParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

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
            Concurrency,
            cancellationToken);
    }

    private sealed class Executor(SingleCandidateEvaluator<TCandidate, TSearchSpace, TProblem> configuration, TProblem problem, CancellationToken cancellationToken) : EvaluationExecutor<TCandidate>
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random) => configuration.Evaluate(candidates, random, problem.SearchSpace, problem, cancellationToken);
    }
}

public abstract record SingleCandidateEvaluator<TCandidate, TSearchSpace>
    : StatelessEvaluator<TCandidate, TSearchSpace>
    where TSearchSpace : class, ISearchSpace<TCandidate>
{
    public ExecutionConcurrency Concurrency { get; init; } = ExecutionConcurrency.Sequential();

    public static Parameter<SingleCandidateEvaluator<TCandidate, TSearchSpace>, ExecutionConcurrency> ConcurrencyParameter { get; } =
        new(nameof(Concurrency), static evaluator => evaluator.Concurrency, static (evaluator, value) => evaluator with { Concurrency = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [ConcurrencyParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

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
            Concurrency,
            cancellationToken);
    }

    private sealed class Executor(SingleCandidateEvaluator<TCandidate, TSearchSpace> configuration, TSearchSpace searchSpace, CancellationToken cancellationToken) : EvaluationExecutor<TCandidate>
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random) => configuration.Evaluate(candidates, random, searchSpace, cancellationToken);
    }
}

public abstract record SingleCandidateEvaluator<TCandidate>
    : StatelessEvaluator<TCandidate>
{
    public ExecutionConcurrency Concurrency { get; init; } = ExecutionConcurrency.Sequential();

    public static Parameter<SingleCandidateEvaluator<TCandidate>, ExecutionConcurrency> ConcurrencyParameter { get; } =
        new(nameof(Concurrency), static evaluator => evaluator.Concurrency, static (evaluator, value) => evaluator with { Concurrency = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [ConcurrencyParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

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
            Concurrency,
            cancellationToken);
    }

    private sealed class Executor(SingleCandidateEvaluator<TCandidate> configuration, CancellationToken cancellationToken) : EvaluationExecutor<TCandidate>
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random) => configuration.Evaluate(candidates, random, cancellationToken);
    }
}
