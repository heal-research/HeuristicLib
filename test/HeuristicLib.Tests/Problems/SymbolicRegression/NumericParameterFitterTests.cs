using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression;

public sealed class NumericParameterFitterTests
{
    private static readonly RegressionData TypedData = new(
        new DataFrame(
        [
            new Series<double>("x", [0.5, -1.5, 1.5, 2.0]),
            new Series<int>("count", [3, 1, 0, -2]),
            new Series<bool>("flag", [true, false, false, true]),
            Series.FromRows("vector", [[1.0, 3.0], [1.0, -1.0], [3.0, 5.0], [1.0, -3.0]]),
            Series.FromRows("one", [[1.0], [2.0], [3.0], [4.0]])
        ]),
        new Series<double>("y", [1.0, 2.0, 3.0, 4.0]));

    [Fact]
    public void TryFitAdjustsEvolvableConstantsAndRebuildsTheExpression()
    {
        double[] x = [-2.0, -1.0, 0.0, 1.0, 2.0];
        double[] targets = [-1.0, 1.0, 3.0, 5.0, 7.0];
        var data = new RegressionData(new DataFrame([Series<double>.FromOwnedArray("x", x)]), Series<double>.FromOwnedArray("y", targets));
        var expression = (Parameter(0.25) * Variable("x") + Parameter(-0.5)).Build();

        var success = NumericParameterFitter.TryFit(expression, data, 100, out var fittedExpression, out var failure, TestContext.Current.CancellationToken);

        success.ShouldBeTrue();
        fittedExpression.ShouldNotBeNull();
        failure.ShouldBeNull();
        fittedExpression.ShouldNotBeSameAs(expression);
        var predictions = ExpressionInterpreter.Interpret(fittedExpression.Compile(optimize: false), data.Inputs);
        predictions.ShouldBe(targets, tolerance: 1e-8);
    }

    [Fact]
    public void TryFitAdjustsAnInputFreeConstantToEveryTargetRow()
    {
        double[] targets = [1.0, 2.0, 3.0, 4.0, 5.0];
        var data = new RegressionData(new DataFrame([new Series<double>("unused", new double[targets.Length])]), new Series<double>("y", targets));
        var expression = Parameter(-1.0).Build();

        var success = NumericParameterFitter.TryFit(expression, data, 100, out var fittedExpression, out var failure, TestContext.Current.CancellationToken);

        success.ShouldBeTrue();
        fittedExpression.ShouldNotBeNull();
        failure.ShouldBeNull();
        ExpressionInterpreter.Interpret(fittedExpression.Compile(optimize: false), data.Inputs).ShouldBe([3.0, 3.0, 3.0, 3.0, 3.0], tolerance: 1e-8);
    }

    [Fact]
    public void TryFitLeavesFixedConstantsUnchanged()
    {
        double[] x = [-2.0, -1.0, 0.0, 1.0, 2.0];
        var targets = x.Select(value => 10.0 + (3.0 * value)).ToArray();
        var data = new RegressionData(new DataFrame([new Series<double>("x", x)]), new Series<double>("y", targets));
        var expression = (Constant(10.0) + Parameter(0.5) * Variable("x")).Build();
        var fixedConstant = expression.RootPoint.Child(0).Node;

        NumericParameterFitter.TryFit(expression, data, 100, out var fittedExpression, TestContext.Current.CancellationToken).ShouldBeTrue();

        fittedExpression.ShouldNotBeNull();
        fittedExpression.RootPoint.Child(0).Node.ShouldBeSameAs(fixedConstant);
        ExpressionInterpreter.Interpret(fittedExpression.Compile(optimize: false), data.Inputs).ShouldBe(targets, tolerance: 1e-8);
    }

    [Fact]
    public void RepeatedFittingDoesNotModifyTheSourceExpression()
    {
        double[] x = [-2.0, -1.0, 0.0, 1.0, 2.0];
        var targets = x.Select(value => 2.0 * value).ToArray();
        var data = new RegressionData(new DataFrame([new Series<double>("x", x)]), new Series<double>("y", targets));
        var expression = (Parameter(0.5) * Variable("x")).Build();

        NumericParameterFitter.TryFit(expression, data, 100, out var first, TestContext.Current.CancellationToken).ShouldBeTrue();
        NumericParameterFitter.TryFit(expression, data, 100, out var second, TestContext.Current.CancellationToken).ShouldBeTrue();

        first.ShouldNotBeNull();
        second.ShouldNotBeNull();
        expression.RootPoint.Child(0).Node.ShouldBeAssignableTo<ExpressionNode<double>>().Value.ShouldBe(0.5);
        ExpressionInterpreter.Interpret(first.Compile(optimize: false), data.Inputs).ShouldBe(targets, tolerance: 1e-8);
        ExpressionInterpreter.Interpret(second.Compile(optimize: false), data.Inputs).ShouldBe(targets, tolerance: 1e-8);
    }

