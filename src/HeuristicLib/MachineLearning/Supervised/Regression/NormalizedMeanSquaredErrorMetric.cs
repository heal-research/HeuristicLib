using System.Numerics.Tensors;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Objectives;

namespace HEAL.HeuristicLib.MachineLearning;

/// <summary>
/// Normalized mean squared error (<c>NMSE = 1 - R²</c>), where 0 indicates a perfect fit and 1 matches predicting the target mean.
/// </summary>
/// <remarks>
/// When the target series is constant (zero variance), <see cref="ForceFinite"/> controls the result consistently with
/// <see cref="R2ScoreMetric"/>: when <see langword="true"/> (the default), exact predictions score <c>0.0</c> and
/// imperfect predictions score <c>1.0</c>; when <see langword="false"/>, exact predictions score
/// <see cref="double.NaN"/> and imperfect predictions score <see cref="double.PositiveInfinity"/>.
/// </remarks>
public sealed class NormalizedMeanSquaredErrorMetric : IRegressionMetric
{
    public NormalizedMeanSquaredErrorMetric()
        : this(forceFinite: true)
    {
    }

    public NormalizedMeanSquaredErrorMetric(bool forceFinite)
    {
        ForceFinite = forceFinite;
    }

    public bool ForceFinite { get; }
    public ObjectiveDirection Direction => ObjectiveDirection.Minimize;

    public double Evaluate(ReadOnlySpan<double> predictedValues, ReadOnlySpan<double> targetValues)
    {
        RegressionMetricValidation.Validate(predictedValues, targetValues);

        var centeredTargetSumOfSquares = DescriptiveStatistics.AccumulateMeanVariance(targetValues).SecondCentralMomentSum;
        var residualDistance = TensorPrimitives.Distance(predictedValues, targetValues);
        var residualSumOfSquares = residualDistance * residualDistance;

        if (centeredTargetSumOfSquares <= 0.0)
        {
            if (double.IsNaN(residualSumOfSquares))
                return double.NaN;

            if (!ForceFinite)
                return residualSumOfSquares == 0.0 ? double.NaN : double.PositiveInfinity;

            return residualSumOfSquares == 0.0 ? 0.0 : 1.0;
        }

        return residualSumOfSquares / centeredTargetSumOfSquares;
    }
}
