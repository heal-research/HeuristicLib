using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Algorithms;

/// <summary>
/// The update equations of the (μ/μ_W, λ)-CMA-ES with the default parameters of Hansen (2016), The CMA Evolution
/// Strategy: A Tutorial, arXiv:1604.00772, Table 1 and Figure 6. Equation numbers refer to it.
/// </summary>
/// <remarks>
/// A sample is y = C^½ z with the symmetric root of C, not y = B D z with its eigenvectors B. Both have the same
/// distribution, but the symmetric root does not depend on the order and signs an eigendecomposition happens to
/// return. It also gives C^-½ y = z, so the updates need no inverse of C.
/// </remarks>
internal sealed class CovarianceMatrixAdaptation
{
    private const double MaximumConditionNumber = 1e14;
    private const double MaximumSpread = 1e4;
    private const double MinimumSpread = 1e-12;

    private readonly int dimension;
    private readonly int parents;
    private readonly double expectedPathLength;

    public ImmutableArray<double> Weights { get; }
    public double EffectiveParents { get; }
    public double StepSizePathRate { get; }
    public double StepSizeDamping { get; }
    public double CovariancePathRate { get; }
    public double RankOneRate { get; }
    public double RankMuRate { get; }

    /// <summary>The number of generations with an equally good best candidate after which a search ends.</summary>
    public int MaximumGenerationsWithEqualBest { get; }

    public CovarianceMatrixAdaptation(int dimension, int populationSize)
    {
        this.dimension = dimension;
        parents = populationSize / 2;
        double n = dimension;

        // Equation 49. The weights of the better half are positive, those of the worse half negative or zero.
        var weights = new double[populationSize];
        for (var i = 0; i < populationSize; i++)
            weights[i] = Math.Log((populationSize + 1) / 2.0) - Math.Log(i + 1);

        var (positiveSum, effectiveParents) = Summarize(weights.AsSpan(0, parents));
        var (negativeSum, effectiveNegative) = Summarize(weights.AsSpan(parents));
        EffectiveParents = effectiveParents;

        // Equations 55 to 58.
        StepSizePathRate = (effectiveParents + 2) / (n + effectiveParents + 5);
        StepSizeDamping = 1 + (2 * Math.Max(0, Math.Sqrt((effectiveParents - 1) / (n + 1)) - 1)) + StepSizePathRate;
        CovariancePathRate = (4 + (effectiveParents / n)) / (n + 4 + (2 * effectiveParents / n));
        RankOneRate = 2 / (((n + 1.3) * (n + 1.3)) + effectiveParents);
        RankMuRate = Math.Min(1 - RankOneRate, 2 * (0.25 + effectiveParents + (1 / effectiveParents) - 2) / (((n + 2) * (n + 2)) + effectiveParents));

        // Equations 50 to 53. The last bound keeps C positive definite, and rounding must not turn it negative.
        var negativeScale = Math.Min(
            Math.Min(1 + (RankOneRate / RankMuRate), 1 + (2 * effectiveNegative / (effectiveParents + 2))),
            Math.Max(0, (1 - RankOneRate - RankMuRate) / (n * RankMuRate)));
        for (var i = 0; i < populationSize; i++)
            weights[i] *= i < parents ? 1 / positiveSum : negativeScale / Math.Abs(negativeSum);

        Weights = ImmutableArray.Create(weights);
        expectedPathLength = Math.Sqrt(n) * (1 - (1 / (4 * n)) + (1 / (21 * n * n)));
        MaximumGenerationsWithEqualBest = 10 + (int)Math.Ceiling(30 * n / populationSize);
    }

    /// <summary>The distribution a search starts from.</summary>
    public static CMADistribution CreateInitial(RealVector mean, RealVector scales)
    {
        var n = mean.Count;
        return new()
        {
            Mean = mean,
            Scales = scales,
            Covariance = RealMatrix.Identity(n),
            StepSizePath = RealVector.Repeat(0, n),
            CovariancePath = RealVector.Repeat(0, n)
        };
    }

