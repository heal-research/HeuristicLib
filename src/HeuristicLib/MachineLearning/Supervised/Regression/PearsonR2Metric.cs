using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Objectives;

namespace HEAL.HeuristicLib.MachineLearning;

public sealed class PearsonR2Metric : IRegressionMetric
{
    public ObjectiveDirection Direction => ObjectiveDirection.Maximize;

    public double Evaluate(ReadOnlySpan<double> predictedValues, ReadOnlySpan<double> targetValues)
    {
        RegressionMetricValidation.Validate(predictedValues, targetValues);

        var accumulator = DescriptiveStatistics.AccumulateCovariance(predictedValues, targetValues);
        if (accumulator.SecondCentralMomentSumX <= 0.0 || accumulator.SecondCentralMomentSumY <= 0.0)
            return 0.0;

        var correlation = new CovarianceStatistics(accumulator).Correlation;
        return correlation * correlation;
    }
}
