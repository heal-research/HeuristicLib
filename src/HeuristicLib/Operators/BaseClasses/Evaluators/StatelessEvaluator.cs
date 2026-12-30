using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib.Operators;

public abstract record StatelessEvaluator<TCandidate, TSearchSpace, TProblem> : Evaluator<TCandidate, TSearchSpace, TProblem>
    where TSearchSpace : class, ISearchSpace<TCandidate>
    where TProblem : class, IProblem<TCandidate, TSearchSpace>
{
    protected sealed override IEvaluationExecutor<TCandidate> CreateExecutor<TRunSearchState>(ResolutionScope<TCandidate, TSearchSpace, TProblem, TRunSearchState> scope) => CreateExecutor(scope.Problem, scope.CancellationToken);

    // Lets the single-candidate base check the token between candidates.
    private protected virtual IEvaluationExecutor<TCandidate> CreateExecutor(TProblem problem, CancellationToken cancellationToken) => new Executor(this, problem);

    public abstract IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random, TSearchSpace searchSpace, TProblem problem);

    private sealed class Executor(StatelessEvaluator<TCandidate, TSearchSpace, TProblem> configuration, TProblem problem) : EvaluationExecutor<TCandidate>
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random) => configuration.Evaluate(candidates, random, problem.SearchSpace, problem);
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

public abstract record StatelessEvaluator<TCandidate, TSearchSpace> : Evaluator<TCandidate, TSearchSpace>
    where TSearchSpace : class, ISearchSpace<TCandidate>
{
    protected sealed override IEvaluationExecutor<TCandidate> CreateExecutor<TRunSearchState>(ResolutionScope<TCandidate, TSearchSpace, IProblem<TCandidate, TSearchSpace>, TRunSearchState> scope) => CreateExecutor(scope.SearchSpace, scope.CancellationToken);

    // Lets the single-candidate base check the token between candidates.
    private protected virtual IEvaluationExecutor<TCandidate> CreateExecutor(TSearchSpace searchSpace, CancellationToken cancellationToken) => new Executor(this, searchSpace);

    public abstract IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random, TSearchSpace searchSpace);

    private sealed class Executor(StatelessEvaluator<TCandidate, TSearchSpace> configuration, TSearchSpace searchSpace) : EvaluationExecutor<TCandidate>
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random) => configuration.Evaluate(candidates, random, searchSpace);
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

public abstract record StatelessEvaluator<TCandidate> : Evaluator<TCandidate>, IEvaluationExecutor<TCandidate>
{
    protected sealed override IEvaluationExecutor<TCandidate> CreateExecutor<TRunSearchState>(ResolutionScope<TCandidate, ISearchSpace<TCandidate>, IProblem<TCandidate, ISearchSpace<TCandidate>>, TRunSearchState> scope) => CreateExecutor(scope.CancellationToken);

    // Lets the single-candidate base check the token between candidates.
    private protected virtual IEvaluationExecutor<TCandidate> CreateExecutor(CancellationToken cancellationToken) => this;

    public abstract IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random);

    // Hidden, because an evaluator that cannot wrap another one has no use for it.
    IReadOnlyList<ObjectiveVector>? IEvaluationExecutor<TCandidate>.TryScore(
        Neighbors<TCandidate> neighbors, ObjectiveVector quality, IRandomNumberGenerator random)
    {
        return null;
    }
    public IReadOnlyList<ObjectiveVector> EvaluateWithinLimit(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random)
    {
        return Evaluate(candidates, random);
    }
}
