using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.SymbolicRegression;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.Docs.Domains;

public sealed class SymbolicExpressionDocumentationSpecs
{
    [Fact]
    public void AnExpressionIsParsedAndMeasured()
    {
        #region parse-expression
        var expression = InfixExpressionParser.Parse("x0 + 2 * sin(x1)");

        Console.WriteLine($"length {expression.Length}   depth {expression.Depth}");
        #endregion parse-expression

        // The page quotes this output.
        PrintedOutput.Lines().ShouldBe(["length 6   depth 4"]);
    }

    [Fact]
    public void AnEditReturnsANewTree()
    {
        var tree = InfixExpressionParser.Parse("x0 + 2 * sin(x1)");
        var replacement = InfixExpressionParser.Parse("x2");

        #region edit-expression
        var point = tree.RootPoint.Child(0);
        var edited = tree.Replace(point, replacement);

        // Equivalent convenience form.
        var editedFromPoint = point.ReplaceWith(replacement);
        #endregion edit-expression

        edited.ToInfixString().ShouldBe("(x2 + (2 * sin(x1)))");
        editedFromPoint.ShouldBe(edited);
        tree.ToInfixString().ShouldBe("(x0 + (2 * sin(x1)))");
        edited.RootPoint.Child(1).Node.ShouldBeSameAs(tree.RootPoint.Child(1).Node);
    }

    [Fact]
    public void NumericLiteralsAreFixedOrEvolvable()
    {
        #region numeric-literals
        var allFixed = InfixExpressionParser.Parse("x0 + 2");
        var allEvolvable = InfixExpressionParser.Parse("x0 + 2", NumericLiteralInterpretation.Evolvable);
        var mixed = InfixExpressionParser.Parse("fixed(2) * x0 + param(0.5)");
        #endregion numeric-literals

        allFixed.ToInfixString(InfixConstantNotation.MarkAll).ShouldBe("(x0 + fixed(2))");
        allEvolvable.ToInfixString(InfixConstantNotation.MarkAll).ShouldBe("(x0 + param(2))");
        mixed.ToInfixString(InfixConstantNotation.MarkAll).ShouldBe("((fixed(2) * x0) + param(0.5))");
    }

    [Fact]
    public void ADraftStatesWhichNumbersAreAdjustableAndWhichAreShared()
    {
        #region write-draft
        // Needs: using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;
        var x = Variable("x");
        var y = Variable("y");
        var a = Parameter("a", 1.0);
        var offset = Parameter(0.0);

        var expression = (a * x + a * y + offset + offset + Constant(2.0)).Build();

        Console.WriteLine(expression.ToInfixString(InfixConstantNotation.MarkAll));
        #endregion write-draft

        // The page quotes this output.
        PrintedOutput.Lines().ShouldBe(["(((((param(a, 1) * x) + (param(a, 1) * y)) + param(0)) + param(0)) + fixed(2))"]);
        expression.GetParameters().Count.ShouldBe(3);
    }

    [Fact]
    public void AdjustableNumbersAreReadAndChanged()
    {
        var expression = (Parameter("a", 1.0) * Variable("x") + Parameter(0.0)).Build();

        #region change-parameters
        var steeper = expression.WithParameter("a", 2.0);

        var values = expression.GetParameters<double>().GetValues(); // [1, 0]
        values[1] = 5.0;
        var shifted = expression.WithParameterValues(values);
        #endregion change-parameters

        steeper.ToInfixString().ShouldBe("((2 * x) + 0)");
        shifted.ToInfixString().ShouldBe("((1 * x) + 5)");
    }

    [Fact]
    public void AFunctionIsComposedInOneLine()
    {
        #region define-gaussian
        var gaussian = Symbols.Define("gaussian", x => Exp(Negate(Square(x))));
        #endregion define-gaussian

        gaussian.ShouldBe(Symbols.Gaussian);
        InfixExpressionParser.TryParse("gaussian(x)", out _).ShouldBeFalse();
        InfixExpressionParser.TryParse("sigmoid(x)", out _).ShouldBeTrue();
    }

    [Fact]
    public void AFunctionIsComposedFromOtherSymbols()
    {
        #region define-function
        var peak = Symbols.Define("peak", x =>
        {
            var distance = (x - Parameter("mean", 0.0)) / Parameter("width", 1.0, minimum: 0.01);
            return Exp(Constant(-0.5) * Square(distance));
        });

        var expression = (peak.Call(Variable("x")) + peak.Call(Variable("x"))).Build();
        var secondPeak = expression.RootPoint.Child(1);
        var moved = expression.WithParameter(secondPeak, "mean", 3.0);
        #endregion define-function

        moved.ToInfixString().ShouldBe("(peak(x, 0, 1) + peak(x, 3, 1))");
    }

