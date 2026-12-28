using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Composition;

/// <summary>
/// Evaluates every neighbor that another evaluator scores in full as well and ends the run when the two contradict each other.
/// </summary>
/// <remarks>
/// This is a testing tool, because it removes the speed that scores give. A search without it compares only the neighbors it
/// moves to and the best one of its last step.
/// </remarks>
[Configuration("ScoreVerifyingEvaluator")]
public sealed record ScoreVerifyingEvaluator<TCandidate> : WrappingOperator<Evaluation, TCandidate>
{
    public ScoreVerifyingEvaluator(IOperator<Evaluation, TCandidate> childOperator)
        : base(childOperator)
    { }

    protected override IExecutor CreateExecutor<TRunSearchSpace, TRunProblem, TRunSearchState>(
        ResolutionScope<TCandidate, TRunSearchSpace, TRunProblem, TRunSearchState> scope)
    {
        return new Executor(scope.Resolve(ChildOperator), scope.Problem);
    }

    private sealed class Executor(IEvaluationExecutor<TCandidate> child, IProblem problem) : EvaluationExecutor<TCandidate>
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random)
        {
            return child.Evaluate(candidates, random);
        }

        public override IReadOnlyList<ObjectiveVector>? TryScore(
            Neighbors<TCandidate> neighbors, ObjectiveVector quality, IRandomNumberGenerator random)
        {
            if (child.TryScore(neighbors, quality, random.Fork("Scoring")) is not IReadOnlyList<ObjectiveVector> scores)
                return null;
            if (scores.Count == 0)
                return scores;

            // A limit may have too few evaluations left to compare all scores, and then only the compared ones are returned.
            var evaluated = child.EvaluateWithinLimit(neighbors.Take(scores.Count).BuildAll(), random.Fork("Verification"));
            for (var i = 0; i < evaluated.Count; i++)
                MoveScores.ThrowIfContradicted(problem, neighbors.GetMove(i), quality, scores[i], evaluated[i]);
            return [.. scores.Take(evaluated.Count)];
        }

        public override IReadOnlyList<ObjectiveVector> EvaluateWithinLimit(
            IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random)
        {
            return child.EvaluateWithinLimit(candidates, random);
        }
    }
}

public static class ScoreVerifyingEvaluatorExtensions
{
    extension<TCandidate>(IOperator<Evaluation, TCandidate> evaluator)
    {
        /// <summary>Checks every score against a full evaluation, for tests.</summary>
        public ScoreVerifyingEvaluator<TCandidate> VerifyingScores() => new(evaluator);
    }
}
