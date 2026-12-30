using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.RealVectors;

namespace HEAL.HeuristicLib.DynamicProblems;

/// <summary>
/// A dynamic landscape of cone-shaped peaks whose positions, heights and widths change from epoch to epoch. The
/// objective is the maximum over all peaks of the peak height minus the peak width times the Euclidean distance to the
/// peak center.
/// </summary>
/// <remarks>
/// The change model is the moving peaks benchmark of Branke (1999), Memory Enhanced Evolutionary Algorithms for
/// Changing Optimization Problems, Proceedings of the 1999 Congress on Evolutionary Computation: each change moves
/// every peak by a shift of length <see cref="MovingPeaksParameters.ShiftSeverity"/> and adds the respective severity
/// times a standard normal value to its height and width, so a negative height or width severity mirrors the change.
/// The shift is (1 - λ) r + λ v rescaled to the shift severity, where r is a random vector of that length, v the
/// previous shift of the peak and λ the <see cref="MovingPeaksParameters.Correlation"/>. The cone-shaped peaks follow
/// scenario 2 of Branke (2002), Evolutionary Optimization in Dynamic Environments, Kluwer Academic Publishers. A
/// position, height or width that leaves its range is reflected at the bounds until it lies within them, so an
/// overshoot of at most the range width is reflected once at the violated bound. A shift component whose position is
/// reflected an odd number of times is negated in the previous shift, as in Branke's implementation. With a correlation
/// above zero, every peak starts with a random previous shift.
/// </remarks>
public sealed class MovingPeaksProblem
    : DynamicProblem<MovingPeaksProblem, RealVector, BoundedRealVectorSearchSpace>
{
    private double[] peakHeights = null!;

    // An update replaces a center rather than changing it, so a center handed out keeps its position.
    private RealVector[] peakPositions = null!;
    private double[] peakWidths = null!;
    private double[][] previousShifts = null!;

    public MovingPeaksProblem(MovingPeaksParameters parameters,
                              IRandomNumberGenerator environmentRandom,
                              IEpochSchedule? epochSchedule = null,
                              UpdatePolicy updatePolicy = UpdatePolicy.AfterEachEvaluation)
        : base(SingleObjective.Maximize, new BoundedRealVectorSearchSpace(
            parameters.Dimension,
            parameters.LowerBound,
            parameters.UpperBound
        ), environmentRandom, epochSchedule ?? new EvaluationCountSchedule(int.MaxValue), updatePolicy)
    {
        Validate(parameters);
        Parameters = parameters;
        InitializePeaks();
    }

    public MovingPeaksProblem(MovingPeaksParameters parameters,
                              IRandomNumberGenerator environmentRandom,
                              (double[] center, double height, double width)[] peaks,
                              IEpochSchedule? epochSchedule = null,
                              UpdatePolicy updatePolicy = UpdatePolicy.AfterEachEvaluation)
        : base(SingleObjective.Maximize, new BoundedRealVectorSearchSpace(
            parameters.Dimension,
            parameters.LowerBound,
            parameters.UpperBound
        ), environmentRandom, epochSchedule ?? new EvaluationCountSchedule(int.MaxValue), updatePolicy)
    {
        Validate(parameters);
        Parameters = parameters;
        ArgumentOutOfRangeException.ThrowIfNotEqual(peaks.Length, parameters.NumberOfPeaks);
        peakPositions = new RealVector[parameters.NumberOfPeaks];
        peakHeights = new double[parameters.NumberOfPeaks];
        peakWidths = new double[parameters.NumberOfPeaks];
        for (var i = 0; i < parameters.NumberOfPeaks; i++)
        {
            var center = peaks[i].center;
            ArgumentOutOfRangeException.ThrowIfNotEqual(center.Length, parameters.Dimension);
            peakPositions[i] = RealVector.Create(center);
            peakHeights[i] = peaks[i].height;
            peakWidths[i] = peaks[i].width;
        }

        InitializePreviousShifts();
    }

    public MovingPeaksParameters Parameters { get; }

    private static void Validate(MovingPeaksParameters p)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(p.Dimension);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(p.NumberOfPeaks);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(p.LowerBound, p.UpperBound);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(p.MinHeight, p.MaxHeight);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(p.MinWidth, p.MaxWidth);
        ArgumentOutOfRangeException.ThrowIfNegative(p.ShiftSeverity);
        ArgumentOutOfRangeException.ThrowIfEqual(p.ShiftSeverity, double.NaN);
        ArgumentOutOfRangeException.ThrowIfEqual(p.HeightSeverity, double.NaN);
        ArgumentOutOfRangeException.ThrowIfEqual(p.WidthSeverity, double.NaN);
        ArgumentOutOfRangeException.ThrowIfLessThan(p.Correlation, 0.0);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(p.Correlation, 1.0);
        if (p.InitialHeight is double initialHeight)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(initialHeight, p.MinHeight);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(initialHeight, p.MaxHeight);
        }
    }

    /// <summary>
    /// The peaks of the environment in effect while the sequence is enumerated. An update gives each peak a new center,
    /// so a center that was read keeps the position it had.
    /// </summary>
    public IEnumerable<(RealVector Center, double Height, double Width)> Peaks()
    {
        for (var i = 0; i < Parameters.NumberOfPeaks; i++)
        {
            yield return (peakPositions[i], peakHeights[i], peakWidths[i]);
        }
    }

    protected override ObjectiveVector Evaluate(RealVector solution, IRandomNumberGenerator random, int epoch)
    {
        var best = double.NegativeInfinity;

        for (var i = 0; i < Parameters.NumberOfPeaks; i++)
        {
            var dist = EuclideanDistance(solution, peakPositions[i]);
            var value = peakHeights[i] - peakWidths[i] * dist;
            if (value > best)
            {
                best = value;
            }
        }

        return best;
    }

    protected override void Update()
    {
        // Move peaks
        for (var i = 0; i < Parameters.NumberOfPeaks; i++)
        {
            var shift = CorrelatedShift(previousShifts[i]);
            var center = peakPositions[i];
            var moved = new double[Parameters.Dimension];
            for (var d = 0; d < Parameters.Dimension; d++)
            {
                var (position, mirrored) = ReflectIntoBounds(
                    center[d] + shift[d],
                    Parameters.LowerBound,
                    Parameters.UpperBound
                );
                moved[d] = position;
                previousShifts[i][d] = mirrored ? -shift[d] : shift[d];
            }

            peakPositions[i] = RealVector.FromOwnedArray(moved);
        }

        // Change heights
        for (var i = 0; i < Parameters.NumberOfPeaks; i++)
        {
            var delta = EnvironmentRandom.NextNormal(sigma: Parameters.HeightSeverity);
            peakHeights[i] = ReflectIntoBounds(peakHeights[i] + delta, Parameters.MinHeight, Parameters.MaxHeight).Value;
        }

        // Change widths
        for (var i = 0; i < Parameters.NumberOfPeaks; i++)
        {
            var delta = EnvironmentRandom.NextNormal(sigma: Parameters.WidthSeverity);
            peakWidths[i] = ReflectIntoBounds(peakWidths[i] + delta, Parameters.MinWidth, Parameters.MaxWidth).Value;
        }
    }

    private void InitializePeaks()
    {
        peakPositions = new RealVector[Parameters.NumberOfPeaks];
        peakHeights = new double[Parameters.NumberOfPeaks];
        peakWidths = new double[Parameters.NumberOfPeaks];

        for (var i = 0; i < Parameters.NumberOfPeaks; i++)
        {
            var center = new double[Parameters.Dimension];
            for (var d = 0; d < Parameters.Dimension; d++)
            {
                center[d] = EnvironmentRandom.NextDouble(Parameters.LowerBound, Parameters.UpperBound);
            }

            peakPositions[i] = RealVector.FromOwnedArray(center);

            peakHeights[i] = Parameters.InitialHeight ?? EnvironmentRandom.NextDouble(Parameters.MinHeight, Parameters.MaxHeight);
            peakWidths[i] = EnvironmentRandom.NextDouble(Parameters.MinWidth, Parameters.MaxWidth);
        }

        InitializePreviousShifts();
    }

    // Without correlation the previous shift has no effect, so it stays zero and draws nothing.
    private void InitializePreviousShifts()
    {
        previousShifts = new double[Parameters.NumberOfPeaks][];
        for (var i = 0; i < Parameters.NumberOfPeaks; i++)
        {
            previousShifts[i] = Parameters.Correlation > 0.0
                ? RandomUnitVector(Parameters.Dimension).Select(x => x * Parameters.ShiftSeverity).ToArray()
                : new double[Parameters.Dimension];
        }
    }

    // (1 - λ) r + λ v rescaled to the shift severity, with r a random vector of that length and v the previous shift; a
    // combination of length zero gives no shift.
    private double[] CorrelatedShift(double[] previousShift)
    {
        var lambda = Parameters.Correlation;
        var direction = RandomUnitVector(Parameters.Dimension);
        var shift = new double[Parameters.Dimension];
        var lengthSq = 0.0;
        for (var d = 0; d < shift.Length; d++)
        {
            shift[d] = (1.0 - lambda) * Parameters.ShiftSeverity * direction[d] + lambda * previousShift[d];
            lengthSq += shift[d] * shift[d];
        }

        if (!(lengthSq > 0.0))
        {
            return new double[Parameters.Dimension];
        }

        var scale = Parameters.ShiftSeverity / Math.Sqrt(lengthSq);
        for (var d = 0; d < shift.Length; d++)
        {
            shift[d] *= scale;
        }

        return shift;
    }

    private static double EuclideanDistance(RealVector x, RealVector p)
    {
        var sumSq = 0.0;
        for (var d = 0; d < p.Count; d++)
        {
            var diff = x[d] - p[d];
            sumSq += diff * diff;
        }

        return Math.Sqrt(sumSq);
    }

    private double[] RandomUnitVector(int dim)
    {
        var v = new double[dim];
        var normSq = 0.0;
        for (var i = 0; i < dim; i++)
        {
            var a = EnvironmentRandom.NextDouble(-1.0, 1.0);
            v[i] = a;
            normSq += a * a;
        }

        var norm = Math.Sqrt(normSq);
        if (norm.IsAlmost(0.0, 1e-100))
        {
            v[0] = 1;

            return v;
        }

        for (var i = 0; i < dim; i++)
        {
            v[i] /= norm;
        }

        return v;
    }

    // Reflects x at the bounds until it lies within them; for an overshoot of at most the range width this is one
    // reflection at the violated bound. Mirrored tells whether x was reflected an odd number of times, which reverses
    // its direction of motion. A range of zero width yields its bound, and an infinite overshoot the bound it passes.
    private static (double Value, bool Mirrored) ReflectIntoBounds(double x, double lo, double hi)
    {
        if (x >= lo && x <= hi)
        {
            return (x, false);
        }

        var width = hi - lo;
        if (!(width > 0))
        {
            return (lo, false);
        }

        var offset = x - lo;
        if (double.IsInfinity(offset))
        {
            return (offset > 0 ? hi : lo, true);
        }

        var folds = Math.Floor(offset / width);
        if (!double.IsFinite(folds))
        {
            return (Math.Clamp(x, lo, hi), true);
        }

        var remainder = offset - folds * width;
        var mirrored = folds % 2 != 0;
        var reflected = mirrored ? hi - remainder : lo + remainder;

        return (Math.Clamp(reflected, lo, hi), mirrored);
    }
}
