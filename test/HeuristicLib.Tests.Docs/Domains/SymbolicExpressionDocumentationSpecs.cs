using HEAL.HeuristicLib.Encodings.SymbolicExpressions;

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
        var replacementNode = InfixExpressionParser.Parse("x2").Root;

        #region edit-expression
        var point = tree.RootPoint.Child(0);
        var edited = tree.Replace(point, replacementNode);

        // Equivalent convenience form.
        var editedFromPoint = point.ReplaceWith(replacementNode);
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
            maximumLength: 15, maximumDepth: 4, operations: Symbols.MinimalOperations, variables: ["x0", "x1"]);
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
}
