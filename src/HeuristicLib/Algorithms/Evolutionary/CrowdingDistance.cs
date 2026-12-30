using System.Buffers;

namespace HEAL.HeuristicLib.Evolutionary;

public static class CrowdingDistance
{
    public static double[] CalculateCrowdingDistances(IReadOnlyList<ObjectiveVector> population)
    {
        var n = population.Count;
        switch (n)
        {
            case 0:
                return [];
            case 1:
                return [double.PositiveInfinity];
            case <= 2:
                return [double.PositiveInfinity, double.PositiveInfinity];
        }

        var distances = new double[n];
        var m = population[0].Count;
        var indices = ArrayPool<int>.Shared.Rent(n);
        var keys = ArrayPool<double>.Shared.Rent(n);
        try
        {
            for (var i = 0; i < n; i++)
                indices[i] = i;

            var indexSpan = indices.AsSpan(0, n);
            var keyComparer = new KeyIndexComparer(keys);
            for (var obj = 0; obj < m; obj++)
            {
                for (var i = 0; i < n; i++)
                    keys[i] = population[i][obj];

                AccumulateObjective(indexSpan, keys, keyComparer, distances, n);
            }
        }
        finally
        {
            ArrayPool<int>.Shared.Return(indices);
            ArrayPool<double>.Shared.Return(keys);
        }

        return distances;
    }

    internal static double[] CalculateCrowdingDistances<T>(IReadOnlyList<EvaluatedCandidate<T>> population, List<int> positions)
    {
        var n = positions.Count;
        switch (n)
        {
            case 0:
                return [];
            case 1:
                return [double.PositiveInfinity];
            case <= 2:
                return [double.PositiveInfinity, double.PositiveInfinity];
        }

        var distances = new double[n];
        var m = population[positions[0]].ObjectiveVector.Count;
        var indices = ArrayPool<int>.Shared.Rent(n);
        var keys = ArrayPool<double>.Shared.Rent(n);
        try
        {
            for (var i = 0; i < n; i++)
                indices[i] = i;

            var indexSpan = indices.AsSpan(0, n);
            var keyComparer = new KeyIndexComparer(keys);
            for (var obj = 0; obj < m; obj++)
            {
                for (var i = 0; i < n; i++)
                    keys[i] = population[positions[i]].ObjectiveVector[obj];

                AccumulateObjective(indexSpan, keys, keyComparer, distances, n);
            }
        }
        finally
        {
            ArrayPool<int>.Shared.Return(indices);
            ArrayPool<double>.Shared.Return(keys);
        }

        return distances;
    }

    private static void AccumulateObjective(Span<int> indices, double[] keys, KeyIndexComparer comparer, double[] distances, int n)
    {
        indices.Sort(comparer);

        // NaN sorts last and takes no part in this dimension. It is the worst possible value, so treating it as a
        // boundary point would award it the maximum crowding distance. Its distance stays at zero instead.
        var orderedCount = n;
        while (orderedCount > 0 && double.IsNaN(keys[indices[orderedCount - 1]]))
        {
            orderedCount--;
        }

        if (orderedCount < 2)
        {
            return;
        }

        var minVal = keys[indices[0]];
        var maxVal = keys[indices[orderedCount - 1]];
        // A finite range wider than the double range is normalized at half scale, which keeps every gap's ratio.
        var scale = double.IsFinite(minVal) && double.IsFinite(maxVal) && double.IsInfinity(maxVal - minVal) ? 0.5 : 1.0;
        var range = (maxVal * scale) - (minVal * scale);

        // A non-finite range cannot normalize a difference: every internal distance would collapse to zero or NaN.
        if (range <= 0.0 || !double.IsFinite(range))
        {
            return;
        }

        distances[indices[0]] = double.PositiveInfinity;
        distances[indices[orderedCount - 1]] = double.PositiveInfinity;

        for (var j = 1; j < orderedCount - 1; j++)
        {
            var prev = keys[indices[j - 1]];
            var next = keys[indices[j + 1]];
            distances[indices[j]] += ((next * scale) - (prev * scale)) / range;
        }
    }

    private readonly struct KeyIndexComparer(double[] keys) : IComparer<int>
    {
        public int Compare(int x, int y)
        {
            return ObjectiveValue.Compare(keys[x], keys[y], ObjectiveDirection.Minimize);
        }
    }
}
