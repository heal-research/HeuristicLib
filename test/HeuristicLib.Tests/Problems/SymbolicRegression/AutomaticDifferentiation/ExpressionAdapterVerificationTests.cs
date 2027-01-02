using System.Globalization;
using System.Numerics.Tensors;
using HEAL.HeuristicLib.Tests.TestSupport;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression.AutomaticDifferentiation;

/// <summary>Compares the derivatives of expressions with central differences of their values.</summary>
public sealed class ExpressionAdapterVerificationTests
{
    // Every element of the matrix is positive or negative, and no two elements of a row are equal.
    private static readonly DataFrame Data = new(
    [
        new Series<double>("x", [-1.0, -0.25, 0.5, 1.0]),
        new Series<double>("v", new NDArray<double>([4, 3], [0.5, -0.5, 1.0, 0.25, 0.75, -1.0, -0.2, 0.4, 0.9, 1.0, 0.3, -0.7])),
        new Series<double>("m", new NDArray<double>([4, 2, 3], [.. Enumerable.Range(0, 24).Select(i => Math.Sin(i + 1.0))])),
        Series.FromRows("w", [[0.5], [-2.0], [1.5], [3.0]]),
        new Series<int>("n", [2, -1, 3, 1])
    ]);

    // The positions overlap and leave some elements unread, so each element gets the sum of its uses.
    [Theory]
    [InlineData("(param(a, 0.3) * v)[1]")]
    [InlineData("sum((param(a, 0.3) * v)[0..2]) + square(param(a, 0.3) * v)[^1]")]
    [InlineData("sum(exp(param(a, 0.3) * m)[1][1..] * v[..2])")]
    [InlineData("sum((param(a, 0.3) * v + param(b, 0.4))[1..] * sin(param(a, 0.3) * v)[..^1])")]
    [InlineData("sum((param(a, 0.3) + w)[..])")]
    public void ElementsAndSegments_HaveTheirDerivatives(string formula) => VerifyDerivatives(formula);

    // With the offset, the operand of the function stays in its domain and away from the points without a derivative.
    [Theory]
    [InlineData("negate", 0.8)]
    [InlineData("exp", 0.8)]
    [InlineData("log", 0.8)]
    [InlineData("sqrt", 0.8)]
    [InlineData("abs", 0.8)]
    [InlineData("abs", -0.8)]
    [InlineData("square", 0.8)]
    [InlineData("cube", 0.8)]
    [InlineData("cbrt", 0.8)]
    [InlineData("sin", 0.8)]
    [InlineData("cos", 0.8)]
    [InlineData("tan", 0.8)]
    [InlineData("tanh", 0.8)]
    [InlineData("sigmoid", 0.8)]
    [InlineData("reciprocal", 0.8)]
    [InlineData("exp2", 0.8)]
    [InlineData("expm1", 0.3)]
    [InlineData("log2", 0.8)]
    [InlineData("log10", 0.8)]
    [InlineData("log1p", 0.3)]
    [InlineData("asin", -0.5)]
    [InlineData("acos", 0.5)]
    [InlineData("atan", 0.8)]
    [InlineData("degrees", 0.8)]
    [InlineData("radians", 0.8)]
    [InlineData("sinh", 0.8)]
    [InlineData("cosh", -0.8)]
    [InlineData("asinh", 0.8)]
    [InlineData("acosh", 1.8)]
    [InlineData("atanh", 0.5)]
    public void AFunctionOfOneNumber_MatchesCentralDifferences(string function, double offset)
    {
        var addend = string.Create(CultureInfo.InvariantCulture, $"fixed({offset})");

        VerifyDerivatives($"{function}(param(a, 0.2) * x + {addend})");
        VerifyDerivatives($"x * {function}(param(a, 0.2) + {addend})");
        VerifyDerivatives($"sum(v * {function}(param(a, 0.2) * v + {addend}))");
        VerifyDerivatives($"sum(m * {function}(param(a, 0.2) * v + {addend}))");
    }

