using System.Numerics.Tensors;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Objectives;

namespace HEAL.HeuristicLib.MachineLearning;

public sealed class NormalizedMeanSquaredErrorMetric : IRegressionMetric
{
    public ObjectiveDirection Direction => ObjectiveDirection.Minimize;

    public double Evaluate(ReadOnlySpan<double> predictedValues, ReadOnlySpan<double> targetValues)
    {
        RegressionMetricValidation.Validate(predictedValues, targetValues);

        var centeredTargetSumOfSquares = DescriptiveStatistics.AccumulateMeanVariance(targetValues).SecondCentralMomentSum;

        if (centeredTargetSumOfSquares <= 0.0)
            throw new ArgumentException("Normalized mean squared error is undefined for a constant target series.", nameof(targetValues));

        var residualDistance = TensorPrimitives.Distance(predictedValues, targetValues);
        return residualDistance * residualDistance / centeredTargetSumOfSquares;
    }
}
