using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

// Deliberately not mirroring the folder: a Tests.SymbolicRegression.Metrics namespace would shadow
// the Metrics type for every unqualified reference in the parent test namespace.
namespace HEAL.HeuristicLib.Tests.SymbolicRegression;

public sealed class ExpressionMetricTests
{
    [Fact]
    public void Length_CountsExpressionNodes()
    {
        var expression = CreateExpression();

        ExpressionMetrics.Length.Evaluate(expression).ShouldBe(5.0);
        ExpressionMetrics.Length.Direction.ShouldBe(ObjectiveDirection.Minimize);
    }

    [Fact]
    public void VariableCount_CountsOccurrences()
    {
        var expression = CreateExpression();

        ExpressionMetrics.VariableCount.Evaluate(expression).ShouldBe(2.0);
        ExpressionMetrics.VariableCount.Direction.ShouldBe(ObjectiveDirection.Minimize);
    }

    [Fact]
    public void Complexity_UsesSymbolicRegressionComplexityRules()
    {
        var expression = CreateExpression();

        ExpressionMetrics.Complexity.Evaluate(expression).ShouldBe(8.0);
        ExpressionMetrics.Complexity.Direction.ShouldBe(ObjectiveDirection.Minimize);
    }

    private static ExpressionTree CreateExpression()
    {
        return (Variable("x0") + FixedConstant(2.0) * Variable("x1")).Build();
    }
}
