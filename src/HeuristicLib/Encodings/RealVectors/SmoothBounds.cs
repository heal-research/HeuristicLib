namespace HEAL.HeuristicLib.Encodings.RealVectors;

/// <summary>
/// Maps every real vector into the bounds of a search space without a jump or a kink, so that a search over unbounded
/// vectors can optimize a bounded problem.
/// </summary>
/// <remarks>
/// This is the piecewise linear and quadratic transformation of pycma, <c>BoxConstraintsLinQuadTransformation</c>. It
/// changes nothing farther from a bound than a margin. From there it bends into a parabola that touches the bound one
/// margin outside the space, and then turns back, so it repeats beyond the bounds like a sine wave. An optimum on a
/// bound becomes an ordinary smooth optimum.
/// <para>
/// The margin is 5% of the distance between the bounds. In pycma it depends on the magnitude of the bound, which is not
/// invariant to the units or the origin of a variable. A variable with only one bound has no distance to use, and its
/// margin is the one of pycma.
/// </para>
/// </remarks>
internal sealed class SmoothBounds(BoundedRealVectorSearchSpace searchSpace)
{
    private const double MarginRatio = 0.05;

    public RealVector Map(RealVector point)
    {
        var mapped = new double[point.Count];
        for (var i = 0; i < mapped.Length; i++)
            mapped[i] = Map(point[i], searchSpace.GetMinimum(i), searchSpace.GetMaximum(i));
        return RealVector.FromOwnedArray(mapped);
    }

    /// <summary>Finds the point closest to a candidate that <see cref="Map(RealVector)"/> turns into it. A candidate outside the bounds is clamped first.</summary>
    public RealVector Invert(RealVector candidate)
    {
        var point = new double[candidate.Count];
        for (var i = 0; i < point.Length; i++)
            point[i] = Invert(candidate[i], searchSpace.GetMinimum(i), searchSpace.GetMaximum(i));
        return RealVector.FromOwnedArray(point);
    }

    /// <summary>
    /// Moves a point by whole periods of the mapping next to the bounds. This changes no candidate, but keeps the mean
    /// of a search from drifting to where double precision is coarse.
    /// </summary>
    public RealVector Recenter(RealVector point)
    {
        var recentered = new double[point.Count];
        for (var i = 0; i < recentered.Length; i++)
            recentered[i] = Recenter(point[i], searchSpace.GetMinimum(i), searchSpace.GetMaximum(i));
        return RealVector.FromOwnedArray(recentered);
    }

    private static double Recenter(double value, double minimum, double maximum)
    {
        var (lowerMargin, upperMargin) = GetMargins(minimum, maximum);
        var length = maximum - minimum + lowerMargin + upperMargin;
        if (!double.IsFinite(length))
            return value;
        if (length <= 0)
            return minimum;

        // The distance from the lower turning point. The space and its margins lie between 0 and the length.
        var start = minimum - lowerMargin;
        var distance = value - start;
        if (distance >= -length / 2 && distance <= 1.5 * length)
            return value;

        var remainder = Math.IEEERemainder(distance, 2 * length);
        return start + (remainder < -length / 2 ? remainder + (2 * length) : remainder);
    }

    private static double Map(double value, double minimum, double maximum)
    {
        var (lowerMargin, upperMargin) = GetMargins(minimum, maximum);
        if (value >= minimum + lowerMargin && value <= maximum - upperMargin)
            return value;

        // The distance from the turning point below the minimum, or above the maximum when only that bound exists.
        // With both bounds, the distance first folds into one pass from the lower to the upper turning point.
        double mapped;
        if (double.IsInfinity(minimum))
            mapped = maximum - Bend(Math.Abs(maximum + upperMargin - value), upperMargin);
        else if (double.IsInfinity(maximum))
            mapped = minimum + Bend(Math.Abs(value - (minimum - lowerMargin)), lowerMargin);
        else
        {
            var length = maximum - minimum + lowerMargin + upperMargin;
            var distance = Math.Abs(Math.IEEERemainder(value - (minimum - lowerMargin), 2 * length));
            mapped = distance <= length / 2
                ? minimum + Bend(distance, lowerMargin)
                : maximum - Bend(length - distance, upperMargin);
        }

        // Rounding may leave the bounds. A space without width has no margin either, and the comparison catches its NaN.
        return mapped >= minimum ? Math.Min(mapped, maximum) : minimum;
    }

    private static double Invert(double value, double minimum, double maximum)
    {
        var clamped = Math.Clamp(value, minimum, maximum);
        var (lowerMargin, upperMargin) = GetMargins(minimum, maximum);
        if (clamped < minimum + lowerMargin)
            return minimum - lowerMargin + (2 * lowerMargin * Math.Sqrt((clamped - minimum) / lowerMargin));
        if (clamped > maximum - upperMargin)
            return maximum + upperMargin - (2 * upperMargin * Math.Sqrt((maximum - clamped) / upperMargin));
        return clamped;
    }

    // Converts the distance from a turning point into the distance from its bound. Dividing first keeps the square in range.
    private static double Bend(double distance, double margin) =>
        distance < 2 * margin ? distance / margin * (distance / margin) / 4 * margin : distance - margin;

    private static (double Lower, double Upper) GetMargins(double minimum, double maximum)
    {
        var width = maximum - minimum;
        return double.IsFinite(width)
            ? (MarginRatio * width, MarginRatio * width)
            : (GetMargin(minimum), GetMargin(maximum));
    }

    // An infinite bound has no margin, and the mapping never reaches it.
    private static double GetMargin(double bound) => double.IsInfinity(bound) ? 0 : MarginRatio * Math.Max(Math.Abs(bound), 1);
}