    [Fact]
    public void TryFitPreservesASuccessfulNonFiniteResult()
    {
        var data = new RegressionData(new DataFrame([new Series<double>("unused", [1.0, 2.0])]), new Series<double>("y", [0.0, 0.0]));
        var expression = (Parameter(0.0) / Constant(0.0)).Build();

        var success = NumericParameterFitter.TryFit(expression, data, 10, out var fittedExpression, out var failure, TestContext.Current.CancellationToken);

        success.ShouldBeTrue();
        fittedExpression.ShouldNotBeNull();
        failure.ShouldBeNull();
        ExpressionInterpreter.Interpret(fittedExpression.Compile(optimize: false), data.Inputs).ShouldAllBe(value => double.IsNaN(value));
    }

    [Fact]
    public void TryFitReturnsTheOriginalExpressionWhenMaximumIterationsIsZero()
    {
        var data = new RegressionData(new DataFrame([new Series<double>("x", [1.0])]), new Series<double>("y", [1.0]));
        var expression = Sqrt(Variable("unbound") + Parameter(1.0)).Build();

        var success = NumericParameterFitter.TryFit(expression, data, 0, out var fittedExpression, out var failure, TestContext.Current.CancellationToken);

        success.ShouldBeTrue();
        fittedExpression.ShouldBeSameAs(expression);
        failure.ShouldBeNull();
    }

    [Fact]
    public void TryFitPreservesAMacroAroundAFittedParameter()
    {
        double[] x = [-2.0, -1.0, 0.0, 1.0, 2.0];
        var targets = x.Select(value => 1.0 / (1.0 + Math.Exp(-1.5 * value))).ToArray();
        var data = new RegressionData(new DataFrame([new Series<double>("x", x)]), new Series<double>("y", targets));
        var expression = Sigmoid(Parameter(0.2) * Variable("x")).Build();

        NumericParameterFitter.TryFit(expression, data, 100, out var fittedExpression, TestContext.Current.CancellationToken).ShouldBeTrue();

        fittedExpression.ShouldNotBeNull();
        fittedExpression.Root.Symbol.ShouldBeSameAs(Symbols.Sigmoid);
        expression.RootPoint.Child(0).Child(0).Node.ShouldBeAssignableTo<ExpressionNode<double>>().Value.ShouldBe(0.2);
        ExpressionInterpreter.Interpret(fittedExpression.Compile(optimize: false), data.Inputs).ShouldBe(targets, tolerance: 1e-8);
    }

    [Fact]
    public void TryFitTreatsReferenceSharedConstantsAtDifferentPathsAsIndependentParameters()
    {
        double[] x = [-2.0, -1.0, 0.0, 1.0, 2.0];
        var targets = x.Select(value => (2.0 * value) + (3.0 * value * value)).ToArray();
        var data = new RegressionData(new DataFrame([new Series<double>("x", x)]), new Series<double>("y", targets));
        var symbol = Symbols.Parameter();
        var sharedConstant = symbol.CreateNode(0.25);
        var variable = Variable("x").Build().Root;
        var linearTerm = Symbols.Multiplication.CreateNode(sharedConstant, variable);
        var squaredVariable = Symbols.Multiplication.CreateNode(variable, variable);
        var quadraticTerm = Symbols.Multiplication.CreateNode(sharedConstant, squaredVariable);
        var expression = ExpressionTree.FromNode(Symbols.Addition.CreateNode(linearTerm, quadraticTerm));

        NumericParameterFitter.TryFit(expression, data, 100, out var fittedExpression, TestContext.Current.CancellationToken).ShouldBeTrue();

        fittedExpression.ShouldNotBeNull();
        var linearConstant = fittedExpression.RootPoint.Child(0).Child(0).Node.ShouldBeAssignableTo<ExpressionNode<double>>();
        var quadraticConstant = fittedExpression.RootPoint.Child(1).Child(0).Node.ShouldBeAssignableTo<ExpressionNode<double>>();
        linearConstant.ShouldNotBeSameAs(quadraticConstant);
        linearConstant.Value.ShouldBe(2.0, 1e-8);
        quadraticConstant.Value.ShouldBe(3.0, 1e-8);
        sharedConstant.Value.ShouldBe(0.25);
        ExpressionInterpreter.Interpret(fittedExpression.Compile(optimize: false), data.Inputs).ShouldBe(targets, tolerance: 1e-8);
    }