    /// <remarks>
    /// An operand without a column is a single value instead of a span, and an array can stand beside a number or a
    /// smaller array. The rules have to combine every pair of them.
    /// </remarks>
    [Theory]
    [InlineData("{0} + {1}")]
    [InlineData("{0} - {1}")]
    [InlineData("{0} * {1}")]
    [InlineData("{0} / {1}")]
    [InlineData("pow({0}, {1})")]
    [InlineData("root({0}, {1})")]
    [InlineData("aq({0}, {1})")]
    [InlineData("remainder({0}, {1})")]
    [InlineData("fMod({0}, {1})")]
    [InlineData("minimum({0}, {1})")]
    [InlineData("maximum({0}, {1})")]
    [InlineData("logAddExp({0}, {1})")]
    [InlineData("logAddExp2({0}, {1})")]
    [InlineData("atan2({0}, {1})")]
    [InlineData("hypot({0}, {1})")]
    [InlineData("where(greater(m, fixed(0)), {0}, {1})")]
    public void AFunctionOfTwoNumbers_MatchesCentralDifferencesForEveryPairOfShapes(string function)
    {
        string[] left = ["param(a, 0.8)", "(param(a, 0.2) * x + fixed(0.8))", "(param(a, 0.2) * v + fixed(0.8))", "(param(a, 0.2) * m + fixed(0.8))", "(fixed(0.2) * v + fixed(0.8))"];
        string[] right = ["param(b, 1.573)", "(param(b, -0.1) * x + fixed(1.573))", "(param(b, -0.1) * v + fixed(1.573))", "(param(b, -0.1) * m + fixed(1.573))", "(fixed(-0.1) * m + fixed(1.573))"];
        foreach (var (first, second) in left.SelectMany(first => right.Select(second => (first, second))).Where(pair => $"{pair}".Contains("param", StringComparison.Ordinal)))
        {
            // The product with the matrix gives every element another weight and makes an array of every result.
            VerifyDerivatives($"sum(m * {string.Format(null, function, first, second)})");
            VerifyDerivatives($"sum(m * {string.Format(null, function, second, first)})");
        }
    }

    [Theory]
    [InlineData("sum(param(a, 0.3) * v)")]
    [InlineData("mean(param(a, 0.3) * m)")]
    [InlineData("prod(param(a, 0.3) * v + param(b, 2))")]
    [InlineData("min(param(a, 0.3) * v + param(b, 2) * v * v)")]
    [InlineData("max(param(a, 0.3) * m + param(b, 2))")]
    [InlineData("std(param(a, 0.3) * v + param(b, 2) * v * v)")]
    [InlineData("var(param(a, 0.3) * m + param(b, 2) * v)")]
    [InlineData("norm(param(a, 0.3) * v + param(b, 2))")]
    [InlineData("dot(param(a, 0.3) * v, v)")]
    [InlineData("dot(v, param(a, 0.3) * v + param(b, 2))")]
    [InlineData("dot(param(b, 2) * v, param(a, 0.3) * v + param(b, 2))")]
    // The parameters reach the array only through a number that expands.
    [InlineData("norm(param(a, 0.3) * x + v)")]
    [InlineData("sum(clip(param(a, 0.7) * v, param(b, -0.4), fixed(0.6)))")]
    [InlineData("mean(param(a, 0.3) * v) * sum(m * param(b, 2)) + param(a, 0.3)")]
    [InlineData("where(less(x, fixed(0)), param(a, 0.3) * x, param(b, 2) * n)")]
    [InlineData("sum(where(less(x, fixed(0)), param(a, 0.3), w)) + dot(param(a, 0.3) + w, w)")]
    public void AFormulaWithArraysOrSelections_MatchesCentralDifferences(string formula)
    {
        VerifyDerivatives(formula);
    }

