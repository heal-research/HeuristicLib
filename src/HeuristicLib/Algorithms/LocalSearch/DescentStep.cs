using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib.LocalSearch;

/// <summary>One step of a search that moves only to better neighbors, for algorithms such as a hill climber.</summary>
public static class DescentStep
{
    extension<TCandidate>(IEvaluationExecutor<TCandidate> evaluator)
    {
        /// <summary>Returns the better neighbor a step moves to, with its full evaluation, or null when no neighbor is better.</summary>
        /// <remarks>
        /// The first of equally good neighbors wins. A neighbor whose score is better only by rounding, which its full
        /// evaluation does not confirm, is not better. When that happens to the best neighbor, or when a limit has no evaluation
        /// left for it, the step moves to the best one that was evaluated in full instead of scored, if there is any. With
        /// several objectives, a neighbor that is better only by rounding can hide one that is really better in another objective.
        /// <para>
        /// A step that finds no better neighbor evaluates the best one it saw in full as well. Scores that belong to another
        /// objective often hide every improvement, and nothing else would notice.
        /// </para>
        /// </remarks>
        /// <param name="batches">The neighbors of <paramref name="current"/>, read only as far as the step needs them.</param>
        /// <param name="current">The current solution with the quality this evaluator gave it.</param>
        /// <param name="direction">
        /// Whether to stop at the first batch with a better neighbor and take the best one of that batch, or to take the
        /// best neighbor of all batches.
        /// </param>
        /// <param name="random">The random number generator of the step. Each batch gets its own fork, keyed by the batch index.</param>
        /// <param name="problem">The problem of the run.</param>
        /// <exception cref="InvalidOperationException">A full evaluation contradicts the score of a neighbor.</exception>
        public EvaluatedCandidate<TCandidate>? FindImprovement(
            IEnumerable<Neighbors<TCandidate>> batches, EvaluatedCandidate<TCandidate> current,
            LocalSearchDirection direction, IRandomNumberGenerator random, IProblem problem)
        {
            (ExaminedNeighbors<TCandidate> Batch, int Index)? best = null;
            // Neighbors without scores can use up the evaluation that a limit keeps for the best scored one.
            EvaluatedCandidate<TCandidate>? bestEvaluated = null;
            var bestQuality = current.ObjectiveVector;
            var improves = false;
            foreach (var (batch, neighbors) in batches.Index())
            {
                var examined = evaluator.Examine(neighbors, current, random.Fork(batch), problem);
                var foundBetter = false;
                for (var i = 0; i < examined.Qualities.Count; i++)
                {
                    var quality = examined.Qualities[i];
                    if (examined.IsEvaluated && quality.IsBetterThan((bestEvaluated ?? current).ObjectiveVector, problem.Objective))
                        bestEvaluated = examined.Confirm(i);
                    if (quality.IsBetterThan(improves ? bestQuality : current.ObjectiveVector, problem.Objective))
                        improves = foundBetter = true;

                    // Until there is an improvement, the best of the other neighbors is kept for the check at the end.
                    else if (improves || (best is not null && !quality.IsBetterThan(bestQuality, problem.Objective)))
                        continue;

                    (best, bestQuality) = ((examined, i), quality);
                }

                if (!foundBetter || direction != LocalSearchDirection.FirstImprovement)
                    continue;
                if (ConfirmBest() is EvaluatedCandidate<TCandidate> improvement)
                    return improvement;

                // It was better only by rounding, so it does not stand in the way of the neighbors after it.
                (best, bestQuality, improves) = (null, current.ObjectiveVector, false);
            }

            return ConfirmBest();

            EvaluatedCandidate<TCandidate>? ConfirmBest()
            {
                if (best is not var (batch, index))
                    return null;
                return batch.Confirm(index) is EvaluatedCandidate<TCandidate> confirmed
                    && confirmed.ObjectiveVector.IsBetterThan(current.ObjectiveVector, problem.Objective)
                    && bestEvaluated?.ObjectiveVector.IsBetterThan(confirmed.ObjectiveVector, problem.Objective) != true
                    ? confirmed
                    : bestEvaluated;
            }
        }
    }
}
