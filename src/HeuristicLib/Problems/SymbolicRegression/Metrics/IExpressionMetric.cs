namespace HEAL.HeuristicLib.SymbolicRegression;

public interface IExpressionMetric
{
    ObjectiveDirection Direction { get; }

    double Evaluate(ExpressionTree expression);
}
