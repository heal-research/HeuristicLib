using HEAL.HeuristicLib.MachineLearning.Legacy;

namespace HEAL.HeuristicLib.SymbolicRegression.Legacy;

public class NumberOfVariablesEvaluator : IRegressionEvaluator<SymbolicExpressionTree>
{
    public ObjectiveDirection Direction => ObjectiveDirection.Minimize;

    public double Evaluate(SymbolicExpressionTree model, IEnumerable<double> predictedValues, IEnumerable<double> trueValues) => model.IterateNodesPostfix().OfType<VariableTreeNode>().Count();
}