    // x is negative in the first two rows, and n only in the second one.
    [Theory]
    [InlineData("if(less(x, fixed(0)), param(a, 0.3) * x, param(b, 2) * n)")]
    // Both branches and the part around them share a parameter.
    [InlineData("if(less(x, fixed(0)), param(a, 0.3) * x, exp(param(a, 0.3)) * param(b, 2)) + param(a, 0.3) * x")]
    // No row selects the second branch, and with it the only use of a parameter.
    [InlineData("if(less(x, fixed(5)), param(a, 0.3) * x, param(b, 2))")]
    [InlineData("if(less(x, fixed(0)), fixed(3), param(b, 2) * x)")]
    [InlineData("if(less(x, fixed(0)), if(less(n, fixed(0)), param(a, 0.3) * x, param(b, 2) * x), param(c, 1.5))")]
    [InlineData("if(less(x, fixed(0)), param(a, 0.3) * x, x) * if(less(n, fixed(0)), param(b, 2), param(a, 0.3))")]
    // The other branch makes an array of a number, which a reduction must count for every element.
    [InlineData("sum(if(less(x, fixed(0)), param(a, 0.3) * v, param(b, 2)))")]
    [InlineData("sum(if(less(x, fixed(0)), param(a, 0.3) * m, param(b, 2) * v))")]
    [InlineData("norm(if(less(x, fixed(0)), param(a, 0.3) * v, fixed(2))) * param(b, 2)")]
    [InlineData("sum(m * if(less(x, fixed(0)), param(a, 0.3) * x, v))")]
    [InlineData("sum(if(less(x, fixed(0)), param(a, 0.3), w))")]
    [InlineData("dot(if(less(x, fixed(0)), w, exp(param(a, 0.3))) + param(b, 2), w)")]
    [InlineData("norm(if(less(x, fixed(0)), fixed(2), param(a, 0.3) * w)) * param(b, 2)")]
    public void AFormulaWithBranches_MatchesCentralDifferences(string formula)
    {
        VerifyDerivatives(formula);
    }

    [Fact]
    public void AFunctionWithDerivative_MatchesCentralDifferences()
    {
        var sine = Symbols.Function("sine", Math.Sin, derivative: Math.Cos);
        var product = Symbols.Function("product", (x, y) => x * x * y, derivative: (x, y) => (2.0 * x * y, x * x));
        var blend = Symbols.Function("blend", (x, y, z) => (x * y) + (z * z), derivative: (x, y, z) => (y, x, 2.0 * z));

        VerifyFunctions(
            value => sine.Call(value),
            value => sine.Call(sine.Call(value)) * value,
            // The derivatives of all three uses of the same value add up.
            value => product.Call(value, value) + value,
            value => product.Call(value, Constant(2.0)),
            value => product.Call(Variable("x"), value),
            value => blend.Call(value, Variable("x"), Parameter("b", 0.7)));
        VerifyDerivatives(Sum(product.Call(Parameter("a", 0.3), Variable("w"))).Build());
    }

    [Fact]
    public void AFunctionWithBackward_MatchesCentralDifferences()
    {
        var exp = Symbols.Function(
            "exp", TensorPrimitives.Exp, backward: (_, result, upstream, x) => TensorPrimitives.Multiply(result, upstream, x));
        var quotient = Symbols.Function("quotient", TensorPrimitives.Divide, backward: DivideBackward);
        // An integer input has no derivative and thus no destination.
        var scale = Symbols.Function(
            "scale", (int count, double x) => count * x,
            backward: (ReadOnlySpan<int> count, ReadOnlySpan<double> x, ReadOnlySpan<double> _, ReadOnlySpan<double> upstream,
                Span<double> byX) =>
            {
                for (var i = 0; i < x.Length; i++)
                    byX[i] = upstream[i] * count[i];
            });
        var total = Symbols.Function(
            "total", Total,
            backward: (
                ReadOnlySpan<double> a, ReadOnlySpan<double> b, ReadOnlySpan<double> c, ReadOnlySpan<double> d, ReadOnlySpan<double> _,
                ReadOnlySpan<double> upstream, Span<double> byA, Span<double> byB, Span<double> byC, Span<double> byD) =>
            {
                TensorPrimitives.Multiply(upstream, b, byA);
                TensorPrimitives.Multiply(upstream, a, byB);
                TensorPrimitives.Multiply(upstream, d, byC);
                TensorPrimitives.Multiply(upstream, c, byD);
            });

        VerifyFunctions(
            value => exp.Call(value),
            value => quotient.Call(value, value + Constant(3.0)),
            value => scale.Call(Variable("n"), value),
            value => total.Call(value, Variable("x"), value, Parameter("b", 0.7)));

        static void DivideBackward(
            ReadOnlySpan<double> x, ReadOnlySpan<double> y, ReadOnlySpan<double> result, ReadOnlySpan<double> upstream,
            Span<double> byX, Span<double> byY)
        {
            for (var i = 0; i < x.Length; i++)
            {
                byX[i] = upstream[i] / y[i];
                byY[i] = -upstream[i] * result[i] / y[i];
            }
        }

        static void Total(
            ReadOnlySpan<double> a, ReadOnlySpan<double> b, ReadOnlySpan<double> c, ReadOnlySpan<double> d, Span<double> result)
        {
            for (var i = 0; i < result.Length; i++)
                result[i] = (a[i] * b[i]) + (c[i] * d[i]);
        }
    }

