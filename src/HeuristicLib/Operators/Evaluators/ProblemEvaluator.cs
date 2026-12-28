using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib;

/// <summary>
/// Evaluates candidates directly through the problem. This is the ordinary evaluator and the innermost child of every
/// evaluator composition.
/// </summary>
/// <remarks>
/// In a run it passes the run's cancellation token to the problem, so that a slow evaluation can be canceled. Neighbors
/// are scored by a problem that implements <see cref="IScoresMoves{TCandidate, TMove}"/> for their kind of move.
/// </remarks>
public record ProblemEvaluator<TCandidate, TSearchSpace, TProblem>
    : Evaluator<TCandidate, TSearchSpace, TProblem>
    where TSearchSpace : class, ISearchSpace<TCandidate>
    where TProblem : class, IProblem<TCandidate, TSearchSpace>
{
    protected sealed override IEvaluationExecutor<TCandidate> CreateExecutor<TRunSearchState>(ResolutionScope<TCandidate, TSearchSpace, TProblem, TRunSearchState> scope) =>
        new Executor(scope.Problem, scope.CancellationToken);

    public IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random, TSearchSpace searchSpace, TProblem problem) =>
        ProblemEvaluator.Evaluate(candidates, random, problem);

    private sealed class Executor(TProblem problem, CancellationToken cancellationToken) : EvaluationExecutor<TCandidate>
    {
        private readonly IMoveScoreProvider<TCandidate> moveScores = MoveScores.ProviderOf<TCandidate>(problem);

        public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random)
        {
            // A problem may ignore the token, but a canceled run starts no further evaluation.
            cancellationToken.ThrowIfCancellationRequested();
            return problem.Evaluate(candidates, random, cancellationToken);
        }

        public override IReadOnlyList<ObjectiveVector> EvaluateWithinLimit(
            IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random)
        {
            return Evaluate(candidates, random);
        }

        public override IReadOnlyList<ObjectiveVector>? TryScore(
            Neighbors<TCandidate> neighbors, ObjectiveVector quality, IRandomNumberGenerator random)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return neighbors.ScoreWith(moveScores, quality);
        }
    }
}

/// <inheritdoc/>
[Configuration("ProblemEvaluator")]
public record ProblemEvaluator<TCandidate>
    : ProblemEvaluator<TCandidate, ISearchSpace<TCandidate>, IProblem<TCandidate, ISearchSpace<TCandidate>>>;

public static class ProblemEvaluator
{
    public static ProblemEvaluator<TCandidate> For<TCandidate>(IProblem<TCandidate, ISearchSpace<TCandidate>> problem) => new();


    public static IReadOnlyList<ObjectiveVector> Evaluate<TCandidate, TSearchSpace>(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random, IProblem<TCandidate, TSearchSpace> problem)
        where TSearchSpace : class, ISearchSpace<TCandidate> =>
        problem.Evaluate(candidates, random);
}

public static class ProblemEvaluatorExtensions
{
    extension<TCandidate, TSearchSpace>(IProblem<TCandidate, TSearchSpace> problem)
        where TSearchSpace : class, ISearchSpace<TCandidate>
    {
        public ProblemEvaluator<TCandidate, TSearchSpace, IProblem<TCandidate, TSearchSpace>> CreateEvaluator() => new();
    }
}
