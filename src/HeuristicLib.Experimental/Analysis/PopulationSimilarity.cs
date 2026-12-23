using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Inspection;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Objectives;

namespace HEAL.HeuristicLib.Analysis;

/// <summary>
/// The pairwise similarity of one population, and the smallest, mean and largest average similarity over it.
/// </summary>
/// <remarks>
/// <see cref="Matrix"/> is the raw similarity of every candidate pair, indexed in the order the candidates were ranked
/// by the run's objective. A single candidate has no pair, so its <see cref="Average"/> holds <see cref="double.NaN"/> only.
/// </remarks>
public sealed record PopulationSimilarity(RealMatrix Matrix, MinMeanMax Average);

public interface ICandidateSimilarityCalculator<TCandidate>
{
    /// <summary>
    /// Calculates the pairwise similarities of <paramref name="candidate"/>, returning a square matrix whose rows and
    /// columns match the count and order of <paramref name="candidate"/>, with entries in <c>[0, 1]</c>.
    /// </summary>
    RealMatrix CalculateSimilarity(IReadOnlyList<EvaluatedCandidate<TCandidate>> candidate);
}

public static class PopulationSimilarityExtensions
{
    extension<TCandidate>(IReadOnlyList<EvaluatedCandidate<TCandidate>> population)
    {
        /// <summary>Calculates the pairwise similarity of the population and the summary over it.</summary>
        /// <remarks>The matrix is indexed in the order the candidates rank by the objective directions.</remarks>
        public PopulationSimilarity Similarity(ICandidateSimilarityCalculator<TCandidate> candidateSimilarity,
            ObjectiveDirections objective, IComparer<ObjectiveVector>? objectiveComparer = null)
        {
            if (population.Count == 0)
                throw new InvalidOperationException("There are no candidates, cannot determine population similarity.");

            var candidates = population.OrderBy(candidate => candidate.ObjectiveVector, objectiveComparer ?? objective.GetRequiredTotalOrder()).ToArray();
            var similarities = candidateSimilarity.CalculateSimilarity(candidates);
            var count = candidates.Length;
            if (similarities.Rows != count || similarities.Columns != count)
                throw new InvalidOperationException($"The similarity matrix must be {count} by {count}, but was {similarities.Rows} by {similarities.Columns}.");
            if (count == 1)
                return new PopulationSimilarity(similarities, new MinMeanMax(double.NaN, double.NaN, double.NaN));

            var minSimilarities = new double[count];
            var meanSimilarities = new double[count];
            var maxSimilarities = new double[count];

            for (var i = 0; i < count; i++)
            {
                minSimilarities[i] = 1;
                for (var j = 0; j < count; j++)
                {
                    if (i == j)
                        continue;

                    var similarity = similarities[i, j];
                    if (similarity is < 0 or > 1)
                        throw new InvalidOperationException("Solution similarities have to be in the interval [0;1].");

                    if (minSimilarities[i] > similarity)
                        minSimilarities[i] = similarity;
                    meanSimilarities[i] += similarity;
                    if (maxSimilarities[i] < similarity)
                        maxSimilarities[i] = similarity;
                }

                meanSimilarities[i] /= count - 1;
            }

            return new PopulationSimilarity(
                similarities,
                new MinMeanMax(minSimilarities.Average(), meanSimilarities.Average(), maxSimilarities.Average()));
        }
    }
}

public static class PopulationSimilarityTraces
{
    extension<TCandidate, TSearchState>(ObservationSource<AlgorithmObservation<TCandidate, TSearchState>> iterations)
        where TSearchState : class, IPopulationState<TCandidate>
    {
        /// <summary>
        /// Traces the pairwise similarity of the population each iteration yields, matrix included.
        /// </summary>
        public TraceAnalyzer<AlgorithmObservation<TCandidate, TSearchState>, PopulationSimilarity> TracePopulationSimilarity(
            ICandidateSimilarityCalculator<TCandidate> candidateSimilarity,
            IReadOnlyList<IClock>? clocks = null,
            TraceRetention? retention = null) =>
            iterations.Trace(
                observation => observation.State.Population.EvaluatedCandidates.Similarity(candidateSimilarity, observation.Problem.Objective),
                clocks, retention);

        /// <summary>
        /// Traces the smallest, mean and largest average pairwise similarity of the population each iteration yields,
        /// without keeping the matrix it came from.
        /// </summary>
        /// <remarks>
        /// Prefer this over <c>TracePopulationSimilarity</c> when only the summary is read: a trace keeps every entry,
        /// and a matrix per iteration grows with the square of the population size.
        /// </remarks>
        public TraceAnalyzer<AlgorithmObservation<TCandidate, TSearchState>, MinMeanMax> TraceAverageSimilarity(
            ICandidateSimilarityCalculator<TCandidate> candidateSimilarity,
            IReadOnlyList<IClock>? clocks = null,
            TraceRetention? retention = null) =>
            iterations.Trace(
                observation => observation.State.Population.EvaluatedCandidates.Similarity(candidateSimilarity, observation.Problem.Objective).Average,
                clocks, retention);
    }
}
