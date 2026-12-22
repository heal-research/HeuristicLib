using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Objectives;

namespace HEAL.HeuristicLib.MachineLearning;

public sealed class PearsonR2Metric : IRegressionMetric
{
    public ObjectiveDirection Direction => ObjectiveDirection.Maximize;

    public double Evaluate(ReadOnlySpan<double> predictedValues, ReadOnlySpan<double> targetValues)
    {
        RegressionMetricValidation.Validate(predictedValues, targetValues);

        var statistics = DescriptiveStatistics.Covariance(predictedValues, targetValues);
        if (statistics.PopulationVarianceX <= 0.0 || statistics.PopulationVarianceY <= 0.0)
            return 0.0;

        var correlation = statistics.Correlation;
        return correlation * correlation;
    }
}
