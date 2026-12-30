using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib;

public interface ICandidateSimilarityCalculator<TCandidate>
{
    /// <summary>
    /// Calculates the pairwise similarities of <paramref name="candidate"/>, returning a square matrix whose rows and
    /// columns match the count and order of <paramref name="candidate"/>, with entries in <c>[0, 1]</c>.
    /// </summary>
    RealMatrix CalculateSimilarity(IReadOnlyList<EvaluatedCandidate<TCandidate>> candidate);
}