    [Fact]
    public void AFunctionWithAShapeRule_MatchesCentralDifferences()
    {
        var n = ArrayShapeRule.Variable("n");
        var dot = Symbols.Function("dot", Dot, ArrayShapeRule.From([n], [n]).To([]), DotBackward);
        var powers = Symbols.Function(
            "powers", Powers, ArrayShapeRule.From([]).To([3]),
            (ReadOnlySpan<double> x, ReadOnlyTensorSpan<double> _, ReadOnlyTensorSpan<double> upstream, Span<double> byX) =>
            {
                for (var row = 0; row < x.Length; row++)
                    byX[row] = upstream[row, 1] + (2.0 * x[row] * upstream[row, 2]);
            });
        var (a, v) = (Parameter("a", 0.3), Variable("v"));

        VerifyDerivatives(dot.Call(a * v, v).Build());
        VerifyDerivatives(dot.Call(a * v, a * v + Parameter("b", 0.7)).Build());
        VerifyDerivatives(Sum(v * powers.Call(a * Variable("x"))).Build());
        VerifyDerivatives(dot.Call(powers.Call(a), v).Build());

        static void Dot(ReadOnlyTensorSpan<double> x, ReadOnlyTensorSpan<double> y, Span<double> result)
        {
            for (var row = 0; row < result.Length; row++)
            {
                result[row] = 0.0;
                for (var i = 0; i < x.Lengths[1]; i++)
                    result[row] += x[row, i] * y[row, i];
            }
        }

        static void DotBackward(
            ReadOnlyTensorSpan<double> x, ReadOnlyTensorSpan<double> y, ReadOnlySpan<double> result, ReadOnlySpan<double> upstream,
            TensorSpan<double> byX, TensorSpan<double> byY)
        {
            for (var row = 0; row < result.Length; row++)
            {
                for (var i = 0; i < x.Lengths[1]; i++)
                {
                    byX[row, i] = upstream[row] * y[row, i];
                    byY[row, i] = upstream[row] * x[row, i];
                }
            }
        }

        static void Powers(ReadOnlySpan<double> x, TensorSpan<double> result)
        {
            for (var row = 0; row < x.Length; row++)
            {
                for (var power = 0; power < 3; power++)
                    result[row, power] = Math.Pow(x[row], power);
            }
        }
    }

    // The rows are more than fit into one batch of the derivative engine, and their branches change often, seldom or never.
    [Theory]
    [InlineData(1)]
    [InlineData(300)]
    [InlineData(5000)]
    public void Branches_HaveTheDerivativesOfASelection(int runLength)
    {
        const int rowCount = 1000;
        var table = new DataFrame(
        [
            new Series<double>("x", Enumerable.Range(0, rowCount).Select(row => 0.5 + (row / 100.0))),
            new Series<bool>("flag", Enumerable.Range(0, rowCount).Select(row => row / runLength % 2 == 0))
        ]);
        var square = Symbols.Function("square", x => x * x, derivative: x => 2.0 * x);
        var (a, b, x) = (Parameter("a", 1.5), Parameter("b", -0.5), Variable("x"));

        var branches = Evaluate(If(Variable("flag"), square.Call(a * x), a + (b * x)));
        var selection = Evaluate(Where(Variable("flag"), a * x * (a * x), a + (b * x)));

        ShouldBeClose(branches.Values, selection.Values, "values");
        ShouldBeClose(branches.Jacobian, selection.Jacobian, "derivatives");

        (double[] Values, double[] Jacobian) Evaluate(ExpressionDraft formula)
        {
            var differentiable = formula.Build().CompileForFitting(table);
            return ExpressionAdapterVerificationTests.Evaluate(differentiable, table, differentiable.CreateInitialParameterValues());
        }
    }

