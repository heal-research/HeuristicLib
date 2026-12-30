using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression.Execution;

public sealed class SymbolicExpressionCompilerTests
{
    [Fact]
    public void Compile_LowersNodesWithoutSymbolMetadata()
    {
        var symbol = Symbols.Parameter(new UniformDoubleDistribution(10, 20), perturbation: new ResampleInitialNumericPerturbation());
        var expression = (Variable("x0") + Parameter(symbol, 12.0)).Build();

        var compiled = expression.Compile(optimize: false);

        compiled.TraversePostOrder().Select(node => node.Operation).ShouldBe([Operation.Variable, Operation.Constant, Operation.Add]);
        expression.EvaluateSingleRow(("x0", 3.0)).ShouldBe(15.0);
    }

    [Fact]
    public void Compile_ExpandsMacroOnlyInCompiledExpression()
    {
        var expression = Sigmoid(Variable("x0")).Build();

        expression.Length.ShouldBe(2);
        expression.Compile(optimize: false).ToInfixString().ShouldBe("(1 / (1 + exp(negate(x0))))");
    }

    [Fact]
    public void Compile_FoldsFixedAndEvolvableConstants()
    {
        var fixedExpression = (Constant(2.0) + Constant(3.0)).Build();
        var evolvableExpression = (Parameter(2.0) + Parameter(3.0)).Build();

        fixedExpression.Compile().ToInfixString().ShouldBe("5");
        evolvableExpression.Compile().ToInfixString().ShouldBe("5");
        fixedExpression.Compile().ShouldBe(evolvableExpression.Compile());
        GetConstants(evolvableExpression.Compile()).ShouldBe([5.0]);
    }

    [Fact]
    public void Compile_FoldsMixedConstants()
    {
        var compiled = (Constant(1.0) + Parameter(2.0)).Build().Compile();

        GetConstants(compiled).ShouldBe([3.0]);
    }

    [Fact]
    public void Compile_FoldsExtendedNumericOperations()
    {
        Sin(Constant(Math.PI / 2.0)).Build().Compile().ToInfixString().ShouldBe("1");
        Abs(Constant(-3.0)).Build().Compile().ToInfixString().ShouldBe("3");
        Square(Constant(-3.0)).Build().Compile().ToInfixString().ShouldBe("9");
        Cube(Constant(-2.0)).Build().Compile().ToInfixString().ShouldBe("-8");
        CubeRoot(Constant(-8.0)).Build().Compile().ToInfixString().ShouldBe("-2");
        Power(Constant(9.0), Constant(0.5)).Build().Compile().ToInfixString().ShouldBe("3");
        Root(Constant(32.0), Constant(2.5)).Build().Compile().ToInfixString().ShouldBe("4");
        GetConstants(AnalyticQuotient(Constant(6.0), Constant(Math.Sqrt(3.0))).Build().Compile())[0]
            .ShouldBe(3.0, tolerance: 1e-12);
    }

    [Fact]
    public void Compile_FoldsConstantsIntoOnePayload()
    {
        var compiled = ((Constant(2.0) + Constant(3.0)) * Variable("x0")).Build().Compile();

        compiled.ToInfixString().ShouldBe("(5 * x0)");
        GetConstants(compiled).ShouldBe([5.0]);
    }

    [Fact]
    public void Compile_MacroSymbolEmitsMultipleBuiltInOpcodesWithoutExpandingTheTree()
    {
        var expression = Sigmoid(Variable("x0")).Build();

        expression.Length.ShouldBe(2);
        expression.EvaluateSingleRow(("x0", 0.0)).ShouldBe(0.5);
        expression.Compile(optimize: false).ToInfixString().ShouldBe("(1 / (1 + exp(negate(x0))))");
    }

    [Fact]
    public void Compile_ExternalMacroSymbolCanEmitMultipleBuiltInOpcodes()
    {
        var expression = Apply(new ScaleSymbol(), 2.0, Variable("x0")).Build();

        expression.Compile(optimize: false).ToInfixString().ShouldBe("(x0 * 2)");
    }

    [Fact]
    public void Compile_InternsRepeatedVariablesByName()
    {
        var compiled = (Variable("x0") + Variable("x0")).Build().Compile(optimize: false);

        compiled.VariableReferenceCount.ShouldBe(1);
        compiled.GetInstruction(0).PayloadIndex.ShouldBe(0);
        compiled.GetInstruction(1).PayloadIndex.ShouldBe(0);
    }

    [Fact]
    public void Compile_EliminatesConstantIdentityOperations()
    {
        ((Variable("x0") + Constant(0.0)) * Constant(1.0)).Build().Compile().ToInfixString().ShouldBe("x0");
        ((Variable("x0") + Parameter(0.0)) * Parameter(1.0)).Build().Compile().ToInfixString().ShouldBe("x0");
    }

