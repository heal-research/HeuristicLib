using System.Buffers;

namespace HEAL.HeuristicLib;

public static class ParetoFront
{
    public static IReadOnlyList<T> ExtractFrom<T>(IEnumerable<T> population, Func<T, ObjectiveVector> fitnessSelector, ObjectiveDirections objective)
        where T : IEquatable<T>
    {
        var uniqueItems = population.Distinct().ToList();
        var count = uniqueItems.Count;
        if (count <= 1)
            return uniqueItems;

        var objectives = ArrayPool<ObjectiveVector>.Shared.Rent(count);
        var isDominated = ArrayPool<bool>.Shared.Rent(count);
        try
        {
            isDominated.AsSpan(0, count).Clear();
            var expectedDimensions = objective.Directions.Length;
            for (var i = 0; i < count; i++)
                objectives[i] = fitnessSelector(uniqueItems[i]);

            ValidateObjectives(objectives, count, expectedDimensions);
            var directions = objective.Directions.AsSpan();
            MarkDominated(objectives, isDominated, count, directions);

            var result = new List<T>();
            for (var i = 0; i < count; i++)
            {
                if (!isDominated[i])
                    result.Add(uniqueItems[i]);
            }

            return result;
        }
        finally
        {
            Array.Clear(objectives, 0, count);
            ArrayPool<ObjectiveVector>.Shared.Return(objectives);
            ArrayPool<bool>.Shared.Return(isDominated);
        }
    }

    public static IReadOnlyList<EvaluatedCandidate<TCandidate>> ExtractFrom<TCandidate>(IEnumerable<EvaluatedCandidate<TCandidate>> population, ObjectiveDirections objective)
        where TCandidate : IEquatable<TCandidate>
    {
        var uniqueEvaluatedCandidates = population.Distinct().ToList();
        var count = uniqueEvaluatedCandidates.Count;
        if (count <= 1)
            return uniqueEvaluatedCandidates;

        var objectives = ArrayPool<ObjectiveVector>.Shared.Rent(count);
        var isDominated = ArrayPool<bool>.Shared.Rent(count);
        try
        {
            isDominated.AsSpan(0, count).Clear();
            var expectedDimensions = objective.Directions.Length;
            for (var i = 0; i < count; i++)
                objectives[i] = uniqueEvaluatedCandidates[i].ObjectiveVector;

            ValidateObjectives(objectives, count, expectedDimensions);
            var directions = objective.Directions.AsSpan();
            MarkDominated(objectives, isDominated, count, directions);

            var result = new List<EvaluatedCandidate<TCandidate>>();
            for (var i = 0; i < count; i++)
            {
                if (!isDominated[i])
                    result.Add(uniqueEvaluatedCandidates[i]);
            }

            return result;
        }
        finally
        {
            Array.Clear(objectives, 0, count);
            ArrayPool<ObjectiveVector>.Shared.Return(objectives);
            ArrayPool<bool>.Shared.Return(isDominated);
        }
    }

    private static void ValidateObjectives(ObjectiveVector[] objectives, int count, int expectedDimensions)
    {
        var firstLength = objectives[0].Count;
        for (var i = 1; i < count; i++)
        {
            if (objectives[i].Count != firstLength)
                throw new ArgumentException("Objective values must have the same length");
        }

        if (firstLength != expectedDimensions)
            throw new ArgumentException("An objective vector must have one value for each direction of the problem's objective.");
    }

    private static void MarkDominated(
        ObjectiveVector[] objectives, bool[] isDominated, int count, ReadOnlySpan<ObjectiveDirection> directions)
    {
        for (var i = 0; i < count; i++)
        {
            if (isDominated[i])
                continue;

            var candidate = objectives[i];
            for (var j = i + 1; j < count; j++)
            {
                if (isDominated[j])
                    continue;

                var relation = candidate.CompareToUnchecked(objectives[j], directions);
                if (relation == DominanceRelation.Dominates)
                {
                    isDominated[j] = true;
                }
                else if (relation == DominanceRelation.IsDominatedBy)
                {
                    isDominated[i] = true;
                    break;
                }
            }
        }
    }
}
