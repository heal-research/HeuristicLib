using HEAL.HeuristicLib.Tests.TestSupport;

using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression.Execution;

public sealed class SymbolicExpressionCompilerTests
{
    private static readonly FunctionSymbol Double = Symbols.Define("double", x => x + x);

    [Fact]
    public void Compile_LowersNodesWithoutSymbolMetadata()
    {
        var symbol = Symbols.Parameter(new UniformDoubleDistribution(10, 20), perturbation: new ResampleInitialNumericPerturbation());
        var expression = (Variable("x0") + Parameter(symbol, 12.0)).Build();

        var compiled = expression.Compile(optimize: false);

        compiled.TraversePostOrder().Select(node => node.Operation).ShouldBe([Operation.Variable, Operation.Constant, Operation.Add]);
        expression.EvaluateRow(("x0", 3.0)).ShouldBe(15.0);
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
        expression.EvaluateRow(("x0", 0.0)).ShouldBe(0.5);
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

        expression.Compile(optimize).EvaluateRow(("x", -0.0)).ShouldBe(expected);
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

        expression.Compile(optimize).EvaluateRow(("x", 1.0)).ShouldBe(double.NegativeInfinity);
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

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void RetainedEmitter_RejectsAllMethodsAfterCompilationEnds(bool failCompilation, bool insideFunction)
    {
        IExpressionEmitter? captured = null;
        var symbol = new CapturingSymbol(emitter => captured = emitter, failCompilation);
        var function = Symbols.Define("function", x => Apply(symbol, 0.0, x));
        var tree = (insideFunction ? function.Call(Constant(1.0)) : Apply(symbol, 0.0, Constant(1.0))).Build();

        if (failCompilation)
            Should.Throw<InvalidOperationException>(() => tree.Compile());
        else
            tree.Compile().ShouldNotBeNull();

        captured.ShouldNotBeNull();
        Should.Throw<InvalidOperationException>(() => captured.EmitConstant(1.0));
        Should.Throw<InvalidOperationException>(() => captured.EmitConstant(1));
        Should.Throw<InvalidOperationException>(() => captured.EmitConstant(true));
        Should.Throw<InvalidOperationException>(() => captured.EmitVariable("x0"));
        Should.Throw<InvalidOperationException>(() => captured.EmitOperation(Operation.Negate));
        Should.Throw<InvalidOperationException>(() => captured.EmitChild(0));

        var bodyWasCompiled = false;
        var body = Apply(new CapturingSymbol(_ => bodyWasCompiled = true, ThrowDuringEmit: false), 0.0, Constant(1.0)).Build().Root;
        Should.Throw<InvalidOperationException>(() => captured.EmitParameter(1.0, DType.Float64));
        Should.Throw<InvalidOperationException>(() => captured.EmitSharedParameter("a", DType.Float64)).Message.ShouldContain("while compiling"); // not that the name is unknown
        Should.Throw<InvalidOperationException>(() => captured.EmitLocalParameter(0, DType.Float64));
        Should.Throw<InvalidOperationException>(() => captured.EmitArgument(0));
        Should.Throw<InvalidOperationException>(() => captured.EmitBody(body));
        bodyWasCompiled.ShouldBeFalse();
    }

    // The buffers start at the size of the tree, which has only 21 nodes here.
    [Theory]
    [InlineData(false, 1799)] // per term an input, two constants and two operations, and 299 additions of the terms
    [InlineData(true, 1197)] // 300 inputs, 299 constants, as the first one is 1, 299 multiplications and 299 additions
    public void Compile_AFunctionMuchLongerThanItsTree_KeepsTheWholeFormula(bool optimize, int expectedLength)
    {
        var function = Symbols.Define("weightedSum", 20, inputs =>
        {
            var terms = Enumerable.Range(0, 300).Select(i => inputs[i % 20] * (Constant((double)i) + Constant(1.0))).ToArray();
            return terms[..^1].Reverse().Aggregate(terms[^1], (sum, term) => term + sum);
        });
        var tree = function.Call([.. Enumerable.Range(0, 20).Select(i => Variable($"x{i}"))]).Build();
        var frame = new DataFrame([.. Enumerable.Range(0, 20).Select(i => Series<double>.FromOwnedArray($"x{i}", [i + 1.0]))]);

        var compiled = tree.Compile(optimize);

        tree.Length.ShouldBe(21);
        compiled.Length.ShouldBe(expectedLength);
        compiled.VariableReferenceCount.ShouldBe(20);
        // The inputs 1 to 20 repeat 15 times: the sum of j * (20q + j) is 20 * 105 * 210 + 15 * 2870.
        ExpressionInterpreter.Interpret(compiled, frame).ShouldBe([484_050.0]);
    }

    [Fact]
    public void Compile_AfterASymbolReplacedAFailedArgument_ReadsTheParametersOfTheSameFunction()
    {
        var failing = new CapturingSymbol(_ => { }, ThrowDuringEmit: true);
        var function = Symbols.Define("function", x => Apply(new FallbackSymbol(), 5.0, x) + Parameter("a", 1.0));

        function.Call(Apply(failing, 0.0, Constant(2.0))).Build().EvaluateRow().ShouldBe(6.0);
    }

    [Fact]
    public void Compile_AfterASymbolReplacedAFailedInput_ReadsItsOtherInput()
    {
        var failing = new CapturingSymbol(_ => { }, ThrowDuringEmit: true);
        var symbol = new EmittingSymbol(arity: 2, emitter =>
        {
            try
            {
                emitter.EmitChild(0);
            }
            catch (InvalidOperationException)
            {
                emitter.EmitConstant(5.0);
            }

            emitter.EmitChild(1);
            emitter.EmitOperation(Operation.Add);
        });

        symbol.Call(Apply(failing, 0.0, Constant(2.0)), Variable("x")).Build().EvaluateRow(("x", 3.0)).ShouldBe(8.0);
    }

    // The surrounding sum has already emitted y, which the symbol must not take as an operand of its own.
    [Theory]
    [InlineData("nothing")]
    [InlineData("two values")]
    [InlineData("operand missing")]
    [InlineData("child -1")]
    [InlineData("child 1")]
    public void AWrongEmission_FailsWithTheNameOfTheSymbol(string emission)
    {
        var symbol = new EmittingSymbol(arity: 1, emitter =>
        {
            switch (emission)
            {
                case "two values":
                    emitter.EmitChild(0);
                    emitter.EmitChild(0);
                    break;
                case "operand missing":
                    emitter.EmitChild(0);
                    emitter.EmitOperation(Operation.Add);
                    break;
                case "child -1":
                    emitter.EmitChild(-1);
                    break;
                case "child 1":
                    emitter.EmitChild(1);
                    break;
            }
        });
        var expression = (Variable("y") + symbol.Call(Variable("x"))).Build();

        Should.Throw<Exception>(() => expression.Compile(optimize: true)).Message.ShouldContain("'emitting'");
        Should.Throw<Exception>(() => expression.Compile(optimize: false)).Message.ShouldContain("'emitting'");
        Should.Throw<Exception>(() => expression.CompileForFitting()).Message.ShouldContain("'emitting'");
    }

    // 19 nested calls of x + x give 2^19 variables and 2^19 - 1 additions. Each negation adds one instruction.
    // instructions: allowed up to 2^20 = 1,048,576
    [Theory]
    [InlineData(0, 1_048_575)]
    [InlineData(1, 1_048_576)]
    [InlineData(2, null)]
    public void Compile_NestedCallsOfADefinedFunction_AllowsAMillionInstructions(int negationCount, int? expectedLength)
    {
        var expression = Nest(Symbols.Negation, negationCount, Nest(Double, 19, Variable("x"))).Build();

        if (expectedLength is int length)
            expression.Compile().Length.ShouldBe(length);
        else
            Should.Throw<InvalidOperationException>(() => expression.Compile());
    }

    // Written out, each has 2^40 inputs. Folding would leave one constant, but only after 2^40 additions.
    [Theory]
    [InlineData("defined function")]
    [InlineData("defined function of a constant")]
    [InlineData("function of the user")]
    [InlineData("function of the user with a value")]
    public void Compile_FortyNestedCalls_FailBeforeTheyFillTheMemory(string kind)
    {
        var expression = kind switch
        {
            "defined function" => Nest(Double, 40, Variable("x")).Build(),
            "defined function of a constant" => Nest(Double, 40, Constant(1.0)).Build(),
            "function of the user with a value" => Enumerable.Range(0, 40)
                .Aggregate(Variable("x"), (argument, _) => Apply(new RepeatingSymbol(), 1, argument)).Build(),
            _ => Nest(new EmittingSymbol(arity: 1, EmitSumOfInputWithItself), 40, Variable("x")).Build()
        };

        var message = Should.Throw<InvalidOperationException>(() => expression.Compile()).Message;

        message.ShouldContain("length 41");
        message.ShouldContain("1048576");
        message.ShouldContain("several times");
    }

    // A balanced sum of 2^18 calls of sigmoid with 7 instructions each. All nodes of a level are one object.
    [Fact]
    public void Compile_ALargeTreeOfBuiltInFunctions_HasNoLimit()
    {
        var node = Sigmoid(Variable("x")).Build().Root;
        for (var level = 0; level < 18; level++)
            node = Symbols.Addition.CreateNode(node, node);

        ExpressionTree.FromNode(node).Compile().Length.ShouldBe((8 << 18) - 1);
    }

    [Theory]
    [InlineData(15)]
    [InlineData(16)]
    [InlineData(17)]
    public async Task Compile_HandlesVariablesAcrossLinearToDictionaryThresholdWithRollback(int variableCount)
    {
        var draft = Constant(0.0) + Variable("x0");
        for (var i = 1; i < variableCount; i++)
            draft += Variable($"x{i}");
        // Add an extra constant-folded term and repeated variable to trigger rollback and variable compaction.
        draft += (Constant(1.0) + Constant(2.0)) + Variable("x0");

        var compiled = draft.Build().Compile(optimize: true);
        compiled.VariableReferenceCount.ShouldBe(variableCount);
        compiled.GetHashCode().ShouldBe(compiled.GetHashCode());

        var series = Enumerable.Range(0, variableCount)
            .Select(i => Series<double>.FromOwnedArray($"x{i}", [i + 1.0, (i + 1.0) * 2.0]))
            .ToArray();
        var frame = new DataFrame(series);
        var expectedRow0 = 3.0 + 1.0 + Enumerable.Range(1, variableCount).Sum();
        var expectedRow1 = 3.0 + 2.0 + (2.0 * Enumerable.Range(1, variableCount).Sum());

        var token = TestContext.Current.CancellationToken;
        var tasks = Enumerable.Range(0, 4).Select(_ => Task.Run(
            () => ExpressionInterpreter.Interpret(compiled, frame), token)).ToArray();
        foreach (var result in await Task.WhenAll(tasks))
            result.ShouldBe([expectedRow0, expectedRow1]);
    }

    private static ExpressionDraft Nest(FunctionSymbol function, int count, ExpressionDraft innermost)
    {
        return Enumerable.Range(0, count).Aggregate(innermost, (argument, _) => function.Call(argument));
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

    private static void EmitSumOfInputWithItself(IExpressionEmitter emitter)
    {
        emitter.EmitChild(0);
        emitter.EmitChild(0);
        emitter.EmitOperation(Operation.Add);
    }

    private sealed record EmittingSymbol : FunctionSymbol
    {
        private readonly Action<IExpressionEmitter> emission;

        internal EmittingSymbol(int arity, Action<IExpressionEmitter> emission)
            : base("emitting", arity)
        {
            this.emission = emission;
        }

        protected override void Emit(IExpressionEmitter emitter) => emission(emitter);
    }

    private sealed record RepeatingSymbol() : Symbol<int>("repeating", 1)
    {
        protected override int CreateValue(IRandomNumberGenerator random) => 1;

        protected override void Emit(ExpressionNode<int> node, IExpressionEmitter emitter) => EmitSumOfInputWithItself(emitter);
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

    private sealed record FallbackSymbol() : Symbol<double>("fallback", 1)
    {
        protected override double CreateValue(IRandomNumberGenerator random) => 0.0;

        protected override void Emit(ExpressionNode<double> node, IExpressionEmitter emitter)
        {
            try
            {
                emitter.EmitChild(0);
            }
            catch (InvalidOperationException)
            {
                emitter.EmitConstant(node.Value);
            }
        }
    }

    private sealed record CapturingSymbol(Action<IExpressionEmitter> Capture, bool ThrowDuringEmit)
        : Symbol<double>("capture", 1)
    {
        protected override double CreateValue(IRandomNumberGenerator random) => 0.0;

        protected override void Emit(ExpressionNode<double> node, IExpressionEmitter emitter)
        {
            Capture(emitter);
            if (ThrowDuringEmit)
                throw new InvalidOperationException("Simulated emission failure.");
            emitter.EmitChild(0);
        }
    }
}