    /// <summary>Decomposes the covariance matrix, or returns null when the distribution cannot be sampled or the matrix is worse conditioned than 1e14.</summary>
    public static Eigensystem? Decompose(CMADistribution distribution)
    {
        if (distribution is not { StepSize: > 0 and < double.PositiveInfinity, Generation: >= 0 })
            return null;
        if (!((RealVector[])[distribution.Mean, distribution.Scales, distribution.StepSizePath, distribution.CovariancePath]).All(vector => vector.All(double.IsFinite)))
            return null;

        // A matrix that is not finite has eigenvalues of NaN, which fail the comparisons too.
        var (eigenvalues, eigenvectors) = distribution.Covariance.DecomposeSymmetric();
        return eigenvalues[0] > 0 && eigenvalues[^1] <= MaximumConditionNumber * eigenvalues[0]
            ? new(distribution, eigenvectors, new(eigenvalues.Select(Math.Sqrt)))
            : null;
    }

    /// <summary>Draws one sample. Equations 38 to 40.</summary>
    public static Sample Draw(Eigensystem eigensystem, IRandomNumberGenerator random)
    {
        var distribution = eigensystem.Distribution;
        var z = RealVector.FromOwnedArray(random.NextNormals(distribution.Mean.Count));
        var y = eigensystem.Axes * (eigensystem.Lengths * (eigensystem.TransposedAxes * z));
        return new(z, y, distribution.Mean + (distribution.StepSize * distribution.Scales * y));
    }

    /// <summary>Learns from the samples of one generation, ordered from best to worst. Equations 41 to 47.</summary>
    public CMADistribution Update(CMADistribution distribution, IReadOnlyList<Sample> ranked, CancellationToken cancellationToken)
    {
        var generation = distribution.Generation + 1;
        var meanStep = new double[dimension];
        var isotropicMeanStep = new double[dimension];
        for (var k = 0; k < parents; k++)
        {
            for (var i = 0; i < dimension; i++)
            {
                meanStep[i] += Weights[k] * ranked[k].Y[i];
                isotropicMeanStep[i] += Weights[k] * ranked[k].Z[i];
            }
        }

        var stepSizePath = UpdatePath(distribution.StepSizePath, StepSizePathRate, isotropicMeanStep);
        var pathLength = stepSizePath.Norm();

        // Stalls the covariance path while the step size path is long, as happens when the initial step size is too small.
        var isStalled = pathLength / Math.Sqrt(1 - Math.Pow(1 - StepSizePathRate, 2.0 * generation)) >= (1.4 + (2.0 / (dimension + 1))) * expectedPathLength;
        var covariancePath = UpdatePath(distribution.CovariancePath, CovariancePathRate, isStalled ? new double[dimension] : meanStep);

        var mean = new double[dimension];
        for (var i = 0; i < dimension; i++)
            mean[i] = distribution.Mean[i] + (distribution.StepSize * distribution.Scales[i] * meanStep[i]);

        return distribution with
        {
            Mean = RealVector.FromOwnedArray(mean),
            StepSize = distribution.StepSize * Math.Exp(StepSizePathRate / StepSizeDamping * ((pathLength / expectedPathLength) - 1)),
            Covariance = UpdateCovariance(distribution.Covariance, covariancePath, isStalled, ranked, cancellationToken),
            StepSizePath = stepSizePath,
            CovariancePath = covariancePath,
            Generation = generation
        };
    }

    /// <summary>Checks the numerical stopping criteria of Section B.3 for a distribution and its eigensystem.</summary>
    public CMAStopReason? FindStopReason(CMADistribution distribution, Eigensystem? eigensystem, int generationsWithEqualBest)
    {
        if (eigensystem is null)
            return CMAStopReason.IllConditioned;
        if (distribution.StepSize * eigensystem.Lengths.Max() > MaximumSpread)
            return CMAStopReason.Diverged;
        if (Enumerable.Range(0, dimension).All(i => distribution.Scales[i] is 0 || distribution.StepSize * Math.Max(Math.Sqrt(distribution.Covariance[i, i]), Math.Abs(distribution.CovariancePath[i])) < MinimumSpread))
            return CMAStopReason.Converged;
        if (!CanStillMove(eigensystem))
            return CMAStopReason.PrecisionExhausted;
        return generationsWithEqualBest >= MaximumGenerationsWithEqualBest ? CMAStopReason.EqualBest : null;
    }

