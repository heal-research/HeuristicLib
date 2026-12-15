using System.Numerics;

namespace HEAL.HeuristicLib.Objectives;

public static class HyperVolumeCalculator
{
    /// <summary>
    /// The Hypervolume-metric is defined as the Hypervolume enclosed between a given reference point,
    /// that is fixed for every evaluation function and the evaluated front.
    ///
    /// Example:
    /// r is the reference Point at (1|1) and every Point p is part of the evaluated front
    /// The filled Area labeled HV is the 2-dimensional Hypervolume enclosed by this front.
    ///
    /// (0|1)                (1|1)
    ///   +      +-------------r
    ///   |      |###### HV ###|
    ///   |      p------+######|
    ///   |             p+#####|
    ///   |              |#####|
    ///   |              p-+###|
    ///   |                p---+
    ///   |
    ///   +--------------------1
    /// (0|0)                (1|0)
    ///
    ///  Please note that in this example both dimensions are minimized. The reference Point need to be dominated by EVERY point in the evaluated front
    ///
    /// </summary>
    ///
    public static double Calculate(IEnumerable<ObjectiveVector> front, ObjectiveVector referencePoint, ObjectiveDirections maximization)
    {
        var dominatingVectors = front.Where(point => point.Dominates(referencePoint, maximization)).ToList();
        if (dominatingVectors.Count == 0)
            return 0;
        if (maximization.Directions.Length == 2)
            return Calculate2D(dominatingVectors, referencePoint, maximization.Directions[0]);

        if (!maximization.Directions.All(direction => direction == ObjectiveDirection.Minimize))
            throw new NotSupportedException("Hypervolume calculation for more than two dimensions is supported only with minimization problems.");

        return CalculateMultiDimensional(dominatingVectors, referencePoint);
    }

    private static double Calculate2D(List<ObjectiveVector> front, ObjectiveVector referencePoint, ObjectiveDirection direction)
    {
        front.Sort(new DimensionComparer(0, direction));
        double area = 0;
        for (var i = 0; i < front.Count; i++)
        {
            var next = i + 1 < front.Count ? front[i + 1] : referencePoint;
            area += Math.Abs(front[i][0] - next[0]) * Math.Abs(front[i][1] - referencePoint[1]);
        }

        return area;
    }

    private sealed class DimensionComparer(int dimension, ObjectiveDirection direction) : IComparer<ObjectiveVector>
    {
        public int Compare(ObjectiveVector? x, ObjectiveVector? y) => ObjectiveValue.Compare(x![dimension], y![dimension], direction);
    }

    private static double CalculateMultiDimensional(IEnumerable<ObjectiveVector> front, ObjectiveVector referencePoint)
    {
        if (referencePoint.Count < 3)
            throw new ArgumentException("ReferencePoint unfit for complex Hypervolume calculation");

        var objectives = referencePoint.Count;
        var last = objectives - 1;
        var points = front.OrderBy(point => point, new DimensionComparer(last, ObjectiveDirection.Minimize)).ToList();
        var lower = Enumerable.Repeat(double.PositiveInfinity, objectives).ToArray();
        foreach (var point in points)
        {
            for (var i = 0; i < objectives; i++)
            {
                if (point[i] < lower[i])
                    lower[i] = point[i];
            }
        }

        var upper = referencePoint.ToArray();
        var cover = referencePoint[last];
        if (double.IsNaN(cover))
            return 0;

        // The first point covering the whole base accounts for all volume above its level.
        double volume = 0;
        var limit = 0;
        while (limit < points.Count && !Covers(points[limit], lower, objectives))
            limit++;

        if (limit < points.Count)
        {
            cover = points[limit][last];
            volume += GetMeasure(lower, upper, objectives) * (referencePoint[last] - cover);
        }

        // Points on the cover level add no volume. Only the remaining levels need a sweep.
#pragma warning disable S1244
        for (var i = limit - 1; i >= 0; i--)
            if (points[i][last] == cover)
                limit--;
#pragma warning restore S1244

        var trellis = upper.ToArray();
        for (var i = 0; i < limit;)
        {
            var current = points[i][last];
            do
            {
                var point = points[i++];
                var dimension = GetPileDimension(point, lower, objectives);
                if (point[dimension] < trellis[dimension])
                    trellis[dimension] = point[dimension];
#pragma warning disable S1244
            } while (i < limit && points[i][last] == current);
#pragma warning restore S1244

            var next = i < limit ? points[i][last] : cover;
            volume += ComputeTrellis(lower, upper, trellis, objectives) * (next - current);
        }

        return volume;
    }

    private static double ComputeTrellis(double[] regionLow, double[] regionUp, double[] trellis, int objectives)
    {
        // Inclusion-exclusion over nonempty subsets of the base dimensions.
        uint subsetCount = 0;
        for (var i = 0; i < objectives - 1; i++)
            subsetCount += 1u << i;

        double result = 0;
        for (uint subset = 1; subset <= subsetCount; subset++)
        {
            double volume = 1;
            var bits = subset;
            for (var j = 0; j < objectives - 1; j++)
            {
                var lower = (bits & 1) != 0 ? trellis[j] : regionLow[j];
                volume *= regionUp[j] - lower;
                bits >>= 1;
            }

            if (BitOperations.PopCount(subset) % 2 == 0)
                result -= volume;
            else
                result += volume;
        }

        return result;
    }

    private static int GetPileDimension(ObjectiveVector point, double[] lower, int objectives)
    {
        var pile = objectives;
        for (var i = 0; i < objectives - 1; i++)
        {
            if (point[i] <= lower[i])
                continue;

            // Known defect: treating a point above multiple lower bounds as a pile in dimension 1 can overcount the volume.
            if (pile != objectives)
                return 1;
            pile = i;
        }

        return pile;
    }

    private static double GetMeasure(double[] regionLow, double[] regionUp, int objectives)
    {
        double volume = 1;
        for (var i = 0; i < objectives - 1; i++)
        {
            volume *= (regionUp[i] - regionLow[i]);
        }

        return volume;
    }

    private static bool Covers(ObjectiveVector v, double[] regionLow, int objectives)
    {
        for (var i = 0; i < objectives - 1; i++)
        {
            if (v[i] > regionLow[i])
                return false;
        }

        return true;
    }
}
