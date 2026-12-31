using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.SymbolicRegression;

namespace HEAL.HeuristicLib.Tests.TestSupport;

/// <summary>Evaluates expressions into plain numbers, which are easier to compare than a series.</summary>
internal static class ExpressionEvaluationTestExtensions
{
    extension(ExpressionTree expression)
    {
        internal double[] EvaluateNumbers(DataFrame data) => expression.Evaluate<double>(data).GetValues().ToArray();

        internal double EvaluateRow(params (string Name, double Value)[] values) => expression.Evaluate<double>(CreateRow(values)).GetValue(0);
    }

    extension(CompiledExpression expression)
    {
        internal double EvaluateRow(params (string Name, double Value)[] values) => expression.Evaluate<double>(CreateRow(values)).GetValue(0);
    }

    private static DataFrame CreateRow((string Name, double Value)[] values)
    {
        return values.Length == 0
            ? new DataFrame(rowCount: 1)
            : new DataFrame(values.Select(value => new Series<double>(value.Name, [value.Value])));
    }
}
