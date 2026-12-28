using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib;

internal static class PopulationReevaluation
{
    extension<TCandidate>(IEvaluationExecutor<TCandidate> evaluator)
    {
        /// <summary>Renews the qualities of the members. Those that a limit has no evaluation left for keep the old one.</summary>
        internal IReadOnlyList<EvaluatedCandidate<TCandidate>> Reevaluate(Population<TCandidate> population, IRandomNumberGenerator random)
        {
            var qualities = evaluator.EvaluateWithinLimit(population.Candidates, random);
            return [
                .. population.EvaluatedCandidates.Select((member, i) => i < qualities.Count
                    ? member.Candidate.ToEvaluated(qualities[i])
                    : member)
            ];
        }
    }
}
