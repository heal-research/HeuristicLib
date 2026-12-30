using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression;

public sealed class NumericParameterFitterTests
{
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
    public void FitReportsAnIncompatibleExpressionVariableType()
    {
        var data = new RegressionData(new DataFrame([new Series<int>("x", [1])]), new Series<double>("y", [1.0]));
        var expression = (Variable("x") + Parameter(1.0)).Build();

        var exception = Should.Throw<ArgumentException>(() => NumericParameterFitter.Fit(expression, data, 100, TestContext.Current.CancellationToken));

        exception.ParamName.ShouldBe("data");
        exception.Message.ShouldContain("Column 'x' must have one Float64 per row, but has one Int32 per row.");
    }

    [Fact]
    public void FitReportsAVariableWithAnArrayPerRow()
    {
        var data = new RegressionData(new DataFrame([Series.FromRows("x", [[1.0]])]), new Series<double>("y", [1.0]));
        var expression = (Variable("x") + Parameter(1.0)).Build();

        var exception = Should.Throw<ArgumentException>(() => NumericParameterFitter.Fit(expression, data, 100, TestContext.Current.CancellationToken));

        exception.ParamName.ShouldBe("data");
        exception.Message.ShouldContain("Column 'x' must have one Float64 per row, but has a Float64 array of shape [1] per row.");
    }

    [Fact]
    public void FitNamesEveryUnsuitableColumn()
    {
        var data = new RegressionData(new DataFrame([new Series<int>("x", [1])]), new Series<double>("y", [1.0]));
        var expression = (Variable("x") * Parameter(1.0) + Variable("missing")).Build();

        var exception = Should.Throw<ArgumentException>(() => NumericParameterFitter.Fit(expression, data, 100, TestContext.Current.CancellationToken));

        exception.ParamName.ShouldBe("data");
        exception.Message.ShouldContain("'x'");
        exception.Message.ShouldContain("'missing'");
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

    // No expression can currently produce a compilation failure, because every opcode carrying arity metadata has a
    // differentiation rule. The mapping is still reachable from a constructed failure, and stays covered for the first
    // operation that arrives without one.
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
