namespace HEAL.HeuristicLib.MachineLearning.Legacy;

public class PearsonR2Evaluator : RegressionEvaluator
{
    public override ObjectiveDirection Direction => ObjectiveDirection.Maximize;

    public override double Evaluate(IEnumerable<double> predictedValues, IEnumerable<double> trueValues)
    {
        return EvaluateMetric(Metrics.PearsonR2, predictedValues, trueValues);
    }
}
