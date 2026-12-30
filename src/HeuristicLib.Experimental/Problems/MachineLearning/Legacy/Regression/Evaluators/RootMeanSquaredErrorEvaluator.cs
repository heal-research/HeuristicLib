namespace HEAL.HeuristicLib.MachineLearning.Legacy;

public class RootMeanSquaredErrorEvaluator : RegressionEvaluator
{
    public override ObjectiveDirection Direction => ObjectiveDirection.Minimize;

    public override double Evaluate(IEnumerable<double> predictedValues, IEnumerable<double> trueValues)
    {
        return EvaluateMetric(Metrics.RMSE, predictedValues, trueValues);
    }
}
