using System.Buffers;
using HEAL.HeuristicLib.Tests.TestSupport;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression.AutomaticDifferentiation;

public sealed class DifferentiableExpressionTests
{
    [Fact]
    public void TryCreateExecutionBindsDoubleSeriesInAdInputOrder()
    {
        var expression = (Variable("x") - Variable("y")).Build();
        var differentiableExpression = expression.CompileForFitting();
        var dataFrame = new DataFrame([
            Series<double>.FromOwnedArray("y", [1.0, 2.0]),
            Series<double>.FromOwnedArray("x", [4.0, 8.0])
        ]);

        var success = differentiableExpression.TryCreateExecution(dataFrame, out var execution, out _, out _);

        success.ShouldBeTrue();
        execution.ShouldNotBeNull();
        using (execution)
        {
            var outputs = new double[dataFrame.RowCount];
            execution.Evaluate([], outputs);
            outputs.ShouldBe([3.0, 6.0]);
        }
    }

    [Fact]
    public void TryCreateExecutionRepeatsAnInputFreeExpressionForEveryDataFrameRow()
    {
        var differentiableExpression = Parameter(2.0).Build().CompileForFitting();
        var dataFrame = new DataFrame([Series<double>.FromOwnedArray("unused", [1.0, 2.0])]);

        differentiableExpression.TryCreateExecution(dataFrame, out var execution, out _, out _).ShouldBeTrue();

        using (execution)
        {
            var outputs = new double[dataFrame.RowCount];
            var jacobian = new double[dataFrame.RowCount];
            execution.EvaluateWithJacobian([3.0], outputs, jacobian);
            outputs.ShouldBe([3.0, 3.0]);
            jacobian.ShouldBe([1.0, 1.0]);
        }
    }

    // The rows of the first branch are ready when the method fails for those of the second one. Their memory comes from the shared
    // pool, which gives out again only what it got back. No other test needs arrays of this size.
    [Fact]
    public void AMethodThatThrows_LeavesNoRentedMemoryBehind()
    {
        const int elementCount = 100_000;
        var failing = Symbols.Function("failing", new Func<double, double>(_ => throw new TimeoutException()));
        var data = new DataFrame(
        [
            new Series<double>("x", [1.0, -1.0]),
            new Series<double>("v", new NDArray<double>([2, elementCount], new double[2 * elementCount]))
        ]);
        var (a, x) = (Parameter("a", 1.0), Variable("x"));
        var expression = If(x > Constant(0.0), Sum(a * Variable("v")), a * failing.Call(x)).Build().CompileForFitting(data);
        var known = ArrayPool<double>.Shared.Rent(elementCount);
        ArrayPool<double>.Shared.Return(known);

        Should.Throw<TimeoutException>(() => expression.TryCreateExecution(data, out _, out _, out _));

        double[][] rented = [.. Enumerable.Range(0, 4).Select(_ => ArrayPool<double>.Shared.Rent(elementCount))];
        rented.ShouldContain(array => ReferenceEquals(array, known));
        foreach (var array in rented)
            ArrayPool<double>.Shared.Return(array);
    }

    // A fit evaluates the derivatives in every iteration.
    [Theory]
    [InlineData("where")]
    [InlineData("if")]
    public void DerivativesOfArraysAndSelections_NeedNoMemory(string selection)
    {
        var data = new DataFrame([new Series<double>("x", [1.0, -2.0]), Series.FromRows("v", [[1.0, 2.0], [3.0, 4.0]])]);
        var formula = InfixExpressionParser.Parse(
            $"{selection}(less(x, fixed(0)), param(1) * x, max(param(2) * v)) + std(atan2(param(3), v))");
        ShouldNeedNoMemory(formula, data);
    }

    [Fact]
    public void DerivativesOfMethods_NeedNoMemory()
    {
        var data = new DataFrame([new Series<int>("n", [1, -2]), Series.FromRows("v", [[1.0, 2.0], [3.0, 4.0]])]);
        var product = Symbols.Function("product", (x, y) => x * y, derivative: (x, y) => (y, x));
        // Without a ready adapter, the library compiles one.
        var scale = Symbols.Function(
            "scale", (int n, double x) => n * x,
            backward: (ReadOnlySpan<int> n, ReadOnlySpan<double> x, ReadOnlySpan<double> result, ReadOnlySpan<double> upstream,
                Span<double> byX) =>
            {
                for (var i = 0; i < x.Length; i++)
                    byX[i] = upstream[i] * n[i];
            });

        var scaled = scale.Call(Variable("n"), Parameter(2.0));
        ShouldNeedNoMemory(Sum(product.Call(Parameter(1.0) * Variable("v"), scaled + Parameter(3.0))).Build(), data);
    }

    private static void ShouldNeedNoMemory(ExpressionTree formula, DataFrame data)
    {
        var expression = formula.CompileForFitting(data);
        expression.TryCreateExecution(data, out var execution, out _, out _).ShouldBeTrue();
        using (execution)
        {
            var (outputs, jacobian) = (new double[2], new double[6]);
            execution.EvaluateWithJacobian([1.0, 2.0, 3.0], outputs, jacobian);

            // Rarely, a round shows memory that no evaluation needs. Memory for an evaluation would show in every round.
            var allocated = long.MaxValue;
            for (var round = 0; round < 5; round++)
            {
                var before = GC.GetAllocatedBytesForCurrentThread();
                for (var i = 0; i < 100; i++)
                    execution.EvaluateWithJacobian([1.0, 2.0, 3.0], outputs, jacobian);
                allocated = Math.Min(allocated, GC.GetAllocatedBytesForCurrentThread() - before);
            }

            allocated.ShouldBe(0);
        }
    }
}
