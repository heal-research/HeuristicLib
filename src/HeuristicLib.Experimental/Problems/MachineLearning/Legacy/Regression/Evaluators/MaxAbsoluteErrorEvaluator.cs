namespace HEAL.HeuristicLib.MachineLearning.Legacy;

public class MaxAbsoluteErrorEvaluator : RegressionEvaluator
{
    public override ObjectiveDirection Direction => ObjectiveDirection.Minimize;

    public override double Evaluate(IEnumerable<double> predictedValues, IEnumerable<double> trueValues)
    {
        return EvaluateMetric(Metrics.MaxAbsoluteError, predictedValues, trueValues);
    }
}
