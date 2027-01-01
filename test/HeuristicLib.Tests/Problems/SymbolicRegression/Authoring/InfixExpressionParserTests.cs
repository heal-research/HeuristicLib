using System.Globalization;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression.Authoring;

public sealed class InfixExpressionParserTests
{
    [Fact]
    public void Parse_RespectsPrecedenceAndAssociativity()
    {
        var expression = InfixExpressionParser.Parse("x + 2 * y - z ^ 2 ^ 3");

        expression.ToInfixString().ShouldBe("((x + (2 * y)) - pow(z, pow(2, 3)))");
    }

    [Fact]
    public void Parse_HandlesUnaryOperatorsAndFunctions()
    {
        var expression = InfixExpressionParser.Parse("-x^2 + sqrt(abs(y))");

        expression.ToInfixString().ShouldBe("(negate(pow(x, 2)) + sqrt(abs(y)))");
    }

    // Precedence of Python's ** operator: an exponent may carry signs, which cover the power that follows them.
    [Theory]
    [InlineData("2^-x", "pow(2, negate(x))")]
    [InlineData("2^+x", "pow(2, x)")]
    [InlineData("2^--x", "pow(2, negate(negate(x)))")]
    [InlineData("2^-x^2", "pow(2, negate(pow(x, 2)))")]
    [InlineData("2^-2^x", "pow(2, negate(pow(2, x)))")]
    [InlineData("2^-x*y", "(pow(2, negate(x)) * y)")]
    [InlineData("2^(-x)", "pow(2, negate(x))")]
    [InlineData("x^-2", "pow(x, -2)")]
    [InlineData("-x^2", "negate(pow(x, 2))")]
    [InlineData("-x^-y", "negate(pow(x, negate(y)))")]
    [InlineData("x-2^-1", "(x - pow(2, -1))")]
    public void Parse_AcceptsASignedExponent(string text, string expected)
    {
        InfixExpressionParser.Parse(text).ToInfixString().ShouldBe(expected);
    }

    [Theory]
    [InlineData("x^")]
    [InlineData("x^-")]
    [InlineData("x^*y")]
    public void Parse_RejectsAMissingExponent(string text)
    {
        Should.Throw<FormatException>(() => InfixExpressionParser.Parse(text));
    }

    [Fact]
    public void Parse_DistinguishesFixedAndEvolvableConstants()
    {
        var expression = InfixExpressionParser.Parse("2 + param(-3.5)");

        expression.Root.GetChild(0).Symbol.ShouldBe(Symbols.Constant(2.0));
        expression.Root.GetChild(1).Symbol.ShouldBeOfType<ParameterSymbol<double>>();
        expression.Root.GetChild(1).ShouldBeAssignableTo<ExpressionNode<double>>().Value.ShouldBe(-3.5);
    }

    [Fact]
    public void Parse_KeepsSignedAndNonFiniteLiteralsAsSingleConstantNodes()
    {
        var expression = InfixExpressionParser.Parse("-2 + fixed(-Infinity)");

        expression.Length.ShouldBe(3);
        expression.Root.GetChild(0).Symbol.ShouldBe(Symbols.Constant(-2.0));
        expression.Root.GetChild(1).Symbol.ShouldBe(Symbols.Constant(double.NegativeInfinity));
        expression.ToInfixString(InfixConstantNotation.MarkAll)
            .ShouldBe("(fixed(-2) + fixed(-Infinity))");
    }

    [Theory]
    [InlineData("param(NaN)")]
    [InlineData("param(Infinity)")]
    [InlineData("param(-Infinity)")]
    public void Parse_RejectsANonFiniteParameter(string text)
    {
        Should.Throw<FormatException>(() => InfixExpressionParser.Parse(text));
    }

    [Fact]
    public void Parse_HandlesQuotedVariableNames()
    {
        var expression = InfixExpressionParser.Parse("`sensor value` + 1");

        expression.Root
            .GetChild(0).ShouldBeAssignableTo<ExpressionNode<string>>()
            .Value.ShouldBe("sensor value");
        expression.ToInfixString().ShouldBe("(`sensor value` + 1)");
    }

    [Fact]
    public void Parse_RoundTripsEscapedVariableNamesFromTheInfixFormatter()
    {
        var original = ExpressionDraft.Variable("sensor `A`").Build();

        var parsed = InfixExpressionParser.Parse(original.ToInfixString());

        parsed.Root.ShouldBeAssignableTo<ExpressionNode<string>>()
            .Value.ShouldBe("sensor `A`");
        original.ToInfixString().ShouldBe("`sensor ``A```");
    }