    // Tests 0.2 standard deviations along every variable and 0.1 along one principal axis, another one each generation.
    // A variable with a scale of zero is fixed, so it says nothing about the precision that is left.
    private bool CanStillMove(Eigensystem eigensystem)
    {
        var distribution = eigensystem.Distribution;
        var axis = distribution.Generation % dimension;
        var direction = eigensystem.Axes.GetColumn(axis);
        var axisMoves = false;
        for (var i = 0; i < dimension; i++)
        {
            if (distribution.Scales[i] is 0)
                continue;

            var mean = distribution.Mean[i];
            var unit = distribution.StepSize * distribution.Scales[i];
#pragma warning disable S1244 // a step too small to change the mean is what this checks
            if ((mean + (0.2 * unit * Math.Sqrt(distribution.Covariance[i, i]))).Equals(mean))
                return false;
            axisMoves |= !(mean + (0.1 * unit * eigensystem.Lengths[axis] * direction[i])).Equals(mean);
#pragma warning restore S1244
        }

        return axisMoves;
    }

    private RealVector UpdatePath(RealVector path, double rate, double[] step)
    {
        var updated = new double[dimension];
        var stepFactor = Math.Sqrt(rate * (2 - rate) * EffectiveParents);
        for (var i = 0; i < dimension; i++)
            updated[i] = ((1 - rate) * path[i]) + (stepFactor * step[i]);
        return RealVector.FromOwnedArray(updated);
    }

    private RealMatrix UpdateCovariance(RealMatrix covariance, RealVector covariancePath, bool isStalled, IReadOnlyList<Sample> ranked, CancellationToken cancellationToken)
    {
        // A stalled path misses variance, which the old matrix then keeps.
        var stallCorrection = isStalled ? RankOneRate * CovariancePathRate * (2 - CovariancePathRate) : 0;
        var decay = 1 + stallCorrection - RankOneRate - (RankMuRate * Weights.Sum());

        // Equation 46 bounds the variance that a bad sample removes, however long its step was.
        var factors = new double[ranked.Count];
        for (var k = 0; k < factors.Length; k++)
        {
            var squaredLength = ranked[k].Z.Sum(value => value * value);
            var normalization = Weights[k] >= 0 ? 1 : dimension / squaredLength;
            factors[k] = squaredLength > 0 ? RankMuRate * Weights[k] * normalization : 0;
        }

        var updated = new double[dimension * dimension];
        for (var i = 0; i < dimension; i++)
        {
            // For many variables and samples, this is the longest part of a generation.
            cancellationToken.ThrowIfCancellationRequested();
            var row = updated.AsSpan(i * dimension, i + 1);
            for (var j = 0; j <= i; j++)
                row[j] = (decay * covariance[i, j]) + (RankOneRate * covariancePath[i] * covariancePath[j]);

            // Each sample adds to the whole row in turn, so every element still sums the samples in rank order.
            for (var k = 0; k < factors.Length; k++)
            {
                var y = ranked[k].Y;
                var scaled = factors[k] * y[i];
                for (var j = 0; j <= i; j++)
                    row[j] += scaled * y[j];
            }

            for (var j = 0; j < i; j++)
                updated[(j * dimension) + i] = row[j];
        }

        return RealMatrix.FromOwnedArray(dimension, dimension, updated);
    }

    private static (double Sum, double EffectiveCount) Summarize(ReadOnlySpan<double> weights)
    {
        var (sum, squares) = (0.0, 0.0);
        foreach (var weight in weights)
        {
            sum += weight;
            squares += weight * weight;
        }

        return (sum, sum * sum / squares);
    }

    /// <summary>The principal axes of a distribution, one per column, and the standard deviations along them, in scaled coordinates.</summary>
    public sealed record Eigensystem(CMADistribution Distribution, RealMatrix Axes, RealVector Lengths)
    {
        public RealMatrix TransposedAxes { get; } = Axes.Transpose();
    }

    /// <summary>One sample: the standard normal draw, the step it became in scaled coordinates, and the sampled point.</summary>
    public sealed record Sample(RealVector Z, RealVector Y, RealVector X);
}