    [Fact]
    public void AFunctionWritesItsOwnInstructions()
    {
        #region call-custom-function
        var softplus = new SoftplusSymbol();
        var expression = softplus.Call(Variable("x")).Build();
        #endregion call-custom-function

        var data = new DataFrame([Series<double>.FromOwnedArray("x", [0.0])]);

        expression.ToInfixString().ShouldBe("softplus(x)");
        ExpressionInterpreter.Interpret(expression.Compile(), data)[0].ShouldBe(Math.Log(2.0), 1e-15);
        ExpressionMetrics.Complexity.Evaluate(expression).ShouldBe(4.0);
    }

    [Theory]
    [InlineData("x0 +", true), InlineData("x0 + 1", false)]
    public void InvalidInputIsReportedWithoutAnException(string text, bool isReported)
    {
        var reported = new List<string>();

        #region try-parse
        if (!InfixExpressionParser.TryParse(text, out var expression))
        {
            ReportInvalidInput(text);
        }
        #endregion try-parse

        reported.ShouldBe(isReported ? [text] : []);
        (expression is null).ShouldBe(isReported);

        void ReportInvalidInput(string input) => reported.Add(input);
    }

    [Fact]
    public void ASearchSpaceRestrictsWhatIsParsed()
    {
        var searchSpace = new ExpressionTreeSearchSpace(
            maximumLength: 15, maximumDepth: 4,
            symbols: [.. Symbols.MinimalOperations, Symbols.Variable(["x0", "x1"]), Symbols.Parameter()]);
        const string text = "x0 * x1";

        #region parse-in-search-space
        var expression = InfixExpressionParser.Parse(text, searchSpace);
        #endregion parse-in-search-space

        searchSpace.Contains(expression).ShouldBeTrue();
        Should.Throw<FormatException>(() => InfixExpressionParser.Parse("x0 * unknown", searchSpace));
        Should.Throw<FormatException>(() => InfixExpressionParser.Parse("sin(x0)", searchSpace));
    }

    [Fact]
    public void MarkedConstantsSurviveARoundTrip()
    {
        var expression = InfixExpressionParser.Parse("fixed(2) * x0 + param(0.5)");

        #region round-trip
        var marked = expression.ToInfixString(InfixConstantNotation.MarkAll);
        var reparsed = InfixExpressionParser.Parse(marked);
        #endregion round-trip

        reparsed.ToInfixString(InfixConstantNotation.MarkAll).ShouldBe(marked);
        expression.ToInfixString().ShouldBe("((2 * x0) + 0.5)");
        Reformat(InfixConstantNotation.MarkParameters, NumericLiteralInterpretation.Fixed).ShouldBe(marked);
        Reformat(InfixConstantNotation.MarkFixedConstants, NumericLiteralInterpretation.Evolvable).ShouldBe(marked);

        string Reformat(InfixConstantNotation notation, NumericLiteralInterpretation interpretation) =>
            InfixExpressionParser.Parse(expression.ToInfixString(notation), interpretation).ToInfixString(InfixConstantNotation.MarkAll);
    }

    [Fact]
    public void AnExpressionIsFormattedForFourLanguages()
    {
        var expression = InfixExpressionParser.Parse("x0 + 2 * sin(x1)");

        #region format-expression
        Console.WriteLine($"infix   {expression.ToInfixString()}");
        Console.WriteLine($"csharp  {expression.ToCSharpString()}");
        Console.WriteLine($"python  {expression.ToPythonString()}");
        Console.WriteLine($"latex   {expression.ToLatexString()}");
        #endregion format-expression

        // The page quotes this output.
        PrintedOutput.Lines().ShouldBe([
            "infix   (x0 + (2 * sin(x1)))",
            "csharp  (x0 + (2.0 * Math.Sin(x1)))",
            "python  (x0 + (2.0 * math.sin(x1)))",
            @"latex   (\mathrm{x0} + (2 \cdot \sin\left(\mathrm{x1}\right)))"
        ]);
    }

    [Fact]
    public void QuotedIdentifiersUseBackticks()
    {
        InfixExpressionParser.Parse("`sensor value` + 1").ToInfixString().ShouldBe("(`sensor value` + 1)");
        InfixExpressionParser.Parse("`sensor ``A```").ToInfixString().ShouldBe("`sensor ``A```");
    }

    #region custom-function
    private sealed record SoftplusSymbol() : FunctionSymbol("softplus", arity: 1)
    {
        // log(1 + exp(x)), with the operands of every operation before it
        protected override void Emit(IExpressionEmitter emitter)
        {
            emitter.EmitConstant(1.0);
            emitter.EmitChild(0);
            emitter.EmitOperation(Operation.Exp);
            emitter.EmitOperation(Operation.Add);
            emitter.EmitOperation(Operation.Log);
        }

        // Optional. The default is 1 plus the scores of the inputs.
        public override double ScoreComplexity(ReadOnlySpan<ComplexityInput> inputs) => Math.Pow(2.0, inputs[0].Score);
    }
    #endregion custom-function
}