    // Each row has the derivatives by the parameters in the order of the formula.
    [Theory]
    [InlineData("minimum(param(a, 1) * x, param(b, 1) * x)", new[] { 1.0, 1.0 })]
    [InlineData("maximum(param(a, 1) * x, param(b, 1) * x)", new[] { 1.0, 1.0 })]
    // The elements of the sum are 2, 2 and 15, so the first two share the derivative: (1 + 3) / 2.
    [InlineData("min(param(a, 1) * slopes + offsets)", new[] { 2.0 })]
    [InlineData("max(negate(param(a, 1) * slopes + offsets))", new[] { -2.0 })]
    [InlineData("abs(param(a, 0) * x)", new[] { 0.0 })]
    [InlineData("abs(param(a, 1) * nan)", new[] { double.NaN })]
    [InlineData("hypot(param(a, 0) * x, param(b, 0) * x)", new[] { 0.0, 0.0 })]
    [InlineData("norm(param(a, 0) * slopes)", new[] { 0.0 })]
    [InlineData("std(param(a, 0) * slopes)", new[] { 0.0 })]
    // The factors are 0, 1 and 12 with a slope of 1, 3 and 5. The derivative of the first factor counts.
    [InlineData("prod(param(a, 1) * slopes + factorOffsets)", new[] { 12.0 })]
    [InlineData("prod(param(a, 0) * slopes)", new[] { 0.0 })]
    [InlineData("where(greater(x, fixed(0)), param(a, 1) * x, param(b, 1) * nan)", new[] { 2.0, double.NaN })]
    public void ASpecialPoint_HasTheDocumentedDerivative(string formula, double[] expected)
    {
        var table = new DataFrame(
        [
            new Series<double>("x", [2.0]), new Series<double>("nan", [double.NaN]), Series.FromRows("slopes", [[1.0, 3.0, 5.0]]),
            Series.FromRows("offsets", [[1.0, -1.0, 10.0]]), Series.FromRows("factorOffsets", [[-1.0, -2.0, 7.0]])
        ]);
        var expression = InfixExpressionParser.Parse(formula).CompileForFitting(table);

        var (_, jacobian) = Evaluate(expression, table, expression.CreateInitialParameterValues());

        jacobian.ShouldBe(expected);
    }

    // The derivatives are exp(-40) and 1 / (1e308 ln(10)). Near -40, expm1 is so close to -1 that its value plus 1 is 0.
    [Theory]
    [InlineData("expm1(x + param(a, 0))", -40.0, 4.248354255291589e-18)]
    [InlineData("log10(x + param(a, 0))", 1e308, 4.342944819032518e-309)]
    public void ASmallDerivative_DoesNotBecomeZero(string formula, double x, double expected)
    {
        var table = new DataFrame([new Series<double>("x", [x])]);
        var expression = InfixExpressionParser.Parse(formula).CompileForFitting(table);

        Evaluate(expression, table, [0.0]).Jacobian.ShouldHaveSingleItem().ShouldBe(expected, expected * 1e-12);
    }

    // The library has no function that takes an array without elements, but a function of the user can.
    [Fact]
    public void ANumberBesideAnArrayWithoutElements_AddsNoElement()
    {
        var table = new DataFrame(
        [
            new Series<double>("x", [-1.0, 1.0]), new Series<double>("nothing", new NDArray<double>([2, 0], []))
        ]);
        var length = Symbols.Function(
            "length", (ReadOnlyTensorSpan<double> values, Span<double> result) => result.Fill(values.Lengths[1]),
            ArrayShapeRule.From([ArrayShapeRule.Variable("n")]).To([]),
            (ReadOnlyTensorSpan<double> _, ReadOnlySpan<double> _, ReadOnlySpan<double> _, TensorSpan<double> byValues) => byValues.Clear());
        var (x, product) = (Variable("x"), Parameter("b", 3.0) * Variable("nothing"));

        ShouldAddNothing(product + Constant(4.0));
        ShouldAddNothing(Constant(4.0) - product);
        ShouldAddNothing(Where(x > Constant(0.0), product, Constant(4.0)));
        ShouldAddNothing(Maximum(product, Constant(4.0)));
        ShouldAddNothing(Power(product, Constant(4.0)));

        void ShouldAddNothing(ExpressionDraft array)
        {
            var expression = (Parameter("a", 2.0) * x + length.Call(array)).Build().CompileForFitting(table);

            var (values, jacobian) = Evaluate(expression, table, [2.0, 3.0]);

            values.ShouldBe([-2.0, 2.0]);
            jacobian.ShouldBe([-1.0, 1.0, 0.0, 0.0]);
        }
    }

