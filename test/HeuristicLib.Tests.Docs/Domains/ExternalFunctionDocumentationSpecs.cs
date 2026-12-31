using System.Numerics.Tensors;
using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.SymbolicRegression;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.Docs.Domains;

public sealed class ExternalFunctionDocumentationSpecs
{
    [Fact]
    public void AMethodBecomesAFunction()
    {
        #region function-numbers
        var square = Symbols.Function("square", x => x * x);
        var isLarge = Symbols.Function("isLarge", x => x > 10.0);
        var product = Symbols.Function("product", (x, y) => x * y);

        // Other types than double need explicit types.
        var scale = Symbols.Function("scale", (int count, double value) => count * value);

        // A version for each type
        var abs = Symbols.Function("abs", Math.Abs).Overload((int x) => Math.Abs(x));

        var expression = (square.Call(Variable("x")) + Constant(1.0)).Build();
        #endregion function-numbers

        var table = new DataFrame([new Series<double>("x", [-3.0, 20.0]), new Series<int>("count", [2, -4])]);
        expression.Evaluate<double>(table).GetValues().ToArray().ShouldBe([10.0, 401.0]);
        isLarge.Call(Variable("x")).Build().Evaluate<bool>(table).GetValues().ToArray().ShouldBe([false, true]);
        product.Call(Variable("x"), Variable("x")).Build().Evaluate<double>(table).GetValues().ToArray().ShouldBe([9.0, 400.0]);
        scale.Call(Variable("count"), Variable("x")).Build().Evaluate<double>(table).GetValues().ToArray().ShouldBe([-6.0, -80.0]);
        abs.Call(Variable("count")).Build().Evaluate<int>(table).GetValues().ToArray().ShouldBe([2, 4]);
    }

    [Fact]
    public void AMethodForManyRowsIsCheckedRowByRow()
    {
        #region function-arrays
        var exp = Symbols.Function("exp", TensorPrimitives.Exp);

        var n = ArrayShapeRule.Variable("n");
        var dot = Symbols.Function("dot", Dot, ArrayShapeRule.From([n], [n]).To([]));
        #endregion function-arrays

        var zero = new DataFrame([new Series<double>("x", [0.0])]);
        exp.Call(Variable("x")).Build().Evaluate<double>(zero).GetValues().ToArray().ShouldBe([1.0]);

        #region function-check
        double[][] x = [[1.0, 2.0], [3.0, 4.0], [5.0, 6.0]];
        double[][] y = [[1.0, 0.0], [0.5, 2.0], [2.0, 1.0]];
        var formula = dot.Call(Variable("x"), Variable("y")).Build();

        var allRows = Evaluate(x, y);
        for (var row = 0; row < x.Length; row++)
            Evaluate([x[row]], [y[row]])[0].ShouldBe(allRows[row], tolerance: 1e-12);

        double[] Evaluate(double[][] x, double[][] y)
        {
            var table = new DataFrame([Series.FromRows("x", x), Series.FromRows("y", y)]);
            return formula.Evaluate<double>(table).GetValues().ToArray();
        }
        #endregion function-check

        allRows.ShouldBe([1.0, 9.5, 16.0]);
    }

    #region function-dot
    private static void Dot(ReadOnlyTensorSpan<double> x, ReadOnlyTensorSpan<double> y, Span<double> result)
    {
        for (var row = 0; row < result.Length; row++)
        {
            result[row] = 0.0;
            for (var i = 0; i < x.Lengths[1]; i++)
                result[row] += x[row, i] * y[row, i];
        }
    }
    #endregion function-dot

    // The mistake that the page describes, which the check above finds.
    [Fact]
    public void AMethodThatIgnoresTheRowsGivesOneValueForAll()
    {
        var n = ArrayShapeRule.Variable("n");
        var wrong = Symbols.Function("dot", DotOfEverything, ArrayShapeRule.From([n], [n]).To([]));
        var table = new DataFrame([Series.FromRows("x", [[1.0, 2.0], [3.0, 4.0]]), Series.FromRows("y", [[1.0, 0.0], [0.5, 2.0]])]);

        wrong.Call(Variable("x"), Variable("y")).Build().Evaluate<double>(table).GetValues().ToArray().ShouldBe([10.5, 10.5]);

        static void DotOfEverything(ReadOnlyTensorSpan<double> x, ReadOnlyTensorSpan<double> y, Span<double> result)
        {
            result.Fill(Tensor.Dot(x, y));
        }
    }

    [Fact]
    public void AMethodStatesItsDerivative()
    {
        #region function-derivative
        // One partial derivative for each input
        var wave = Symbols.Function("wave", Math.Sin, derivative: Math.Cos);
        var product = Symbols.Function("product", (x, y) => x * y, derivative: (x, y) => (y, x));

        // For many numbers at once
        var exp = Symbols.Function(
            "exp", TensorPrimitives.Exp,
            backward: (x, result, upstream, dx) => TensorPrimitives.Multiply(result, upstream, dx));
        #endregion function-derivative

        double[] x = [-0.5, 0.0, 0.5, 1.0];
        var data = new RegressionData(
            new DataFrame([new Series<double>("x", x)]),
            new Series<double>("y", x.Select(value => Math.Exp(2.0 * value) * Math.Sin(2.0 * value))));
        var searchSpace = new ExpressionTreeSearchSpace(
            maximumLength: 15, maximumDepth: 5,
            symbols: [wave, product, exp, Symbols.Multiplication, Symbols.Variable(["x"]), Symbols.Parameter()]);
        var scaled = Parameter("a", 1.8) * Variable("x");
        var fitted = new NumericParameterFittingRefiner { MaximumIterations = 50 }.RefineCandidate(
            product.Call(exp.Call(scaled), wave.Call(scaled)).Build(), RandomNumberGenerator.Create(42), searchSpace,
            new SymbolicRegressionProblem(data, searchSpace),
            TestContext.Current.CancellationToken);
        fitted.GetParameter<double>("a").Value.ShouldBe(2.0, tolerance: 1e-6);
    }
}
