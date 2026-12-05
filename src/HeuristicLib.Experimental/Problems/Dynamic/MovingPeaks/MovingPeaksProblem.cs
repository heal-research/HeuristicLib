using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Problems.Dynamic;

/// <summary>
/// A dynamic landscape of cone-shaped peaks whose positions, heights and widths change from epoch to epoch. The
/// objective is the maximum over all peaks of the peak height minus the peak width times the Euclidean distance to the
/// peak center.
/// </summary>
/// <remarks>
/// The change model is the moving peaks benchmark of Branke (1999), Memory Enhanced Evolutionary Algorithms for
/// Changing Optimization Problems, Proceedings of the 1999 Congress on Evolutionary Computation: each change moves
/// every peak by a random vector of length <see cref="MovingPeaksParameters.ShiftSeverity"/> and adds the respective
/// severity times a standard normal value to its height and width. Shift vectors are uncorrelated between changes,
/// which is the benchmark with correlation zero. The cone-shaped peaks follow scenario 2 of Branke (2002), Evolutionary
/// Optimization in Dynamic Environments, Kluwer Academic Publishers. A position, height or width that leaves its range
/// is reflected at the bounds until it lies within them, so an overshoot of at most the range width is reflected once
/// at the violated bound.
/// </remarks>
public sealed class MovingPeaksProblem
    : DynamicProblem<MovingPeaksProblem, RealVector, BoundedRealVectorSearchSpace>
{
    private double[] peakHeights = null!;

    private double[][] peakPositions = null!;
    private double[] peakWidths = null!;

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
        peakPositions = new double[parameters.NumberOfPeaks][];
        peakHeights = new double[parameters.NumberOfPeaks];
        peakWidths = new double[parameters.NumberOfPeaks];
        for (var i = 0; i < parameters.NumberOfPeaks; i++)
        {
            var center = peaks[i].center;
            ArgumentOutOfRangeException.ThrowIfNotEqual(center.Length, parameters.Dimension);
            peakPositions[i] = center.ToArray();
            peakHeights[i] = peaks[i].height;
            peakWidths[i] = peaks[i].width;
        }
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
        ArgumentOutOfRangeException.ThrowIfNegative(p.HeightSeverity);
        ArgumentOutOfRangeException.ThrowIfNegative(p.WidthSeverity);
    }

    public IEnumerable<(double[] Center, double Height, double Width)> Peaks()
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
            var dir = RandomUnitVector(Parameters.Dimension);
            for (var d = 0; d < Parameters.Dimension; d++)
            {
                peakPositions[i][d] = ReflectIntoBounds(
                    peakPositions[i][d] + Parameters.ShiftSeverity * dir[d],
                    Parameters.LowerBound,
                    Parameters.UpperBound
                );
            }
        }

        // Change heights
        for (var i = 0; i < Parameters.NumberOfPeaks; i++)
        {
            var delta = EnvironmentRandom.NextNormal(sigma: Parameters.HeightSeverity);
            peakHeights[i] = ReflectIntoBounds(peakHeights[i] + delta, Parameters.MinHeight, Parameters.MaxHeight);
        }

        // Change widths
        for (var i = 0; i < Parameters.NumberOfPeaks; i++)
        {
            var delta = EnvironmentRandom.NextNormal(sigma: Parameters.WidthSeverity);
            peakWidths[i] = ReflectIntoBounds(peakWidths[i] + delta, Parameters.MinWidth, Parameters.MaxWidth);
        }
    }

    private void InitializePeaks()
    {
        peakPositions = new double[Parameters.NumberOfPeaks][];
        peakHeights = new double[Parameters.NumberOfPeaks];
        peakWidths = new double[Parameters.NumberOfPeaks];

        for (var i = 0; i < Parameters.NumberOfPeaks; i++)
        {
            peakPositions[i] = new double[Parameters.Dimension];
            for (var d = 0; d < Parameters.Dimension; d++)
            {
                peakPositions[i][d] = EnvironmentRandom.NextDouble(Parameters.LowerBound, Parameters.UpperBound);
            }

            peakHeights[i] = EnvironmentRandom.NextDouble(Parameters.MinHeight, Parameters.MaxHeight);
            peakWidths[i] = EnvironmentRandom.NextDouble(Parameters.MinWidth, Parameters.MaxWidth);
        }
    }

    private static double EuclideanDistance(RealVector x, double[] p)
    {
        var sumSq = 0.0;
        for (var d = 0; d < p.Length; d++)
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
    // reflection at the violated bound. A range of zero width yields its bound, and an infinite overshoot the bound it
    // passes.
    private static double ReflectIntoBounds(double x, double lo, double hi)
    {
        if (x >= lo && x <= hi)
        {
            return x;
        }

        var width = hi - lo;
        if (!(width > 0))
        {
            return lo;
        }

        var offset = x - lo;
        if (double.IsInfinity(offset))
        {
            return offset > 0 ? hi : lo;
        }

        var folds = Math.Floor(offset / width);
        if (!double.IsFinite(folds))
        {
            return Math.Clamp(x, lo, hi);
        }

        var remainder = offset - folds * width;
        var reflected = folds % 2 == 0 ? lo + remainder : hi - remainder;

        return Math.Clamp(reflected, lo, hi);
    }
}
