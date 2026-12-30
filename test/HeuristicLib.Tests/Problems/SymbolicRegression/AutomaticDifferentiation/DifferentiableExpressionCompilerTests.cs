using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;
using AD = HEAL.HeuristicLib.Numerics.AutomaticDifferentiation;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression.AutomaticDifferentiation;

public sealed class DifferentiableExpressionCompilerTests
{
    [Fact]
    public void Compile_LowersEveryInitiallySupportedOperation()
    {
        var x = Variable("x");
        var expression = (Negate(x) / Constant(2.0) * Exp(x) - Log(x + Constant(2.0)) + (Sin(x) + Cos(x)) + (Tan(x / Constant(10.0)) + Tanh(x))).Build();
        double[] input = [-0.5, 0.0, 0.5];
        var data = new DataFrame([Series<double>.FromOwnedArray("x", input)]);

        var lowered = CompileSuccessfully(expression);
        using var execution = lowered.Program.CreateExecution([input], input.Length, batchCapacity: 2);
        var actual = new double[input.Length];
        execution.Evaluate([], actual);

        var expected = ExpressionInterpreter.Interpret(expression.Compile(optimize: false), data);
        actual.ShouldBe(expected, tolerance: 1e-12);
    }

    [Fact]
    public void Compile_InternsVariablesByOrdinalNameInFirstEmissionOrder()
    {
        var expression = (Variable("x1") + Variable("x0") + Variable("x1")).Build();

        var lowered = CompileSuccessfully(expression);

        lowered.Expression.ShouldBeSameAs(expression);
        lowered.VariableNames.ShouldBe(["x1", "x0"]);
        lowered.Program.InputCount.ShouldBe(2);
        lowered.Program.InstructionCount.ShouldBe(4);
    }

    [Fact]
    public void Compile_ExpandsMacroThroughSymbolEmitter()
    {
        var expression = Sigmoid(Variable("x")).Build();

        var lowered = CompileSuccessfully(expression);
        double[] input = [0.0, 1.0];
        using var execution = lowered.Program.CreateExecution([input], input.Length);
        var outputs = new double[input.Length];
        execution.Evaluate([], outputs);

        expression.Length.ShouldBe(2);
        outputs[0].ShouldBe(0.5, 1e-12);
        outputs[1].ShouldBe(1.0 / (1.0 + Math.Exp(-1.0)), 1e-12);
    }

    [Fact]
    public void Compile_ReusesAChildEmittedMoreThanOnceByAMacro()
    {
        var expression = Apply(new RepeatedProductSymbol(), 2, Constant(3.0)).Build();

        var lowered = CompileSuccessfully(expression);
        using var execution = lowered.Program.CreateExecution();
        var output = new double[1];
        execution.Evaluate([], output);

        lowered.Program.InstructionCount.ShouldBe(2);
        output[0].ShouldBe(9.0);
    }

    [Fact]
    public void Compile_MapsEvolvableConstantsToParametersAndPreservesFixedConstants()
    {
        var symbol = Symbols.Parameter();
        var expression = (Constant(1.0) + Parameter(symbol, 2.0) * Variable("x")).Build();
        double[] input = [1.0, 2.0, 3.0];

        var lowered = CompileSuccessfully(expression);
        using var execution = lowered.Program.CreateExecution([input], input.Length, batchCapacity: 2);
        var outputs = new double[input.Length];
        var jacobian = new double[input.Length];
        execution.EvaluateWithJacobian([3.0], outputs, jacobian);

        lowered.Program.ParameterCount.ShouldBe(1);
        var parameter = lowered.Parameters.ShouldHaveSingleItem();
        parameter.Declaration.ShouldBeSameAs(symbol);
        parameter.Value.ShouldBe(2.0);
        outputs.ShouldBe([4.0, 7.0, 10.0], tolerance: 1e-12);
        jacobian.ShouldBe(input, tolerance: 1e-12);
    }

    [Fact]
    public void Compile_GivesReferenceSharedOccurrencesSeparateParameters()
    {
        var symbol = Symbols.Parameter();
        var shared = symbol.CreateNode(2.0);
        var expression = ExpressionTree.FromNode(Symbols.Subtraction.CreateNode(shared, shared));

        var lowered = CompileSuccessfully(expression);
        using var execution = lowered.Program.CreateExecution();
        var output = new double[1];
        var jacobian = new double[2];
        execution.EvaluateWithJacobian([5.0, 3.0], output, jacobian);

        lowered.Parameters.ShouldBe(expression.GetParameters<double>());
        lowered.Parameters.Count.ShouldBe(2);
        output[0].ShouldBe(2.0);
        jacobian.ShouldBe([1.0, -1.0], tolerance: 1e-12);
    }

