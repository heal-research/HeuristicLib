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
        return CalculateBestFront(evaluatedCandidates, objective, dominateOnEqualQualities, out _, out _);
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
        var fronts = new List<List<EvaluatedCandidate<T>>>();
        rank = new int[evaluatedCandidates.Count];
        if (evaluatedCandidates.Count == 0)
            return fronts;

        var first = CalculateBestFront(evaluatedCandidates, objective, dominateOnEqualQualities,
            out var dominated, out var dominationCount);
        fronts.Add(first);
        while (fronts[^1].Count > 0)
        {
            var next = new List<EvaluatedCandidate<T>>();
            foreach (var candidate in fronts[^1])
            {
                if (!dominated.TryGetValue(candidate, out var indices))
                    continue;

                foreach (var index in indices)
                {
                    if (--dominationCount[index] != 0)
                        continue;

                    rank[index] = fronts.Count;
                    next.Add(evaluatedCandidates[index]);
                }
            }

            if (next.Count == 0)
                break;

            fronts.Add(next);
        }

        return fronts;
    }

    private static List<EvaluatedCandidate<T>> CalculateBestFront<T>(
        IReadOnlyList<EvaluatedCandidate<T>> candidates, ObjectiveDirections objective, bool dominateOnEquals,
        out Dictionary<EvaluatedCandidate<T>, List<int>> dominated, out int[] dominationCount)
    {
        var count = candidates.Count;
        var front = new List<EvaluatedCandidate<T>>();
        dominated = new Dictionary<EvaluatedCandidate<T>, List<int>>(ReferenceEqualityComparer.Instance);
        dominationCount = new int[count];
        for (var i = 0; i < count - 1; i++)
        {
            var candidate = candidates[i];
            if (!dominated.TryGetValue(candidate, out var dominatedByCandidate))
                dominated[candidate] = dominatedByCandidate = [];

            for (var j = i + 1; j < count; j++)
            {
                var other = candidates[j];
                var relation = Compare(candidate, other, objective, dominateOnEquals);
                if (relation == DominanceRelation.Dominates)
                {
                    dominatedByCandidate.Add(j);
                    dominationCount[j]++;
                }
                else if (relation == DominanceRelation.IsDominatedBy)
                {
                    dominationCount[i]++;
                    if (!dominated.TryGetValue(other, out var dominatedByOther))
                        dominated[other] = dominatedByOther = [];
                    dominatedByOther.Add(i);
                }
            }

            // Preserve the order in which the final pair enters the front.
            if (i == count - 2 && dominationCount[^1] == 0)
                front.Add(candidates[^1]);
            if (dominationCount[i] == 0)
                front.Add(candidate);
        }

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
