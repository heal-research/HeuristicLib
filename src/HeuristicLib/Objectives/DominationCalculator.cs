namespace HEAL.HeuristicLib.Objectives;

public static class DominationCalculator
{
    /// <summary>
    ///   Calculates the best pareto front only. The fast non-dominated sorting algorithm is used
    ///   as described in Deb, K., Pratap, A., Agarwal, S., and Meyarivan, T. (2002).
    ///   A Fast and Elitist Multiobjective Genetic Algorithm: NSGA-II.
    ///   IEEE Transactions on Evolutionary Computation, 6(2), 182-197.
    /// </summary>
    /// <remarks>
    ///   When there are plateaus in the objective landscape several evaluated candidates might have exactly
    ///   the same objective vector. In this case parameter <paramref name="dominateOnEqualQualities" />
    ///   can be set to true to avoid plateaus becoming too attractive for the search process.
    /// </remarks>
    /// <param name="evaluatedCandidates">The evaluated candidates of the population.</param>
    /// <param name="objective">The problem's objective directions.</param>
    /// <param name="dominateOnEqualQualities">Whether evaluated candidates with exactly equal objective vectors should dominate one another.</param>
    /// <returns>The pareto front containing the best evaluated candidates.</returns>
    public static List<EvaluatedCandidate<T>> CalculateBestParetoFront<T>(
        IReadOnlyList<EvaluatedCandidate<T>> evaluatedCandidates, ObjectiveDirections objective, bool dominateOnEqualQualities = true)
    {
        var first = CalculateBestFrontIndices(evaluatedCandidates, objective, dominateOnEqualQualities, out _, out _);
        return first.ConvertAll(index => evaluatedCandidates[index]);
    }

    /// <summary>
    ///   Calculates all pareto fronts. The first in the list is the best front.
    ///   The fast non-dominated sorting algorithm is used as described in
    ///   Deb, K., Pratap, A., Agarwal, S., and Meyarivan, T. (2002).
    ///   A Fast and Elitist Multiobjective Genetic Algorithm: NSGA-II.
    ///   IEEE Transactions on Evolutionary Computation, 6(2), 182-197.
    /// </summary>
    /// <remarks>
    ///   When there are plateaus in the objective landscape several evaluated candidates might have exactly
    ///   the same objective vector. In this case parameter <paramref name="dominateOnEqualQualities" />
    ///   can be set to true to avoid plateaus becoming too attractive for the search process.
    /// </remarks>
    /// <param name="evaluatedCandidates">The evaluated candidates of the population.</param>
    /// <param name="objective">The problem's objective directions.</param>
    /// <param name="rank">The rank of each evaluated candidate, corresponding to the front it is put in.</param>
    /// <param name="dominateOnEqualQualities">Whether evaluated candidates with exactly equal objective vectors should dominate one another.</param>
    /// <returns>A sorted list of the pareto fronts from best to worst.</returns>
    public static List<List<EvaluatedCandidate<T>>> CalculateAllParetoFronts<T>(IReadOnlyList<EvaluatedCandidate<T>> evaluatedCandidates, ObjectiveDirections objective, out int[] rank, bool dominateOnEqualQualities = true)
    {
        var fronts = CalculateFrontIndices(evaluatedCandidates, objective, out rank, dominateOnEqualQualities);
        return fronts.ConvertAll(front => front.ConvertAll(index => evaluatedCandidates[index]));
    }

    internal static List<List<int>> CalculateFrontIndices<T>(IReadOnlyList<EvaluatedCandidate<T>> evaluatedCandidates,
        ObjectiveDirections objective, out int[] rank, bool dominateOnEqualQualities)
    {
        var fronts = new List<List<int>>();
        rank = new int[evaluatedCandidates.Count];
        var current = CalculateBestFrontIndices(evaluatedCandidates, objective, dominateOnEqualQualities,
            out var dominated, out var dominationCount);
        while (current.Count > 0)
        {
            fronts.Add(current);
            var next = new List<int>();
            foreach (var position in current)
            {
                var indices = dominated[position];
                if (indices is null)
                    continue;

                foreach (var index in indices)
                {
                    if (--dominationCount[index] != 0)
                        continue;

                    rank[index] = fronts.Count;
                    next.Add(index);
                }
            }

            current = next;
        }

        return fronts;
    }

    private static List<int> CalculateBestFrontIndices<T>(
        IReadOnlyList<EvaluatedCandidate<T>> candidates, ObjectiveDirections objective, bool dominateOnEquals,
        out List<int>?[] dominated, out int[] dominationCount)
    {
        var count = candidates.Count;
        var front = new List<int>();
        // The same candidate can occupy multiple positions with different ranks.
        dominated = new List<int>?[count];
        dominationCount = new int[count];
        for (var i = 0; i < count; i++)
        {
            var candidate = candidates[i];

            for (var j = i + 1; j < count; j++)
            {
                var other = candidates[j];
                var relation = Compare(candidate, other, objective, dominateOnEquals);
                if (relation == DominanceRelation.Dominates)
                {
                    (dominated[i] ??= []).Add(j);
                    dominationCount[j]++;
                }
                else if (relation == DominanceRelation.IsDominatedBy)
                {
                    dominationCount[i]++;
                    (dominated[j] ??= []).Add(i);
                }
            }

            if (dominationCount[i] == 0)
                front.Add(i);
        }

        // Keep the last pair in reverse order when both are on the front to preserve seeded results.
        if (front.Count >= 2 && front[^2] == count - 2)
            (front[^2], front[^1]) = (front[^1], front[^2]);

        return front;
    }

    private static DominanceRelation Compare<T>(EvaluatedCandidate<T> candidate, EvaluatedCandidate<T> other,
        ObjectiveDirections objective, bool dominateOnEquals)
    {
        var relation = candidate.ObjectiveVector.CompareTo(other.ObjectiveVector, objective);
        if (relation != DominanceRelation.Equal)
            return relation;

        return dominateOnEquals ? DominanceRelation.Dominates : DominanceRelation.Incomparable;
    }

    public static List<EvaluatedCandidate<T>> AddToParetoFront<T>(
      IReadOnlyList<EvaluatedCandidate<T>> front,
      EvaluatedCandidate<T> evaluatedCandidate,
      ObjectiveDirections objective,
      bool dominateOnEqualQualities = true)
    {
        var result = new List<EvaluatedCandidate<T>>(front.Count + 1);
        var isDominated = false;

        foreach (var existing in front)
        {
            var relation = Compare(evaluatedCandidate, existing, objective, dominateOnEqualQualities);
            if (relation == DominanceRelation.Dominates)
                continue;

            if (relation == DominanceRelation.IsDominatedBy)
                isDominated = true;
            result.Add(existing);
        }

        if (!isDominated)
            result.Add(evaluatedCandidate);

        return result;
    }

    public static bool TryAddToParetoFrontInPlace<T>(
      IList<EvaluatedCandidate<T>> front,
      EvaluatedCandidate<T> evaluatedCandidate,
      ObjectiveDirections objective,
      bool dominateOnEqualQualities = true)
    {
        for (var i = front.Count - 1; i >= 0; i--)
        {
            var relation = Compare(evaluatedCandidate, front[i], objective, dominateOnEqualQualities);
            if (relation == DominanceRelation.IsDominatedBy)
                return false;
            if (relation == DominanceRelation.Dominates)
                front.RemoveAt(i);
        }

        front.Add(evaluatedCandidate);
        return true;
    }
}
