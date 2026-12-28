using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Analysis;

/// <summary>One successful evaluation call, with the objective vectors it returned in candidate order.</summary>
/// <remarks>
/// The search space and problem are read at the candidate's interfaces, so an observation fits every run over the
/// candidate.
/// </remarks>
[ConfigurationOption("Evaluation")]
public sealed record EvaluationObservation<TCandidate>(
    IOperator<Evaluation, TCandidate> Evaluator,
    ValueArray<TCandidate> Candidates,
    ValueArray<ObjectiveVector> ObjectiveVectors,
    ISearchSpace<TCandidate> SearchSpace,
    IProblem<TCandidate, ISearchSpace<TCandidate>> Problem)
    : IInvocationObservation<Evaluation, TCandidate, EvaluationObservation<TCandidate>>
{
    static IExecutor IInvocationObservation<Evaluation, TCandidate, EvaluationObservation<TCandidate>>.Wrap<TSearchState>(
        IExecutor executor, IOperator<Evaluation, TCandidate> source, Action<EvaluationObservation<TCandidate>> record,
        IProblem<TCandidate, ISearchSpace<TCandidate>> problem) =>
        new Executor((IEvaluationExecutor<TCandidate>)executor, source, record, problem);

    private sealed class Executor(IEvaluationExecutor<TCandidate> executor,
        IOperator<Evaluation, TCandidate> evaluator, Action<EvaluationObservation<TCandidate>> observe, IProblem<TCandidate, ISearchSpace<TCandidate>> problem)
        : EvaluationExecutor<TCandidate>
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random)
        {
            var objectiveVectors = executor.Evaluate(candidates, random);
            observe(new EvaluationObservation<TCandidate>(evaluator, candidates.ToValueArray(), objectiveVectors.ToValueArray(), problem.SearchSpace, problem));
            return objectiveVectors;
        }

        // A scored neighbor has no candidate to record. Algorithms evaluate the ones they move to, which is recorded.
        public override IReadOnlyList<ObjectiveVector>? TryScore(
            Neighbors<TCandidate> neighbors, ObjectiveVector quality, IRandomNumberGenerator random)
        {
            return executor.TryScore(neighbors, quality, random);
        }

        public override IReadOnlyList<ObjectiveVector> EvaluateWithinLimit(
            IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random)
        {
            var objectiveVectors = executor.EvaluateWithinLimit(candidates, random);
            if (objectiveVectors.Count > 0)
                observe(new EvaluationObservation<TCandidate>(
                    evaluator, candidates.Take(objectiveVectors.Count).ToValueArray(), objectiveVectors.ToValueArray(), problem.SearchSpace,
                    problem));
            return objectiveVectors;
        }
    }
}
