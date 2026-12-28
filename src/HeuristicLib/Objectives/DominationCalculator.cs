using System.Buffers;

namespace HEAL.HeuristicLib;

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
        var count = evaluatedCandidates.Count;
        if (count == 0)
            return [];
        if (count == 1)
            return [evaluatedCandidates[0]];

        var objectives = ArrayPool<ObjectiveVector>.Shared.Rent(count);
        var frontIndices = ArrayPool<int>.Shared.Rent(count);
        try
        {
            ExtractAndValidateObjectives(evaluatedCandidates, objectives, count, objective);
            var directions = objective.Directions.AsSpan();
            var frontCount = 0;

            for (var i = 0; i < count; i++)
            {
                var candidate = objectives[i];
                var dominated = false;
                var write = 0;
                for (var f = 0; f < frontCount; f++)
                {
                    var existingIndex = frontIndices[f];
                    var relation = CompareUnchecked(objectives[existingIndex], candidate, directions, dominateOnEqualQualities);
                    if (relation == DominanceRelation.Dominates)
                    {
                        dominated = true;
                        // Keep remaining existing indices untouched.
                        if (write != f)
                        {
                            for (var k = f; k < frontCount; k++)
                                frontIndices[write++] = frontIndices[k];
                            frontCount = write;
                        }
                        break;
                    }

                    if (relation != DominanceRelation.IsDominatedBy)
                        frontIndices[write++] = existingIndex;
                }

                if (!dominated)
                {
                    frontCount = write;
                    frontIndices[frontCount++] = i;
                }
            }

            // Keep the last pair in reverse order when both are on the front to preserve seeded results.
            if (frontCount >= 2 && frontIndices[frontCount - 2] == count - 2)
                (frontIndices[frontCount - 2], frontIndices[frontCount - 1]) = (frontIndices[frontCount - 1], frontIndices[frontCount - 2]);

            var result = new List<EvaluatedCandidate<T>>(frontCount);
            for (var i = 0; i < frontCount; i++)
                result.Add(evaluatedCandidates[frontIndices[i]]);
            return result;
        }
        finally
        {
            Array.Clear(objectives, 0, count);
            ArrayPool<ObjectiveVector>.Shared.Return(objectives);
            ArrayPool<int>.Shared.Return(frontIndices);
        }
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
        var result = new List<List<EvaluatedCandidate<T>>>(fronts.Count);
        for (var f = 0; f < fronts.Count; f++)
        {
            var indices = fronts[f];
            var front = new List<EvaluatedCandidate<T>>(indices.Count);
            for (var i = 0; i < indices.Count; i++)
                front.Add(evaluatedCandidates[indices[i]]);
            result.Add(front);
        }

        return result;
    }

    // Candidates that belong to fronts beyond maxCount retain rank = -1.
    internal static List<List<int>> CalculateFrontIndices<T>(IReadOnlyList<EvaluatedCandidate<T>> evaluatedCandidates,
        ObjectiveDirections objective, out int[] rank, bool dominateOnEqualQualities, int maxCount = int.MaxValue)
    {
        var count = evaluatedCandidates.Count;
        rank = new int[count];
        if (count == 0)
            return [];
        if (count == 1)
            return [[0]];

        rank.AsSpan().Fill(-1);

        var objectives = ArrayPool<ObjectiveVector>.Shared.Rent(count);
        var head = ArrayPool<int>.Shared.Rent(count);
        var tail = ArrayPool<int>.Shared.Rent(count);
        var dominationCount = ArrayPool<int>.Shared.Rent(count);
        var edgeCapacity = Math.Max(count * 4, 64);
        var edgeTarget = ArrayPool<int>.Shared.Rent(edgeCapacity);
        var edgeNext = ArrayPool<int>.Shared.Rent(edgeCapacity);
        try
        {
            ExtractAndValidateObjectives(evaluatedCandidates, objectives, count, objective);
            head.AsSpan(0, count).Fill(-1);
            dominationCount.AsSpan(0, count).Clear();

            var directions = objective.Directions.AsSpan();
            var edgeCount = 0;
            var current = new List<int>();

            for (var i = 0; i < count; i++)
            {
                var candidate = objectives[i];
                for (var j = i + 1; j < count; j++)
                {
                    var relation = CompareUnchecked(candidate, objectives[j], directions, dominateOnEqualQualities);
                    if (relation == DominanceRelation.Dominates)
                    {
                        AddEdge(i, j, head, tail, ref edgeTarget, ref edgeNext, ref edgeCount);
                        dominationCount[j]++;
                    }
                    else if (relation == DominanceRelation.IsDominatedBy)
                    {
                        dominationCount[i]++;
                        AddEdge(j, i, head, tail, ref edgeTarget, ref edgeNext, ref edgeCount);
                    }
                }

                if (dominationCount[i] == 0)
                {
                    rank[i] = 0;
                    current.Add(i);
                }
            }

            // Keep the last pair in reverse order when both are on the front to preserve seeded results.
            if (current.Count >= 2 && current[^2] == count - 2)
                (current[^2], current[^1]) = (current[^1], current[^2]);

            var fronts = new List<List<int>>();
            var collected = 0;
            while (current.Count > 0)
            {
                fronts.Add(current);
                collected += current.Count;
                if (collected >= maxCount)
                    break;

                var next = new List<int>();
                var nextRank = fronts.Count;
                for (var p = 0; p < current.Count; p++)
                {
                    for (var e = head[current[p]]; e >= 0; e = edgeNext[e])
                    {
                        var index = edgeTarget[e];
                        if (--dominationCount[index] != 0)
                            continue;

                        rank[index] = nextRank;
                        next.Add(index);
                    }
                }

                current = next;
            }

            return fronts;
        }
        finally
        {
            Array.Clear(objectives, 0, count);
            ArrayPool<ObjectiveVector>.Shared.Return(objectives);
            ArrayPool<int>.Shared.Return(head);
            ArrayPool<int>.Shared.Return(tail);
            ArrayPool<int>.Shared.Return(dominationCount);
            ArrayPool<int>.Shared.Return(edgeTarget);
            ArrayPool<int>.Shared.Return(edgeNext);
        }
    }

    private static void AddEdge(int from, int to, int[] head, int[] tail, ref int[] edgeTarget, ref int[] edgeNext, ref int edgeCount)
    {
        if (edgeCount == edgeTarget.Length)
        {
            var newSize = edgeTarget.Length * 2;
            var newTarget = ArrayPool<int>.Shared.Rent(newSize);
            var newNext = ArrayPool<int>.Shared.Rent(newSize);
            Array.Copy(edgeTarget, newTarget, edgeCount);
            Array.Copy(edgeNext, newNext, edgeCount);
            ArrayPool<int>.Shared.Return(edgeTarget);
            ArrayPool<int>.Shared.Return(edgeNext);
            edgeTarget = newTarget;
            edgeNext = newNext;
        }

        var edge = edgeCount++;
        edgeTarget[edge] = to;
        edgeNext[edge] = -1;
        if (head[from] < 0)
            head[from] = edge;
        else
            edgeNext[tail[from]] = edge;
        tail[from] = edge;
    }

    private static void ExtractAndValidateObjectives<T>(
        IReadOnlyList<EvaluatedCandidate<T>> candidates, ObjectiveVector[] objectives, int count, ObjectiveDirections objective)
    {
        var first = candidates[0].ObjectiveVector;
        objectives[0] = first;
        var firstLength = first.Count;
        var directionCount = objective.Directions.Length;

        for (var i = 1; i < count; i++)
        {
            var ov = candidates[i].ObjectiveVector;
            if (ov.Count != firstLength)
                throw new ArgumentException("Objective values must have the same length");
            objectives[i] = ov;
        }

        if (firstLength != directionCount)
            throw new ArgumentException("An objective vector must have one value for each direction of the problem's objective.");
    }

    private static DominanceRelation CompareUnchecked(ObjectiveVector candidate, ObjectiveVector other,
        ReadOnlySpan<ObjectiveDirection> directions, bool dominateOnEquals)
    {
        var relation = candidate.CompareToUnchecked(other, directions);
        if (relation != DominanceRelation.Equal)
            return relation;

        return dominateOnEquals ? DominanceRelation.Dominates : DominanceRelation.Incomparable;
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