    [Theory]
    [InlineData("nan")]
    [InlineData("Infinity")]
    public void Parse_TreatsQuotedSpecialNumbersAsVariableNames(string name)
    {
        var expression = InfixExpressionParser.Parse($"`{name}`");

        expression.Root.ShouldBeAssignableTo<ExpressionNode<string>>()
            .Value.ShouldBe(name);
    }

    [Theory]
    [InlineData("fixed")]
    [InlineData("param")]
    public void Parse_TreatsQuotedConstantMarkersAsCustomOperations(string name)
    {
        var operation = Symbols.Define(name, input => ExpressionDraft.Negate(input));
        var variable = new VariableSymbol(["x"]);
        var searchSpace = new ExpressionTreeSearchSpace(3, 2, [operation, variable]);
        var expression = operation.Call(ExpressionDraft.Variable("x", variable)).Build(searchSpace);

        var formatted = expression.ToInfixString();
        var parsed = InfixExpressionParser.Parse(formatted, searchSpace);

        formatted.ShouldBe($"`{name}`(x)");
        parsed.ShouldBe(expression);
    }

    [Fact]
    public void Parse_BindsSymbolsFromTheSearchSpace()
    {
        var variable = new VariableSymbol(["x"]);
        var constant = Symbols.Parameter();
        var pi = Symbols.Constant(Math.PI, "pi");
        var custom = Symbols.Define("custom", input => ExpressionDraft.Negate(input));
        var searchSpace = new ExpressionTreeSearchSpace(
            maximumLength: 10,
            maximumDepth: 5,
            [Symbols.Addition, custom, variable, constant, pi]);

        var expression = InfixExpressionParser.Parse("custom(x) + pi + param(2)", searchSpace);

        expression.TraversePreOrder().Select(node => node.Symbol).ShouldBe([
            Symbols.Addition,
            Symbols.Addition,
            custom,
            variable,
            pi,
            constant
        ]);
    }

    [Fact]
    public void Parse_RejectsAnAmbiguousIdentifier()
    {
        var searchSpace = new ExpressionTreeSearchSpace(
            maximumLength: 1,
            maximumDepth: 1,
            [new VariableSymbol(["pi"]), Symbols.Constant(Math.PI, "pi")]);

        Should.Throw<FormatException>(() => InfixExpressionParser.Parse("pi", searchSpace));
    }

    [Fact]
    public void Parse_RejectsInvalidSyntaxAndUnknownFunctions()
    {
        Should.Throw<FormatException>(() => InfixExpressionParser.Parse("x +"));
        Should.Throw<FormatException>(() => InfixExpressionParser.Parse("unknown(x)"));
    }

    [Fact]
    public void Parse_ReportsTheSyntaxErrorLocationWithoutExposingParlot()
    {
        var exception = Should.Throw<FormatException>(() => InfixExpressionParser.Parse("x +\n* y"));

        exception.Message.ShouldContain("line 1");
        exception.Message.ShouldContain("column 2");
        exception.InnerException.ShouldBeNull();
    }

    [Fact]
    public void Parse_RejectsSymbolsThatAreNotInTheSearchSpace()
    {
        var searchSpace = new ExpressionTreeSearchSpace(
            maximumLength: 3,
            maximumDepth: 2,
            [Symbols.Addition, new VariableSymbol(["x"])]);

        Should.Throw<FormatException>(() => InfixExpressionParser.Parse("sin(x)", searchSpace));
        Should.Throw<FormatException>(() => InfixExpressionParser.Parse("x + y", searchSpace));
    }

    [Fact]
    public void TryParse_ReturnsTheParsedExpressionOrFalse()
    {
        InfixExpressionParser.TryParse("x + 2", out var expression).ShouldBeTrue();
        expression.ShouldNotBeNull().ToInfixString().ShouldBe("(x + 2)");

        InfixExpressionParser.TryParse("x +", out expression).ShouldBeFalse();
        expression.ShouldBeNull();
        InfixExpressionParser.TryParse("unknown(x)", out expression).ShouldBeFalse();
        expression.ShouldBeNull();
    }

    [Fact]
    public void TryParse_ReturnsFalseWhenTheExpressionCannotBindToTheSearchSpace()
    {
        var searchSpace = new ExpressionTreeSearchSpace(
            maximumLength: 3,
            maximumDepth: 2,
            [Symbols.Addition, new VariableSymbol(["x"])]);

        InfixExpressionParser.TryParse("x + y", searchSpace, out var expression).ShouldBeFalse();
        expression.ShouldBeNull();
    }

    [Fact]
    public void TryParse_RejectsExpressionsOutsideTheSearchSpaceLimits()
    {
        var searchSpace = new ExpressionTreeSearchSpace(
            maximumLength: 2,
            maximumDepth: 1,
            [Symbols.Addition, new VariableSymbol(["x"])]);

        InfixExpressionParser.TryParse("x + x", searchSpace, out var expression).ShouldBeFalse();
        expression.ShouldBeNull();
        Should.Throw<FormatException>(() => InfixExpressionParser.Parse("x + x", searchSpace)).Message.ShouldContain("at most 2");
    }

