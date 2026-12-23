using System.Numerics.Tensors;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Objectives;

namespace HEAL.HeuristicLib.MachineLearning;

/// <summary>
/// Coefficient of determination (<c>R²</c>), where 1 indicates a perfect fit and 0 matches predicting the target mean.
/// </summary>
/// <remarks>
/// When the target series is constant (zero variance), <see cref="ForceFinite"/> controls the result following
/// scikit-learn's <c>r2_score</c>: when <see langword="true"/> (the default), exact predictions score <c>1.0</c> and
/// imperfect predictions score <c>0.0</c>; when <see langword="false"/>, exact predictions score
/// <see cref="double.NaN"/> and imperfect predictions score <see cref="double.NegativeInfinity"/>.
/// </remarks>
public sealed class R2ScoreMetric : IRegressionMetric
{
    public R2ScoreMetric()
        : this(forceFinite: true)
    {
    }

    public R2ScoreMetric(bool forceFinite)
    {
        ForceFinite = forceFinite;
    }

    public bool ForceFinite { get; }
    public ObjectiveDirection Direction => ObjectiveDirection.Maximize;

    public double Evaluate(ReadOnlySpan<double> predictedValues, ReadOnlySpan<double> targetValues)
    {
        RegressionMetricValidation.Validate(predictedValues, targetValues);

        var residualDistance = TensorPrimitives.Distance(predictedValues, targetValues);
        var residualSumOfSquares = residualDistance * residualDistance;
        var totalSumOfSquares = DescriptiveStatistics.AccumulateMeanVariance(targetValues).SecondCentralMomentSum;

        if (totalSumOfSquares <= 0.0)
        {
            if (double.IsNaN(residualSumOfSquares))
                return double.NaN;

            if (!ForceFinite)
                return residualSumOfSquares == 0.0 ? double.NaN : double.NegativeInfinity;

            return residualSumOfSquares == 0.0 ? 1.0 : 0.0;
        }

        return 1.0 - (residualSumOfSquares / totalSumOfSquares);
    }
}