    [Fact]
    public void Compile_EliminatesLeftIdentityBeforeComplexRightOperand()
    {
        var product = Variable("x0") * Variable("x1");

        (Constant(0.0) + product).Build().Compile().ToInfixString().ShouldBe("(x0 * x1)");
        (Constant(1.0) * product).Build().Compile().ToInfixString().ShouldBe("(x0 * x1)");
    }

    // Adding zero turns -0 into 0, so removing the addition keeps the sign that the division then exposes.
    [Theory]
    [InlineData(true, double.NegativeInfinity)]
    [InlineData(false, double.PositiveInfinity)]
    public void Compile_RemovingAnAdditionOfZeroKeepsTheSignOfNegativeZero(bool optimize, double expected)
    {
        var expression = (Constant(1.0) / (Variable("x") + Constant(0.0))).Build();

        expression.Compile(optimize).EvaluateSingleRow(("x", -0.0)).ShouldBe(expected);
    }

    [Fact]
    public void Compile_DoesNotApplyUnsafeAnnihilatorOrDivisionRewrites()
    {
        (Variable("x0") * Constant(0.0)).Build().Compile().ToInfixString().ShouldBe("(x0 * 0)");
        (Constant(0.0) / Variable("x0")).Build().Compile().ToInfixString().ShouldBe("(0 / x0)");
        (Variable("x0") / Variable("x0")).Build().Compile().ToInfixString().ShouldBe("(x0 / x0)");
    }

    [Fact]
    public void Compile_CanDisableOptimization()
    {
        var expression = ((Constant(2.0) + Constant(3.0)) * (Variable("x0") + Constant(0.0))).Build();

        expression.Compile(optimize: false).ToInfixString().ShouldBe("((2 + 3) * (x0 + 0))");
        expression.Compile(optimize: true).ToInfixString().ShouldBe("(5 * x0)");
    }

    [Fact]
    public void Compile_OptimizedAndUnoptimizedExpressionsEvaluateIdentically()
    {
        var expression = ((Constant(2.0) + Constant(3.0)) * (Variable("x0") + Constant(0.0)) / Constant(1.0)).Build();
        var optimized = expression.Compile(optimize: true);
        var unoptimized = expression.Compile(optimize: false);

        foreach (var x0 in new[] { -2.0, 0.0, 4.5, double.PositiveInfinity, double.NaN })
        {
            var data = new DataFrame([Series<double>.FromOwnedArray("x0", [x0])]);
            ExpressionInterpreter.Interpret(optimized, data)[0].ShouldBe(ExpressionInterpreter.Interpret(unoptimized, data)[0]);
        }
    }

    [Fact]
    public void CompiledExpression_CanBeRetainedAndEvaluatedRepeatedly()
    {
        var compiled = (Variable("x0") + Constant(2.0)).Build().Compile();
        var first = new DataFrame([Series<double>.FromOwnedArray("x0", [1.0, 2.0])]);
        var second = new DataFrame([Series<double>.FromOwnedArray("x0", [3.0, 4.0])]);

        ExpressionInterpreter.Interpret(compiled, first).ShouldBe([3.0, 4.0]);
        ExpressionInterpreter.Interpret(compiled, second).ShouldBe([5.0, 6.0]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Compile_KeepsConstantsThatDifferOnlyInTheSignOfZero(bool optimize)
    {
        // The first term adds the constant 0 to the pool. The second one divides by -0 and must stay negative.
        var expression = (Variable("x") * Constant(0.0) + Variable("x") / Constant(-0.0)).Build();

        expression.Compile(optimize).EvaluateSingleRow(("x", 1.0)).ShouldBe(double.NegativeInfinity);
    }

    [Fact]
    public void Compile_SharesNaNConstants()
    {
        var expression = (Variable("x") * Constant(double.NaN) + Variable("y") * Constant(double.NaN)).Build();

        var payloadIndices = Enumerable.Range(0, 7)
            .Select(expression.Compile().GetInstruction)
            .Where(instruction => instruction.Operation == Operation.Constant)
            .Select(instruction => instruction.PayloadIndex);

        payloadIndices.ShouldBe([0, 0]);
    }

    private static double[] GetConstants(CompiledExpression expression)
    {
        var constants = new List<double>();
        foreach (var node in expression.TraversePostOrder().Where(node => node.Operation == Operation.Constant))
        {
            node.TryGetConstantValue(out var value).ShouldBeTrue();
            constants.Add(value);
        }

        return [.. constants];
    }

    private sealed record ScaleSymbol() : Symbol<double>("scale", 1)
    {
        protected override double CreateValue(IRandomNumberGenerator random) => 1.0;

        protected override void Emit(ExpressionNode<double> node, IExpressionEmitter emitter)
        {
            emitter.EmitChild(0);
            emitter.EmitConstant(node.Value);
            emitter.EmitOperation(Operation.Multiply);
        }
    }
}