    [Theory]
    [InlineData("1 / x")]
    [InlineData("log(x)")]
    [InlineData("remainder(1, x)")]
    [InlineData("param(a, 1) / x + log(x)")]
    public void NonFiniteResults_AreThoseOfTheExpression(string formula)
    {
        var table = new DataFrame([new Series<double>("x", [0.0, -1.0, 1.0])]);
        var expression = InfixExpressionParser.Parse(formula);
        var differentiable = expression.CompileForFitting(table);

        Evaluate(differentiable, table, differentiable.CreateInitialParameterValues()).Values.ShouldBe(expression.EvaluateNumbers(table));
    }

    // The value is a parameter alone, one number per row and an array.
    private static void VerifyFunctions(params ReadOnlySpan<Func<ExpressionDraft, ExpressionDraft>> formulas)
    {
        var a = Parameter("a", 0.3);
        foreach (var formula in formulas)
        {
            VerifyDerivatives(formula(a).Build());
            VerifyDerivatives(formula(a * Variable("x")).Build());
            VerifyDerivatives(Sum(Variable("m") * formula(a * Variable("v"))).Build());
            VerifyDerivatives(Sum(formula(a * Variable("w")) + formula(a)).Build());
        }
    }

    private static void VerifyDerivatives(string formula) => VerifyDerivatives(InfixExpressionParser.Parse(formula));

    private static void VerifyDerivatives(ExpressionTree expression)
    {
        var formula = expression.ToInfixString();
        var differentiable = expression.CompileForFitting(Data);
        var parameters = differentiable.CreateInitialParameterValues();

        var (values, jacobian) = Evaluate(differentiable, Data, parameters);

        ShouldBeClose(values, expression.EvaluateNumbers(Data), formula);
        for (var parameterIndex = 0; parameterIndex < parameters.Length; parameterIndex++)
        {
            const double step = 1e-6;
            double[] lower = [.. parameters];
            double[] upper = [.. parameters];
            lower[parameterIndex] -= step;
            upper[parameterIndex] += step;
            var lowerValues = differentiable.WithParameterValues(lower).EvaluateNumbers(Data);
            var upperValues = differentiable.WithParameterValues(upper).EvaluateNumbers(Data);
            var expected = lowerValues.Zip(upperValues, (lowerValue, upperValue) => (upperValue - lowerValue) / (2.0 * step));

            ShouldBeClose(jacobian.AsSpan(parameterIndex * Data.RowCount, Data.RowCount), [.. expected], $"{formula}, parameter {parameterIndex}");
        }
    }

    private static (double[] Values, double[] Jacobian) Evaluate(DifferentiableExpression expression, DataFrame data, double[] parameters)
    {
        expression.TryCreateExecution(data, out var execution, out _, out _).ShouldBeTrue();
        using (execution)
        {
            var values = new double[data.RowCount];
            var jacobian = new double[parameters.Length * data.RowCount];
            execution.EvaluateWithJacobian(parameters, values, jacobian);
            return (values, jacobian);
        }
    }

    private static void ShouldBeClose(ReadOnlySpan<double> actual, ReadOnlySpan<double> expected, string description)
    {
        actual.Length.ShouldBe(expected.Length);
        for (var i = 0; i < actual.Length; i++)
            actual[i].ShouldBe(expected[i], Math.Max(1e-8, Math.Abs(expected[i]) * 1e-6), $"{description}, row {i}");
    }
}