    [Fact]
    public void Compile_ReusesOneParameterWhenMacroEmitsAChildMoreThanOnce()
    {
        var symbol = Symbols.Parameter();
        var expression = Apply(new RepeatedProductSymbol(), 2, Parameter(symbol, 3.0)).Build();

        var lowered = CompileSuccessfully(expression);
        using var execution = lowered.Program.CreateExecution();
        var output = new double[1];
        var jacobian = new double[1];
        execution.EvaluateWithJacobian([4.0], output, jacobian);

        lowered.Program.ParameterCount.ShouldBe(1);
        lowered.Program.InstructionCount.ShouldBe(2);
        output[0].ShouldBe(16.0);
        jacobian[0].ShouldBe(8.0);
    }

    [Fact]
    public void Compile_OrdersParametersByFirstUseInTheCalculation()
    {
        var firstSymbol = Symbols.Parameter();
        var secondSymbol = Symbols.Parameter();
        var expression = Symbols.Define("reverseSubtract", (left, right) => right - left)
            .Call(Parameter(firstSymbol, 1.0), Parameter(secondSymbol, 2.0))
            .Build();

        var lowered = CompileSuccessfully(expression);

        lowered.CreateInitialParameterValues().ShouldBe([2.0, 1.0]);
        expression.GetParameters<double>().GetValues().ShouldBe([1.0, 2.0]);
        lowered.WithParameterValues([20.0, 10.0]).GetParameters<double>().GetValues().ShouldBe([10.0, 20.0]);
    }

    [Fact]
    public void WithParameterValuesRebuildsOccurrencesWithoutChangingTheSourceExpression()
    {
        var firstSymbol = Symbols.Parameter();
        var secondSymbol = Symbols.Parameter();
        var expression = (Parameter(firstSymbol, 1.0) + Constant(3.0) * Parameter(secondSymbol, 2.0)).Build();
        var lowered = CompileSuccessfully(expression);

        var rebuilt = lowered.WithParameterValues([10.0, 20.0]);

        rebuilt.ShouldNotBeSameAs(expression);
        GetNumericConstant(expression.RootPoint.Child(0)).Value.ShouldBe(1.0);
        GetNumericConstant(expression.RootPoint.Child(1).Child(1)).Value.ShouldBe(2.0);
        var rebuiltFirst = GetNumericConstant(rebuilt.RootPoint.Child(0));
        var rebuiltSecond = GetNumericConstant(rebuilt.RootPoint.Child(1).Child(1));
        rebuiltFirst.Value.ShouldBe(10.0);
        rebuiltSecond.Value.ShouldBe(20.0);
        rebuiltFirst.Symbol.ShouldBeSameAs(firstSymbol);
        rebuiltSecond.Symbol.ShouldBeSameAs(secondSymbol);
        rebuilt.RootPoint.Child(1).Child(0).Node.ShouldBeSameAs(expression.RootPoint.Child(1).Child(0).Node);
    }

    [Fact]
    public void WithParameterValuesRebuildsReferenceSharedOccurrencesIndependently()
    {
        var symbol = Symbols.Parameter();
        var shared = symbol.CreateNode(2.0);
        var expression = ExpressionTree.FromNode(Symbols.Addition.CreateNode(shared, shared));
        var lowered = CompileSuccessfully(expression);

        var rebuilt = lowered.WithParameterValues([10.0, 20.0]);

        GetNumericConstant(rebuilt.RootPoint.Child(0)).Value.ShouldBe(10.0);
        GetNumericConstant(rebuilt.RootPoint.Child(1)).Value.ShouldBe(20.0);
        GetNumericConstant(expression.RootPoint.Child(0)).Value.ShouldBe(2.0);
        GetNumericConstant(expression.RootPoint.Child(1)).Value.ShouldBe(2.0);
    }

