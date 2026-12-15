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
    ///
    public static double Calculate(IEnumerable<ObjectiveVector> front, ObjectiveVector referencePoint, ObjectiveDirections maximization)
    {
        var points = front.Where(point => point.Dominates(referencePoint, maximization)).ToList();
        if (points.Count == 0)
            return 0;
        if (maximization.Directions.Length == 2)
            return Calculate2D(points, referencePoint, maximization.Directions[0]);

        if (!maximization.Directions.All(direction => direction == ObjectiveDirection.Minimize))
            throw new NotSupportedException("Hypervolume calculation for more than two dimensions is supported only with minimization problems.");
        if (referencePoint.Count < 3)
            throw new ArgumentException("ReferencePoint unfit for complex Hypervolume calculation");

        return CalculateSlices(points, referencePoint, referencePoint.Count);
    }

    private static double Calculate2D(List<ObjectiveVector> points, ObjectiveVector reference, ObjectiveDirection direction)
    {
        points.Sort(new DimensionComparer(0, direction));
        double area = 0;
        double height = 0;
        for (var i = 0; i < points.Count; i++)
        {
            // All rectangles seen so far reach the reference. The tallest determines the covered height.
            var point = points[i];
            if (!point[1].Equals(reference[1]))
                height = Math.Max(height, Math.Abs(point[1] - reference[1]));
            var next = i + 1 < points.Count ? points[i + 1] : reference;
            if (height > 0 && !point[0].Equals(next[0]))
                area += Math.Abs(point[0] - next[0]) * height;
        }

        return area;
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
            {
                if (points[0][i].Equals(reference[i]))
                    return 0;
                measure *= reference[i] - points[0][i];
            }
            return measure;
        }

        if (dimensions == 2)
            return Calculate2D(points, reference, ObjectiveDirection.Minimize);

        // Between consecutive levels the same boxes cover the slice. Project them onto the remaining axes.
        var axis = dimensions - 1;
        points.Sort(new DimensionComparer(axis, ObjectiveDirection.Minimize));
        var active = new List<ObjectiveVector>();
        double volume = 0;
        for (var i = 0; i < points.Count; i++)
        {
            var point = points[i];
            if (point[axis] >= reference[axis])
                break;

            AddProjection(active, point, axis);
            var next = i + 1 < points.Count ? points[i + 1][axis] : reference[axis];
            if (next > point[axis])
            {
                var area = CalculateSlices(active, reference, axis);
                if (area > 0)
                    volume += area * (next - point[axis]);
            }
        }

        return volume;
    }

    private static void AddProjection(List<ObjectiveVector> active, ObjectiveVector point, int dimensions)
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
                return;
            if (contains)
                active.RemoveAt(i);
        }

        active.Add(point);
    }
}