    [Fact]
    public void FitReportsMissingExpressionVariable()
    {
        var data = new RegressionData(new DataFrame([new Series<double>("x", [1.0])]), new Series<double>("y", [1.0]));
        var expression = (Variable("missing") + Parameter(1.0)).Build();

        var exception = Should.Throw<ArgumentException>(() => NumericParameterFitter.Fit(expression, data, 100, TestContext.Current.CancellationToken));

        exception.ParamName.ShouldBe("data");
        exception.Message.ShouldContain("missing");
    }

    [Fact]
    public void DetailedTryFitReportsAnInputMismatch()
    {
        var data = new RegressionData(new DataFrame([new Series<double>("x", [1.0])]), new Series<double>("y", [1.0]));
        var expression = (Variable("missing") + Parameter(1.0)).Build();

        var success = NumericParameterFitter.TryFit(expression, data, 100, out var fittedExpression, out var failure, TestContext.Current.CancellationToken);

        success.ShouldBeFalse();
        fittedExpression.ShouldBeNull();
        failure.ShouldBe(new NumericParameterFittingFailure.InputMismatch(["Column 'missing' is missing."]));
    }

    [Fact]
    public void ConvenienceTryFitReturnsFalseForAnInputMismatch()
    {
        var data = new RegressionData(new DataFrame([new Series<double>("x", [1.0])]), new Series<double>("y", [1.0]));
        var expression = (Variable("missing") + Parameter(1.0)).Build();

        var success = NumericParameterFitter.TryFit(expression, data, 100, out var fittedExpression, TestContext.Current.CancellationToken);

        success.ShouldBeFalse();
        fittedExpression.ShouldBeNull();
    }

    [Fact]
    public void FitNamesEveryUnsuitableColumn()
    {
        var data = new RegressionData(new DataFrame([new Series<string>("x", ["a"])]), new Series<double>("y", [1.0]));
        var expression = (Variable("x") * Parameter(1.0) + Variable("missing")).Build();

        var exception = Should.Throw<ArgumentException>(() => NumericParameterFitter.Fit(expression, data, 100, TestContext.Current.CancellationToken));

        exception.ParamName.ShouldBe("data");
        exception.Message.ShouldContain("Column 'x' has elements of type String, but a formula reads only Float64, Int32, Boolean and Category.");
        exception.Message.ShouldContain("Column 'missing' is missing.");
    }

    [Fact]
    public void FitReportsNumericalOptimizationFailure()
    {
        var data = new RegressionData(new DataFrame([new Series<double>("x", [1.0])]), new Series<double>("y", [1.0]));
        var expression = (Constant(1.0) / Parameter(0.0)).Build();

        var exception = Should.Throw<InvalidOperationException>(() => NumericParameterFitter.Fit(expression, data, 10, TestContext.Current.CancellationToken));

        exception.Message.ShouldStartWith("Numeric parameter fitting failed:");
    }

