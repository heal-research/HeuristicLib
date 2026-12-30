using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression.AutomaticDifferentiation;

public sealed class DifferentiableExpressionDataFrameExtensionsTests
{
    [Fact]
    public void TryCreateExecutionBindsDoubleSeriesInAdInputOrder()
    {
        var expression = (Variable("x") - Variable("y")).Build();
        var differentiableExpression = CompileSuccessfully(expression);
        var dataFrame = new DataFrame([
            Series<double>.FromOwnedArray("y", [1.0, 2.0]),
            Series<double>.FromOwnedArray("x", [4.0, 8.0])
        ]);

        var success = differentiableExpression.TryCreateExecution(dataFrame, out var execution);

        success.ShouldBeTrue();
        execution.ShouldNotBeNull();
        using (execution)
        {
            var outputs = new double[dataFrame.RowCount];
            execution.Evaluate([], outputs);
            outputs.ShouldBe([3.0, 6.0]);
        }
    }

    public static TheoryData<string, Series> UnsuitableColumns => new()
    {
        { "missing", new Series<double>("other", [1.0]) },
        { "another element type", new Series<int>("x", [1]) },
        { "an array per row", Series.FromRows("x", [[1.0]]) }
    };

    [Theory]
    [MemberData(nameof(UnsuitableColumns), DisableDiscoveryEnumeration = true)]
    public void TryCreateExecutionRejectsAnUnsuitableColumn(string problem, Series column)
    {
        var differentiableExpression = CompileSuccessfully(Variable("x").Build());
        var dataFrame = new DataFrame([column]);

        differentiableExpression.TryCreateExecution(dataFrame, out var execution).ShouldBeFalse(problem);

        execution.ShouldBeNull();
        differentiableExpression.RequiredInputs.Matches(dataFrame).ShouldBeFalse();
    }

    [Fact]
    public void TryCreateExecutionRepeatsAnInputFreeExpressionForEveryDataFrameRow()
    {
        var differentiableExpression = CompileSuccessfully(Parameter(2.0).Build());
        var dataFrame = new DataFrame([Series<double>.FromOwnedArray("unused", [1.0, 2.0])]);

        differentiableExpression.TryCreateExecution(dataFrame, out var execution).ShouldBeTrue();

        using (execution)
        {
            var outputs = new double[dataFrame.RowCount];
            var jacobian = new double[dataFrame.RowCount];
            execution.EvaluateWithJacobian([3.0], outputs, jacobian);
            outputs.ShouldBe([3.0, 3.0]);
            jacobian.ShouldBe([1.0, 1.0]);
        }
    }

    private static DifferentiableExpression CompileSuccessfully(ExpressionTree expression)
    {
        DifferentiableExpressionCompiler.TryCompile(expression, out var differentiableExpression, out var failure).ShouldBeTrue();
        failure.ShouldBeNull();
        return differentiableExpression;
    }
}