    [Fact]
    public void AVeryLongSum_IsRejectedInsteadOfEndingTheProcess()
    {
        var text = string.Join('+', Enumerable.Repeat("x", 100_000));

        InfixExpressionParser.TryParse(text, out var expression).ShouldBeFalse();
        expression.ShouldBeNull();
        Should.Throw<FormatException>(() => InfixExpressionParser.Parse(text)).Message.ShouldContain("nested too deeply");
    }

    [Fact]
    public void TryParseDraft_ReturnsTheDraftOrFalse()
    {
        InfixExpressionParser.TryParseDraft("x + 2", out var draft).ShouldBeTrue();
        draft.ShouldNotBeNull().Build().ToInfixString().ShouldBe("(x + 2)");

        InfixExpressionParser.TryParseDraft("x +", out draft).ShouldBeFalse();
        draft.ShouldBeNull();
    }

    [Fact]
    public void Parse_UsesTheConfiguredInterpretationForBareNumericLiterals()
    {
        var fixedExpression = InfixExpressionParser.Parse("2");
        var evolvableExpression = InfixExpressionParser.Parse(
            "2",
            NumericLiteralInterpretation.Evolvable);

        fixedExpression.Root.Symbol.ShouldBeOfType<ConstantSymbol<double>>();
        evolvableExpression.Root.Symbol.ShouldBeOfType<ParameterSymbol<double>>();
    }

    [Fact]
    public void Parse_ExplicitConstantKindsOverrideTheBareLiteralInterpretation()
    {
        var expression = InfixExpressionParser.Parse(
            "fixed(1) + param(2)",
            NumericLiteralInterpretation.Evolvable);

        expression.Root.GetChild(0).Symbol.ShouldBeOfType<ConstantSymbol<double>>();
        expression.Root.GetChild(1).Symbol.ShouldBeOfType<ParameterSymbol<double>>();
    }

    [Fact]
    public void Parse_RoundTripsAnnotatedConstantKinds()
    {
        var expression = (ExpressionDraft.Parameter(2.0) + ExpressionDraft.Constant(3.0)).Build();

        InfixExpressionParser.Parse(
                expression.ToInfixString(InfixConstantNotation.MarkParameters))
            .ShouldBe(expression);
        InfixExpressionParser.Parse(
                expression.ToInfixString(InfixConstantNotation.MarkFixedConstants),
                NumericLiteralInterpretation.Evolvable)
            .ShouldBe(expression);
        InfixExpressionParser.Parse(
                expression.ToInfixString(InfixConstantNotation.MarkAll))
            .ShouldBe(expression);
    }

    [Theory]
    [InlineData("negate(x)")]
    [InlineData("exp(x)")]
    [InlineData("sin(x)")]
    [InlineData("cos(x)")]
    [InlineData("tan(x)")]
    [InlineData("tanh(x)")]
    [InlineData("log(x)")]
    [InlineData("sqrt(x)")]
    [InlineData("abs(x)")]
    [InlineData("square(x)")]
    [InlineData("cube(x)")]
    [InlineData("cbrt(x)")]
    [InlineData("pow(x, 2)")]
    [InlineData("root(x, 2)")]
    [InlineData("aq(x, y)")]
    [InlineData("sigmoid(x)")]
    public void Parse_RoundTripsMaintainedFunctions(string text)
    {
        var expression = InfixExpressionParser.Parse(text);

        InfixExpressionParser.Parse(expression.ToInfixString()).ShouldBe(expression);
    }

    // The composed functions need no search space either.
    [Fact]
    public void Parse_FindsEveryBuiltInFunctionByItsName()
    {
        var functions = Symbols.BuiltInFunctions.Where(symbol => char.IsLetter(symbol.Name[0])).ToArray();
        functions.Length.ShouldBeGreaterThan(70);

        foreach (var function in functions)
        {
            var arguments = string.Join(", ", new[] { "x", "y", "z" }.Take(function.Arity));
            var expression = InfixExpressionParser.Parse($"{function.Name}({arguments})");

            expression.Root.Symbol.ShouldBe(function);
            expression.ToInfixString().ShouldBe($"{function.Name}({arguments})");
            InfixExpressionParser.Parse($"{function.Name.ToUpperInvariant()}({arguments})").ShouldBe(expression);
        }
    }

    // Only the parenthesis makes a name a function.
    [Theory]
    [InlineData("(max(values) + max)", "(max(values) + _max)")]
    [InlineData("(min - minimum(min, x))", "(_min - Math.Min(_min, x))")]
    public void Parse_AcceptsAVariableNamedLikeAFunction(string text, string csharp)
    {
        var expression = InfixExpressionParser.Parse(text);

        expression.ToInfixString().ShouldBe(text);
        expression.ToCSharpString().ShouldBe(csharp);
    }

