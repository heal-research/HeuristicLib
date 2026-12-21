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
    ///  Please note that in this example both dimensions are minimized. Only points dominating the reference point contribute.
    ///
    /// </summary>
    /// <remarks>Exact hypervolume can become expensive as the front and objective count grow.</remarks>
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

        return CalculateBoxes(points, referencePoint);
    }

    private static bool HasZeroWidth(ObjectiveVector point, ObjectiveVector reference)
    {
        for (var i = 0; i < point.Count; i++)
#pragma warning disable S1244 // exact comparison is the intended semantics here
            if (point[i].Equals(reference[i]))
#pragma warning restore S1244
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
#pragma warning disable S1244 // exact comparison is the intended semantics here
            if (!start.Equals(point[0]))
#pragma warning restore S1244
                area += Math.Abs(start - point[0]) * height;
            start = point[0];
            height = nextHeight;
        }

        area += Math.Abs(start - reference[0]) * height;
        return double.IsFinite(area) ? area : CalculateExactArea(points, reference);
    }

    private static double CalculateExactArea(List<ObjectiveVector> points, ObjectiveVector reference)
    {
        // A strip can span more than double.MaxValue even when its area is finite.
        // The sweep already sorted the rectangles from widest to narrowest.
        var x = EpsilonUnits(reference[0]);
        var y = EpsilonUnits(reference[1]);
        var height = BigInteger.Zero;
        var area = BigInteger.Zero;
        foreach (var point in points)
        {
            var nextHeight = BigInteger.Abs(y - EpsilonUnits(point[1]));
            if (nextHeight <= height)
                continue;
            area += BigInteger.Abs(x - EpsilonUnits(point[0])) * (nextHeight - height);
            height = nextHeight;
        }

        return ToDouble(area, -2 * 1074);
    }

    private sealed class DimensionComparer(int dimension, ObjectiveDirection direction) : IComparer<ObjectiveVector>
    {
        public int Compare(ObjectiveVector? x, ObjectiveVector? y) => ObjectiveValue.Compare(x![dimension], y![dimension], direction);
    }

    private static double CalculateBoxes(List<ObjectiveVector> points, ObjectiveVector reference)
    {
        var boxes = new List<double[]>(points.Count);
        for (var i = 0; i < points.Count; i++)
            boxes.Add(new double[reference.Count]);

        // Bound partial products too. A tiny width can cancel a huge one in the
        // final volume even though multiplying the other axes first overflows.
        var lower = 0;
        var upper = 0;
        for (var axis = 0; axis < reference.Count; axis++)
        {
            double minimum = 1;
            double maximum = 1;
            for (var i = 0; i < points.Count; i++)
            {
                var width = reference[axis] - points[i][axis];
                boxes[i][axis] = width;
                minimum = Math.Min(minimum, width);
                maximum = Math.Max(maximum, width);
            }

            if (double.IsInfinity(maximum))
                return CalculateExactBoxes(points, reference);
            lower += Math.ILogB(minimum);
            upper += Math.ILogB(maximum) + 1;
            if (lower < -1022 || upper >= 1024)
                return CalculateExactBoxes(points, reference);
        }

        return UnionVolume(boxes);
    }

    private static double CalculateExactBoxes(List<ObjectiveVector> points, ObjectiveVector reference)
    {
        // Every finite double is an integer multiple of double.Epsilon. Remove
        // common powers of two per axis to keep the integer products small.
        var boxes = new List<BigInteger[]>(points.Count);
        for (var i = 0; i < points.Count; i++)
            boxes.Add(new BigInteger[reference.Count]);

        long exponent = 0;
        for (var axis = 0; axis < reference.Count; axis++)
        {
            var origin = EpsilonUnits(reference[axis]);
            var shift = int.MaxValue;
            for (var i = 0; i < points.Count; i++)
            {
                var width = origin - EpsilonUnits(points[i][axis]);
                boxes[i][axis] = width;
                shift = Math.Min(shift, (int)BigInteger.TrailingZeroCount(width));
            }

            foreach (var box in boxes)
                box[axis] >>= shift;
            exponent += shift - 1074;
        }

        return ToDouble(UnionVolume(boxes), exponent);
    }

    private static BigInteger EpsilonUnits(double value)
    {
        if (value.Equals(0.0))
            return BigInteger.Zero;
        var exponent = Math.Max(-1074, Math.ILogB(value) - 52);
        return new BigInteger(Math.ScaleB(value, -exponent)) << (exponent + 1074);
    }

    private static double ToDouble(BigInteger volume, long exponent)
    {
        var leadingExponent = volume.GetBitLength() - 1 + exponent;
        if (volume.IsZero || leadingExponent < -1075)
            return 0;
        if (leadingExponent > 1023)
            return double.PositiveInfinity;

        // Round once to the nearest representable value, including subnormals.
        var shift = checked((int)Math.Max(volume.GetBitLength() - 53, -1074 - exponent));
        if (shift <= 0)
            return Math.ScaleB((double)volume, (int)exponent);

        var significand = volume >> shift;
        var remainder = volume - (significand << shift);
        var half = BigInteger.One << (shift - 1);
        if (remainder > half || (remainder == half && !significand.IsEven))
            significand++;
        return Math.ScaleB((double)significand, (int)(exponent + shift));
    }

    private static T UnionVolume<T>(List<T[]> boxes) where T : INumber<T>
    {
        if (boxes.Count == 0)
            return T.Zero;
        if (boxes.Count == 1)
            return BoxVolume(boxes[0]);

        var axis = boxes[0].Length - 1;
        boxes.Sort((a, b) => b[axis].CompareTo(a[axis]));
        if (axis == 2)
            return Sweep3D(boxes);

        // WFG algorithm based on While, Bradstreet and Barone (2012),
        // "A Fast Way of Calculating Exact Hypervolumes."
        // https://doi.org/10.1109/TEVC.2010.2077298
        //
        // Earlier boxes reach at least as far on this axis, so all intersections
        // with this box have its full height.
        // Subtract their projected union to count only the new volume.
        var volume = T.Zero;
        var active = new List<T[]>();
        var overlaps = new List<T[]>();
        var intersection = new T[axis];
        foreach (var box in boxes)
        {
            overlaps.Clear();
            foreach (var previous in active)
            {
                for (var j = 0; j < axis; j++)
                    intersection[j] = T.Min(previous[j], box[j]);
                if (AddProjection(overlaps, intersection, axis))
                    intersection = new T[axis];
            }

            if (AddProjection(active, box, axis))
                volume += T.Max(T.Zero, BoxVolume(box) - box[axis] * UnionVolume(overlaps));
        }

        return volume;
    }

    private static T BoxVolume<T>(T[] box) where T : INumber<T>
    {
        var product = T.One;
        foreach (var width in box)
            product *= width;
        return product;
    }

    private static T Sweep3D<T>(List<T[]> boxes) where T : INumber<T>
    {
        // Inspired by Fonseca, Paquete and López-Ibáñez (2006),
        // "An Improved Dimension-Sweep Algorithm for the Hypervolume Indicator."
        // https://lopez-ibanez.eu/doc/FonPaqLop06-hypervolume.pdf
        //
        // The skyline has increasing widths and decreasing heights. Each new
        // rectangle contributes its uncovered area through the full depth of its box.
        var byWidth = Comparer<T[]>.Create((a, b) => a[0].CompareTo(b[0]));
        var skyline = new List<T[]>();
        var volume = T.Zero;
        foreach (var box in boxes)
        {
            var index = skyline.BinarySearch(box, byWidth);
            var equalWidth = index >= 0;
            if (index < 0)
                index = ~index;

            var height = index < skyline.Count ? skyline[index][1] : T.Zero;
            if (height >= box[1])
                continue;

            var right = box[0];
            var end = index;
            if (equalWidth)
                end++;

            var area = T.Zero;
            while (index > 0 && skyline[index - 1][1] <= box[1])
            {
                var covered = skyline[--index];
                area += (right - covered[0]) * (box[1] - height);
                right = covered[0];
                height = covered[1];
            }

            var left = index > 0 ? skyline[index - 1][0] : T.Zero;
            area += (right - left) * (box[1] - height);
            volume += area * box[2];
            skyline.RemoveRange(index, end - index);
            skyline.Insert(index, box);
        }

        return volume;
    }

    private static bool AddProjection<T>(List<T[]> active, T[] point, int dimensions) where T : INumber<T>
    {
        // Contained projections cannot change the union or any later intersection with it.
        for (var i = active.Count - 1; i >= 0; i--)
        {
            var existing = active[i];
            var contains = true;
            var contained = true;
            for (var j = 0; j < dimensions; j++)
            {
                contains &= point[j] >= existing[j];
                contained &= point[j] <= existing[j];
                if (!contains && !contained)
                    break;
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