    [Fact]
    public void WithParameterValuesRebuildsAnEvolvableRootConstant()
    {
        var symbol = Symbols.Parameter();
        var expression = Parameter(symbol, 2.0).Build();
        var lowered = CompileSuccessfully(expression);

        var rebuilt = lowered.WithParameterValues([5.0]);

        var rebuiltConstant = GetNumericConstant(rebuilt.RootPoint);
        rebuiltConstant.Value.ShouldBe(5.0);
        rebuiltConstant.Symbol.ShouldBeSameAs(symbol);
        GetNumericConstant(expression.RootPoint).Value.ShouldBe(2.0);
    }

    [Fact]
    public void WithParameterValuesRejectsANonFiniteParameterValue()
    {
        var expression = Parameter(2.0).Build();
        var lowered = CompileSuccessfully(expression);

        Should.Throw<ArgumentException>(() => lowered.WithParameterValues([double.NaN]));

        GetNumericConstant(expression.RootPoint).Value.ShouldBe(2.0);
    }

    [Fact]
    public void FixedOnlyExpressionHasNoParametersAndRebuildsToTheSourceExpression()
    {
        var expression = (Constant(1.0) + Constant(2.0)).Build();
        var lowered = CompileSuccessfully(expression);

        lowered.Parameters.ShouldBeEmpty();
        lowered.CreateInitialParameterValues().ShouldBeEmpty();
        lowered.WithParameterValues([]).ShouldBeSameAs(expression);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void WithParameterValuesRejectsTheWrongParameterCount(int parameterCount)
    {
        var lowered = CompileSuccessfully(Parameter(1.0).Build());

        Should.Throw<ArgumentException>(() => lowered.WithParameterValues(new double[parameterCount]));
    }

    [Fact]
    public void Compile_ThrowsWhenSymbolDoesNotEmitExactlyOneValue()
    {
        var expression = ExpressionTree.FromNode(new EmptySymbol().CreateNode(0));

        var exception = Should.Throw<InvalidOperationException>(() => DifferentiableExpressionCompiler.TryCompile(expression, out _, out _));

        exception.Message.ShouldContain("must emit exactly one value");
    }

    [Fact]
    public void Compile_PropagatesExceptionsThrownBySymbols()
    {
        var expression = ExpressionTree.FromNode(new ThrowingSymbol().CreateNode(0));

        Should.Throw<NotSupportedException>(() => DifferentiableExpressionCompiler.TryCompile(expression, out _, out _));
    }

    [Fact]
    public void DifferentiableExpressionRejectsInconsistentRetainedMappings()
    {
        var expression = Constant(1.0).Build();
        var inputBuilder = new AD.Builder();
        var inputProgram = inputBuilder.Build(inputBuilder.Input());
        var parameterBuilder = new AD.Builder();
        var parameterProgram = parameterBuilder.Build(parameterBuilder.Parameter());

        Should.Throw<ArgumentException>(() => new DifferentiableExpression(expression, inputProgram, [], [])).ParamName.ShouldBe("variableNames");
        Should.Throw<ArgumentException>(() => new DifferentiableExpression(expression, parameterProgram, [], [])).ParamName.ShouldBe("parameters");
    }

    private static DifferentiableExpression CompileSuccessfully(ExpressionTree expression)
    {
        DifferentiableExpressionCompiler.TryCompile(expression, out var differentiableExpression).ShouldBeTrue();
        return differentiableExpression;
    }

    private static ExpressionNode<double> GetNumericConstant(ExpressionPoint point) => point.Node.ShouldBeAssignableTo<ExpressionNode<double>>();

    /// <summary>Multiplies its child with itself as often as the stored count says.</summary>
    private sealed record RepeatedProductSymbol() : Symbol<int>("repeatedProduct", 1)
    {
        protected override int CreateValue(IRandomNumberGenerator random) => 2;

        protected override void Emit(ExpressionNode<int> node, IExpressionEmitter emitter)
        {
            emitter.EmitChild(0);
            for (var factor = 1; factor < node.Value; factor++)
            {
                emitter.EmitChild(0);
                emitter.EmitOperation(Operation.Multiply);
            }
        }
    }

    private sealed record EmptySymbol() : Symbol<int>("empty", 0)
    {
        protected override int CreateValue(IRandomNumberGenerator random) => 0;

        protected override void Emit(ExpressionNode<int> node, IExpressionEmitter emitter)
        {
        }
    }

    private sealed record ThrowingSymbol() : Symbol<int>("throwing", 0)
    {
        protected override int CreateValue(IRandomNumberGenerator random) => 0;

        protected override void Emit(ExpressionNode<int> node, IExpressionEmitter emitter) => throw new NotSupportedException();
    }
}