    [Fact]
    public void DetailedTryFitReportsNumericalOptimizationFailure()
    {
        var data = new RegressionData(new DataFrame([new Series<double>("x", [1.0])]), new Series<double>("y", [1.0]));
        var expression = (Constant(1.0) / Parameter(0.0)).Build();

        var success = NumericParameterFitter.TryFit(expression, data, 10, out var fittedExpression, out var failure, TestContext.Current.CancellationToken);

        success.ShouldBeFalse();
        fittedExpression.ShouldBeNull();
        failure.ShouldBeOfType<NumericParameterFittingFailure.NumericalOptimization>().Failure.Message.ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public void ConvenienceTryFitReturnsFalseForNumericalOptimizationFailure()
    {
        var data = new RegressionData(new DataFrame([new Series<double>("x", [1.0])]), new Series<double>("y", [1.0]));
        var expression = (Constant(1.0) / Parameter(0.0)).Build();

        var success = NumericParameterFitter.TryFit(expression, data, 10, out var fittedExpression, TestContext.Current.CancellationToken);

        success.ShouldBeFalse();
        fittedExpression.ShouldBeNull();
    }

    [Fact]
    public void TryFitRejectsInvalidArgumentsBeforeAnIdentityShortcut()
    {
        var nonEmptyData = new RegressionData(new DataFrame([new Series<double>("x", [1.0])]), new Series<double>("y", [1.0]));
        var emptyData = new RegressionData(new DataFrame([new Series<double>("x", [])]), new Series<double>("y", []));
        var expression = Constant(1.0).Build();

        Should.Throw<ArgumentOutOfRangeException>(() => NumericParameterFitter.TryFit(expression, nonEmptyData, -1, out _)).ParamName.ShouldBe("maximumIterations");
        Should.Throw<ArgumentException>(() => NumericParameterFitter.TryFit(expression, emptyData, 10, out _, out _)).ParamName.ShouldBe("data");
    }

    [Fact]
    public void TryFitPropagatesCancellationBeforeAnIdentityShortcut()
    {
        var data = new RegressionData(new DataFrame([new Series<double>("x", [1.0])]), new Series<double>("y", [1.0]));
        var expression = Constant(1.0).Build();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        Should.Throw<OperationCanceledException>(() => NumericParameterFitter.TryFit(expression, data, 10, out _, out _, cancellation.Token));
    }

    [Fact]
    public void TryFitReturnsTheSameExpressionWhenThereAreNoEvolvableConstants()
    {
        var data = new RegressionData(new DataFrame([new Series<double>("x", [1.0])]), new Series<double>("y", [1.0]));
        var expression = Sqrt(Variable("unbound")).Build();

        NumericParameterFitter.TryFit(expression, data, 100, out var fittedExpression, TestContext.Current.CancellationToken).ShouldBeTrue();

        fittedExpression.ShouldBeSameAs(expression);
    }

    // y = 3 x. The best slope lies outside the bounds, so no fitted expression results.
    [Fact]
    public void TryFit_ReportsAResultOutsideTheBoundsAsAFailure()
    {
        var data = new RegressionData(new DataFrame([new Series<double>("x", [1.0, 2.0])]), new Series<double>("y", [3.0, 6.0]));
        var expression = (Parameter("slope", 0.5, maximum: 2.0) * Variable("x")).Build();

        NumericParameterFitter.TryFit(expression, data, 100, out var fitted, out var failure, TestContext.Current.CancellationToken).ShouldBeFalse();

        fitted.ShouldBeNull();
        failure.ShouldBeOfType<NumericParameterFittingFailure.NumericalOptimization>().Failure.Message.ShouldContain("slope");
        expression.GetParameter<double>("slope").Value.ShouldBe(0.5);
        // The same data within the bounds.
        NumericParameterFitter.Fit((Parameter("slope", 0.5, maximum: 4.0) * Variable("x")).Build(), data, 100, TestContext.Current.CancellationToken)
            .GetParameter<double>("slope").Value.ShouldBe(3.0, 1e-8);
    }

    // y = 3 x + 1 with a fixed offset of 1 and a factor of 1 that stays an integer, so the slope is 3.
    [Fact]
    public void TryFit_LeavesIntegersAndNumbersWithEqualBoundsUnchanged()
    {
        var data = new RegressionData(new DataFrame([new Series<double>("x", [1.0, 2.0, 3.0])]), new Series<double>("y", [4.0, 7.0, 10.0]));
        var expression = (Parameter(1) * Parameter(0.5) * Variable("x") + Parameter(1.0, minimum: 1.0, maximum: 1.0)).Build();

        var fitted = NumericParameterFitter.Fit(expression, data, 100, TestContext.Current.CancellationToken);

        fitted.GetParameters<int>().GetValues().ShouldBe([1]);
        fitted.GetParameters<double>()[0].Value.ShouldBe(3.0, 1e-8);
        fitted.GetParameters<double>()[1].Value.ShouldBe(1.0);
    }

    [Fact]
    public void TryFit_WithoutANumberToChangeReturnsTheExpressionItself()
    {
        var data = new RegressionData(new DataFrame([new Series<double>("x", [1.0])]), new Series<double>("y", [4.0]));
        var expression = (Parameter(1) * Variable("x") + Parameter(1.0, minimum: 1.0, maximum: 1.0)).Build();

        NumericParameterFitter.Fit(expression, data, 100, TestContext.Current.CancellationToken).ShouldBeSameAs(expression);
    }

    [Fact]
    public void CreateExceptionReportsTheSymbolAndOperationOfACompilationFailure()
    {
        var expression = Sqrt(Variable("x")).Build();
        var failure = new NumericParameterFittingFailure.Compilation(
            new ExpressionCompilationFailure(expression.Root.Symbol, Operation.Sqrt));

        var exception = NumericParameterFitter.CreateException(failure, "data").ShouldBeOfType<NotSupportedException>();

        exception.Message.ShouldContain(expression.RootPoint.Node.Symbol.Name);
        exception.Message.ShouldContain(nameof(Operation.Sqrt));
    }

    // A fitted number influences the operand of each named operation. Two of them are inside of others.
    [Theory]
    [InlineData("floor(param(1.5) * x)", "floor", "Floor")]
    [InlineData("param(1.5) * toFloat64(toInt32(param(1.5) * x))", "toInt32", "ToInt32")]
    [InlineData("param(1.5) * x + toFloat64(toBoolean(param(2)))", "toBoolean", "ToBoolean")]
    [InlineData("where(greater(x, param(0.5)), param(1.5) * x, param(2))", "greater", "Greater")]
    [InlineData("where(isNaN(param(2) * x), fixed(1), x)", "isNaN", "IsNaN")]
    [InlineData("toFloat64(argMax(param(2) * vector))", "argMax", "ArgMax")]
    [InlineData("sign(param(2) * x) + where(x, x, x)", "sign", "Sign")]
    public void Fit_NamesTheOperationWithoutADerivative(string formula, string symbol, string operation)
    {
        var expression = InfixExpressionParser.Parse(formula);

        var message = Should.Throw<NotSupportedException>(() => NumericParameterFitter.Fit(expression, TypedData, 10, TestContext.Current.CancellationToken)).Message;

        message.ShouldContain($"'{symbol}'");
        message.ShouldContain($"'{operation}'");
    }

    // Each formula has the form p * f + q, in which the known part f contains no fitted number, and y = 2 * f - 1.
    [Theory]
    [InlineData("mean(vector)", new[] { 2.0, 0.0, 4.0, -1.0 })]
    [InlineData("toFloat64(flag)", new[] { 1.0, 0.0, 0.0, 1.0 })]
    [InlineData("count", new[] { 3.0, 1.0, 0.0, -2.0 })]
    [InlineData("floor(x)", new[] { 0.0, -2.0, 1.0, 2.0 })]
    [InlineData("toFloat64(toInt32(x))", new[] { 0.0, -1.0, 1.0, 2.0 })]
    [InlineData("where(less(x, fixed(1)), x, fixed(1))", new[] { 0.5, -1.5, 1.0, 1.0 })]
    [InlineData("toFloat64(argMax(vector))", new[] { 1.0, 0.0, 1.0, 0.0 })]
    [InlineData("(fixed(int(2)) * fixed(int(3))) * x", new[] { 3.0, -9.0, 9.0, 12.0 })]
    [InlineData("negate(param(k, int(3))) * x", new[] { -1.5, 4.5, -4.5, -6.0 })]
    public void Fit_AcceptsEveryOperationInAPartWithoutAFittedNumber(string part, double[] values)
    {
        var data = new RegressionData(TypedData.Inputs, new Series<double>("y", values.Select(value => (2.0 * value) - 1.0)));

        var fitted = NumericParameterFitter.Fit(InfixExpressionParser.Parse($"param(p, 0.5) * {part} + param(q, 0.5)"), data, 50, TestContext.Current.CancellationToken);

        fitted.GetParameter<double>("p").Value.ShouldBe(2.0, 1e-8);
        fitted.GetParameter<double>("q").Value.ShouldBe(-1.0, 1e-8);
    }

    // The fitted numbers are p = 2 and q = -1.
    [Theory]
    [InlineData("where(greater(x, fixed(0)), param(p, 0.5) * x, param(q, 0.5))", new[] { 1.0, -1.0, 3.0, 4.0 })]
    [InlineData("where(flag, param(q, 0.5), param(p, 0.5) * x)", new[] { -1.0, -3.0, 3.0, -1.0 })]
    [InlineData("mean(param(p, 0.5) * vector + param(q, 0.5))", new[] { 3.0, -1.0, 7.0, -3.0 })]
    [InlineData("dot(vector + param(q, 0.5), vector) * param(p, 0.5)", new[] { 12.0, 4.0, 52.0, 24.0 })]
    [InlineData("sum(where(greater(vector, fixed(0)), param(p, 0.5) * vector, param(q, 0.5)))", new[] { 8.0, 1.0, 16.0, 1.0 })]
    [InlineData("if(greater(x, fixed(0)), param(p, 0.5) * x, param(q, 0.5))", new[] { 1.0, -1.0, 3.0, 4.0 })]
    [InlineData("if(flag, param(q, 0.5), param(p, 0.5) * x)", new[] { -1.0, -3.0, 3.0, -1.0 })]
    public void Fit_GoesThroughSelectionsAndArrays(string formula, double[] y)
    {
        var data = new RegressionData(TypedData.Inputs, new Series<double>("y", y));

        var fitted = NumericParameterFitter.Fit(InfixExpressionParser.Parse(formula), data, 100, TestContext.Current.CancellationToken);

        fitted.GetParameter<double>("p").Value.ShouldBe(2.0, 1e-6);
        fitted.GetParameter<double>("q").Value.ShouldBe(-1.0, 1e-6);
    }

    // Each branch gives a number or an array with one element, which a reduction or a sum then needs in every row. p = 2, q = -1
    [Theory]
    [InlineData("mean(if(greater(x, fixed(0)), param(p, 0.5), one))", new[] { 2.0, 2.0, 2.0, 2.0 })]
    [InlineData("param(q, 0.5) * x + sum(if(greater(x, fixed(0)), param(p, 0.5), one))", new[] { 1.5, 3.5, 0.5, 0.0 })]
    [InlineData("dot(if(flag, param(p, 0.5), one), one)", new[] { 2.0, 4.0, 9.0, 8.0 })]
    [InlineData("sum(if(flag, if(greater(x, fixed(1)), param(p, 0.5), one), param(q, 0.5)) + one)", new[] { 2.0, 1.0, 2.0, 6.0 })]
    public void Fit_RepeatsANumberInAnArrayWithOneElement(string formula, double[] y)
    {
        var data = new RegressionData(TypedData.Inputs, new Series<double>("y", y));

        var fitted = NumericParameterFitter.Fit(InfixExpressionParser.Parse(formula), data, 100, TestContext.Current.CancellationToken);

        fitted.GetParameter<double>("p").Value.ShouldBe(2.0, 1e-6);
        if (formula.Contains("param(q"))
            fitted.GetParameter<double>("q").Value.ShouldBe(-1.0, 1e-6);
    }

    [Theory]
    [InlineData("param(1.5) * vector", "Float64[2]")]
    [InlineData("param(1.5) * one", "Float64[1]")]
    public void Fit_ReportsAResultThatIsNotOneNumberPerRow(string formula, string type)
    {
        var expression = InfixExpressionParser.Parse(formula);

        NumericParameterFitter.TryFit(expression, TypedData, 10, out _, out var failure, TestContext.Current.CancellationToken).ShouldBeFalse();

        failure.ShouldBeOfType<NumericParameterFittingFailure.UnsuitableResult>().Type.ToString().ShouldBe(type);
        Should.Throw<NotSupportedException>(() => NumericParameterFitter.Fit(expression, TypedData, 10, TestContext.Current.CancellationToken)).Message.ShouldContain(type);
    }

    // The product leaves the range of an int, so the formula has no value, whatever the fitted number is.
    [Fact]
    public void TryFit_ReportsAnOverflowOfAPartWithoutAFittedNumber()
    {
        var expression = InfixExpressionParser.Parse("param(1.5) * (count * fixed(int(2147483647)))");

        NumericParameterFitter.TryFit(expression, TypedData, 10, out _, out var failure, TestContext.Current.CancellationToken).ShouldBeFalse();

        failure.ShouldBeOfType<NumericParameterFittingFailure.NumericalOptimization>().Failure.Message.ShouldContain("Multiply");
    }

    [Theory]
    [InlineData("fixed(int(2)) * param(1.5) * x")]
    [InlineData("param(1.5) * x * sqrt(fixed(int(4)))")]
    [InlineData("param(1.5) * x / (fixed(int(1)) / param(k, int(2)))")]
    public void Fit_AcceptsIntegersAmongDoubles(string formula)
    {
        var data = new RegressionData(new DataFrame([new Series<double>("x", [1.0, 2.0])]), new Series<double>("y", [6.0, 12.0]));

        var fitted = NumericParameterFitter.Fit(InfixExpressionParser.Parse(formula), data, 50, TestContext.Current.CancellationToken);

        fitted.GetParameters<double>()[0].Value.ShouldBe(3.0, 1e-8);
    }

    // The method leaves the choice of a branch open until the fit, and only one row uses q.
    [Fact]
    public void Fit_CalculatesMethodsAndBranchesTogether()
    {
        var square = Symbols.Function("square", x => x * x, derivative: x => 2.0 * x);
        var isOdd = Symbols.Function("isOdd", (int count) => count % 2 != 0);
        var whenOdd = square.Call(Parameter("p", 1.0) * Variable("x"));
        var expression = If(isOdd.Call(Variable("count")), whenOdd, Parameter("q", 0.5) * Variable("x")).Build();
        var data = new RegressionData(TypedData.Inputs, new Series<double>("y", [1.0, 9.0, -1.5, -2.0]));

        var fitted = NumericParameterFitter.Fit(expression, data, 100, TestContext.Current.CancellationToken);

        fitted.GetParameter<double>("p").Value.ShouldBe(2.0, 1e-6);
        fitted.GetParameter<double>("q").Value.ShouldBe(-1.0, 1e-6);
    }

    [Fact]
    public void Fit_NeedsADerivativeOnlyWhereAFittedNumberMatters()
    {
        var custom = Symbols.Function("custom", x => x * x);
        var x = Variable("x");
        var data = new RegressionData(TypedData.Inputs, new Series<double>("y", [0.5, 4.5, 4.5, 8.0])); // 2 * x²

        var fitted = NumericParameterFitter.Fit(
            (Parameter("a", 0.5) * custom.Call(x)).Build(), data, 50, TestContext.Current.CancellationToken);
        fitted.GetParameter<double>("a").Value.ShouldBe(2.0, 1e-8);

        var influenced = (x + custom.Call(Parameter("a", 0.5) * x)).Build();
        NumericParameterFitter.TryFit(influenced, data, 50, out _, TestContext.Current.CancellationToken).ShouldBeFalse();
        Should.Throw<NotSupportedException>(() => NumericParameterFitter.Fit(influenced, data, 50, TestContext.Current.CancellationToken))
            .Message.ShouldBe(
                "A fitted parameter influences the input of function 'custom', which has no derivative. State it with derivative or backward.");
    }

    // The first failure is in a part without a fitted number, the second in the method and the third in its derivative.
    [Fact]
    public void Fit_PassesOnTheExceptionOfAMethod()
    {
        var known = Symbols.Function("known", new Func<double, double>(_ => throw new TimeoutException()));
        var value = Symbols.Function("value", new Func<double, double>(_ => throw new TimeoutException()), derivative: _ => 1.0);
        var slope = Symbols.Function("slope", x => x, derivative: _ => throw new TimeoutException());
        var product = Parameter(0.5) * Variable("x");

        ShouldPassOn(Parameter(0.5) * known.Call(Variable("x")));
        ShouldPassOn(value.Call(product));
        ShouldPassOn(slope.Call(product));

        static void ShouldPassOn(ExpressionDraft formula) =>
            Should.Throw<TimeoutException>(
                () => NumericParameterFitter.TryFit(formula.Build(), TypedData, 10, out _, TestContext.Current.CancellationToken));
    }

    // The function never uses its argument, so no value of the parameter changes the prediction.
    [Fact]
    public void TryFit_WhenTheCalculationNeverReadsTheParameter_ReturnsTheSameInstance()
    {
        var data = new RegressionData(new DataFrame([new Series<double>("x", [0.0, 1.0])]), new Series<double>("target", [3.0, 4.0]));
        var one = Symbols.Define("one", x => Constant(1.0));
        var expression = one.Call(Parameter(2.0) * Variable("missing")).Build();

        NumericParameterFitter.TryFit(expression, data, 10, out var fitted, TestContext.Current.CancellationToken).ShouldBeTrue();

        fitted.ShouldBeSameAs(expression);
    }
}
