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
    ///  Please note that in this example both dimensions are minimized. Only points dominating the reference point contribute.
    ///
    /// </summary>
    /// <exception cref="ArgumentException">A coordinate of the reference point is NaN.</exception>
    public static double Calculate(IEnumerable<ObjectiveVector> front, ObjectiveVector referencePoint, ObjectiveDirections maximization)
    {
        if (referencePoint.Any(double.IsNaN))
            throw new ArgumentException("Reference coordinates must not be NaN.", nameof(referencePoint));

        var points = front.Where(point => point.Dominates(referencePoint, maximization)).ToList();
        if (points.Count == 0)
            return 0;
        if (referencePoint.Count != 2 && !maximization.Directions.All(direction => direction == ObjectiveDirection.Minimize))
            throw new NotSupportedException("Hypervolume calculation for more than two dimensions is supported only with minimization problems.");
        if (referencePoint.Count < 2)
            throw new ArgumentException("ReferencePoint unfit for complex Hypervolume calculation");

        // Discard flat boxes first. An unbounded box with positive thickness on every axis
        // has infinite volume even if multiplying its finite widths would underflow.
        points.RemoveAll(point => HasZeroWidth(point, referencePoint));
        if (points.Count == 0)
            return 0;
        if (referencePoint.Any(double.IsInfinity) || points.Any(point => point.Any(double.IsInfinity)))
            return double.PositiveInfinity;
        if (referencePoint.Count == 2)
            return Calculate2D(points, referencePoint, maximization.Directions[0]);

        return CalculateSlices(points, referencePoint, referencePoint.Count);
    }

    private static bool HasZeroWidth(ObjectiveVector point, ObjectiveVector reference)
    {
        for (var i = 0; i < point.Count; i++)
            if (point[i].Equals(reference[i]))
                return true;
        return false;
    }

    private static double Calculate2D(List<ObjectiveVector> points, ObjectiveVector reference, ObjectiveDirection direction)
    {
        points.Sort(new DimensionComparer(0, direction));
        double area = 0;
        var start = points[0][0];
        var height = Math.Abs(points[0][1] - reference[1]);
        for (var i = 1; i < points.Count; i++)
        {
            var point = points[i];
            var nextHeight = Math.Abs(point[1] - reference[1]);
            if (nextHeight <= height)
                continue;
            if (!start.Equals(point[0]))
                area += Math.Abs(start - point[0]) * height;
            start = point[0];
            height = nextHeight;
        }

        return area + Math.Abs(start - reference[0]) * height;
    }

    private sealed class DimensionComparer(int dimension, ObjectiveDirection direction) : IComparer<ObjectiveVector>
    {
        public int Compare(ObjectiveVector? x, ObjectiveVector? y) => ObjectiveValue.Compare(x![dimension], y![dimension], direction);
    }

    private static double CalculateSlices(List<ObjectiveVector> points, ObjectiveVector reference, int dimensions)
    {
        if (points.Count == 1)
        {
            double measure = 1;
            for (var i = 0; i < dimensions; i++)
                measure *= reference[i] - points[0][i];
            return measure;
        }

        if (dimensions == 2)
            return Calculate2D(points, reference, ObjectiveDirection.Minimize);

        // Between consecutive levels the same boxes cover the slice. Project them onto the remaining axes.
        var axis = dimensions - 1;
        points.Sort(new DimensionComparer(axis, ObjectiveDirection.Minimize));
        var active = new List<ObjectiveVector>();
        double volume = 0;
        var start = points[0][axis];
        double area = 0;
        var changed = false;
        for (var i = 0; i < points.Count; i++)
        {
            var point = points[i];
            changed |= AddProjection(active, point, axis);
            if (!changed || (i + 1 < points.Count && points[i + 1][axis].Equals(point[axis])))
                continue;

            if (area > 0)
                volume += area * (point[axis] - start);
            start = point[axis];
            area = CalculateSlices(active, reference, axis);
            changed = false;
        }

        return volume + area * (reference[axis] - start);
    }

    private static bool AddProjection(List<ObjectiveVector> active, ObjectiveVector point, int dimensions)
    {
        // A projected box contained in another can never contribute to a later slice.
        for (var i = active.Count - 1; i >= 0; i--)
        {
            var existing = active[i];
            var contains = true;
            var contained = true;
            for (var j = 0; j < dimensions; j++)
            {
                contains &= point[j] <= existing[j];
                contained &= point[j] >= existing[j];
            }

            if (contained)
                return false;
            if (contains)
                active.RemoveAt(i);
        }

        active.Add(point);
        return true;
    }
}