    [Fact]
    public void Parse_RoundTripsBacktickQuotedCustomOperationAndVariableNames()
    {
        var operation = Symbols.Define("moving average", input => ExpressionDraft.Negate(input));
        var variable = new VariableSymbol(["sensor `A`"]);
        var searchSpace = new ExpressionTreeSearchSpace(3, 2, [operation, variable]);
        var expression = operation.Call(ExpressionDraft.Variable("sensor `A`", variable)).Build(searchSpace);

        var formatted = expression.ToInfixString();
        var parsed = InfixExpressionParser.Parse(formatted, searchSpace);

        formatted.ShouldBe("`moving average`(`sensor ``A```)");
        parsed.ShouldBe(expression);
    }

    // The parser reads only ASCII letters and digits without backticks.
    [Theory]
    [InlineData("π")]
    [InlineData("ä")]
    [InlineData("größe")]
    [InlineData("x１")] // full-width digit
    [InlineData("x٣")] // Arabic-Indic digit
    [InlineData("_é")]
    [InlineData("$x")]
    public void Parse_RoundTripsNamesWithOtherThanAsciiLetters(string name)
    {
        var function = Symbols.Define(name, x => x + ExpressionDraft.Constant(1.0));
        var constant = Symbols.Constant(2.0, name);
        var space = new ExpressionTreeSearchSpace(10, 5, [function, constant, Symbols.Variable([$"{name}2"]), Symbols.Parameter(name, 2.0), .. Symbols.MinimalOperations]);
        var expression = (function.Call(ExpressionDraft.Variable($"{name}2")) * ExpressionDraft.Parameter(name, 3.0) + ExpressionDraft.Constant(constant)).Build(space);

        var text = expression.ToInfixString(InfixConstantNotation.MarkAll);

        text.ShouldBe($"((`{name}`(`{name}2`) * param(`{name}`, 3)) + fixed(`{name}`, 2))");
        InfixExpressionParser.Parse(text, space).ShouldBe(expression);
    }

    [Theory]
    [InlineData("param(INT(2))", "param(int(2))")]
    [InlineData("fixed(n, Int(2))", "fixed(n, int(2))")]
    public void Parse_IgnoresTheCaseOfTheIntegerMarker(string text, string expected)
    {
        InfixExpressionParser.Parse(text).ToInfixString(InfixConstantNotation.MarkAll).ShouldBe(expected);
    }

    [Fact]
    public void Parse_HandlesNumericEdgeCasesIndependentlyOfTheCurrentCulture()
    {
        var previousCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-AT");
            var expression = InfixExpressionParser.Parse("1.25e-10 + fixed(-0)");
            var constants = expression.TraversePreOrder().Select(node => node.Symbol).OfType<ConstantSymbol<double>>().ToArray();

            constants[0].Value.ShouldBe(1.25e-10);
            BitConverter.DoubleToInt64Bits(constants[1].Value).ShouldBe(BitConverter.DoubleToInt64Bits(-0.0));
            InfixExpressionParser.Parse(expression.ToInfixString(InfixConstantNotation.MarkAll))
                .ShouldBe(expression);
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
        }
    }

    [Fact]
    public void Parse_RejectsInvalidNumericLiteralInterpretation()
    {
        var invalid = (NumericLiteralInterpretation)int.MaxValue;

        Should.Throw<ArgumentOutOfRangeException>(() => InfixExpressionParser.Parse("x", invalid));
        Should.Throw<ArgumentOutOfRangeException>(() => InfixExpressionParser.TryParse("x", out _, invalid));
    }

    // A mistake of a rule or of the configuration is no text that fails to fit.
    [Fact]
    public void TryParse_LetsTheMistakesOfOthersThrough()
    {
        var space = new ExpressionTreeSearchSpace(10, 5, [Symbols.Addition, Symbols.Variable(["x"])]);
        var model = new Nonterminal("model");

        Should.Throw<InvalidOperationException>(() => InfixExpressionParser.TryParse("x", space with { Rules = [new ExpressionDraftTests.WrongRule()] }, out _))
            .Message.ShouldBe(ExpressionDraftTests.WrongRule.Mistake);
        Should.Throw<InvalidOperationException>(() => InfixExpressionParser.TryParse("x", space with { Grammar = new ExpressionGrammar(model, [model.Produces(ExpressionDraft.Variable("y"))]) }, out _))
            .Message.ShouldContain("'y'");
        InfixExpressionParser.TryParse("x + x", space with { MaximumLength = 2 }, out _).ShouldBeFalse();
    }
}
