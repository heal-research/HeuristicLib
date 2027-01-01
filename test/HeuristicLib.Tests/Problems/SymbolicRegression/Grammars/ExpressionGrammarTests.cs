using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression;

public sealed class ExpressionGrammarTests
{
    private static readonly Nonterminal Model = new("model");
    private static readonly Nonterminal Input = new("input");

    private static readonly ExpressionGrammar LogGrammar = new(Model,
    [
        Model.Produces(Model + Model),
        Model.Produces(Log(Input)),
        Model.Produces(Input, weight: 3),
        .. Input.ProducesAny(Variable("x"), Variable("y"))
    ]);

    [Theory]
    [InlineData("x", true)]
    [InlineData("log(x)", true)]
    [InlineData("log(x) + (y + log(y))", true)]
    [InlineData("log(2)", false)]
    [InlineData("log(x + y)", false)]
    [InlineData("log(log(x))", false)]
    [InlineData("z", false)]
    [InlineData("2", false)]
    public void Contains_LogarithmsOverVariables(string formula, bool isContained)
    {
        LogGrammar.Contains(InfixExpressionParser.Parse(formula)).ShouldBe(isContained);
    }

    [Fact]
    public void GetMatchingNonterminals_ListsEachOnceAndNoInnerParts()
    {
        LogGrammar.GetMatchingNonterminals(InfixExpressionParser.Parse("x")).ShouldBe([Model, Input]);
        LogGrammar.GetMatchingNonterminals(InfixExpressionParser.Parse("x + y")).ShouldBe([Model]);
        LogGrammar.GetMatchingNonterminals(InfixExpressionParser.Parse("log(x + y)")).ShouldBeEmpty();
    }

    // The inner operation of the pattern is no formula of its own.
    [Fact]
    public void ANestedPattern_AllowsItsPartsOnlyInside()
    {
        var grammar = new ExpressionGrammar(Model, [Model.Produces(Log(Input * Constant(2.0))), Input.Produces(Variable("x"))]);

        grammar.Contains(Log(Variable("x") * Constant(2.0)).Build()).ShouldBeTrue();
        grammar.Contains((Variable("x") * Constant(2.0)).Build()).ShouldBeFalse();
        grammar.GetMatchingNonterminals((Variable("x") * Constant(2.0)).Build()).ShouldBeEmpty();
    }

    [Fact]
    public void SiblingsOfDifferentAlternatives_DoNotMix()
    {
        var grammar = new ExpressionGrammar(Model, Model.ProducesAny(Variable("a") * Variable("b"), Variable("c") * Variable("d")));

        grammar.Contains(InfixExpressionParser.Parse("a * b")).ShouldBeTrue();
        grammar.Contains(InfixExpressionParser.Parse("c * d")).ShouldBeTrue();
        grammar.Contains(InfixExpressionParser.Parse("a * d")).ShouldBeFalse();
        grammar.Contains(InfixExpressionParser.Parse("b * a")).ShouldBeFalse();
    }

    // constant: every value is another one, NaN equals NaN, and zero has a sign
    [Theory]
    [InlineData(2.0, 2.0, true)]
    [InlineData(2.0, 3.0, false)]
    [InlineData(double.NaN, double.NaN, true)]
    [InlineData(0.0, -0.0, false)]
    public void AConstant_MatchesByValue(double written, double used, bool isContained)
    {
        new ExpressionGrammar(Model, [Model.Produces(Constant(written))]).Contains(Constant(used).Build()).ShouldBe(isContained);
    }

    [Fact]
    public void AParameter_MatchesByItsDeclarationAndNeverByItsValue()
    {
        var unnamed = new ExpressionGrammar(Model, [Model.Produces(Parameter(1.0) * Variable("x"))]);
        unnamed.Contains((Parameter(7.0) * Variable("x")).Build()).ShouldBeTrue();
        unnamed.Contains((Parameter(7) * Variable("x")).Build()).ShouldBeFalse("an integer is another kind of parameter");
        unnamed.Contains((Parameter("a", 7.0) * Variable("x")).Build()).ShouldBeFalse();
        unnamed.Contains((Constant(1.0) * Variable("x")).Build()).ShouldBeFalse();

        var bounded = new ExpressionGrammar(Model, [Model.Produces(Parameter(1.0, minimum: 0.0, maximum: 2.0))]);
        bounded.Contains(Parameter(0.5, minimum: 0.0, maximum: 2.0).Build()).ShouldBeTrue();
        bounded.Contains(Parameter(0.5, minimum: 0.0, maximum: 3.0).Build()).ShouldBeFalse();
        bounded.Contains(Parameter(0.5).Build()).ShouldBeFalse();
    }

    // Two places with one name hold one shared number.
    [Fact]
    public void ANameAtTwoPlaces_IsOneSharedParameter()
    {
        var grammar = new ExpressionGrammar(Model, [Model.Produces(Parameter("a", 1.0) * Variable("x") + Parameter("a", 1.0))]);
        var shared = (Parameter("a", 4.0) * Variable("x") + Parameter("a", 4.0)).Build();

        grammar.Contains(shared).ShouldBeTrue();
        grammar.Contains((Parameter(4.0) * Variable("x") + Parameter(4.0)).Build()).ShouldBeFalse();

        var created = GrowTreeCreator.Create(RandomNumberGenerator.Create(1), new ExpressionTreeSearchSpace(5, 3, grammar: grammar));
        created.GetParameters().ShouldHaveSingleItem().Name.ShouldBe("a");
    }

    [Fact]
    public void AnElement_MatchesByItsPosition()
    {
        var grammar = new ExpressionGrammar(Model, Model.ProducesAny(Variable("v")[3], Variable("v")[^1]));

        grammar.Contains(Variable("v")[3].Build()).ShouldBeTrue();
        grammar.Contains(Variable("v")[^1].Build()).ShouldBeTrue();
        grammar.Contains(Variable("v")[2].Build()).ShouldBeFalse();
    }

    // Another way to write the same variable, as in a formula.
    [Fact]
    public void AVariableWrittenAsACall_IsTheSamePattern()
    {
        var variables = Symbols.Variable(["x", "y"]);
        var grammar = new ExpressionGrammar(Model, [Model.Produces(Apply(variables, "x"))]);

        grammar.Contains(Apply(variables, "x").Build()).ShouldBeTrue();
        grammar.Contains(Variable("x").Build()).ShouldBeTrue();
        grammar.Contains(Variable("y").Build()).ShouldBeFalse();
        GrowTreeCreator.Create(RandomNumberGenerator.Create(1), new ExpressionTreeSearchSpace(grammar: grammar)).ToInfixString().ShouldBe("x");
        Should.Throw<ArgumentException>(() => new ExpressionGrammar(Model, [Model.Produces(Apply(variables, "x")), Model.Produces(Variable("x", variables))]))
            .Message.ShouldContain("the same pattern more than once");
    }

    [Fact]
    public void Weights_ChangeNothingAboutWhatIsValid()
    {
        var reweighted = new ExpressionGrammar(LogGrammar.Start, [.. LogGrammar.Productions.Select((production, index) => production.Head.Produces(production.Pattern, 0.5 + index))]);

        reweighted.ShouldNotBe(LogGrammar);
        foreach (var node in WrittenStructure.ListFormulas([Symbols.Addition, Symbols.Logarithm, Symbols.Variable(["x", "y", "z"])], maximumLength: 6))
            reweighted.Contains(new ExpressionTree(node)).ShouldBe(LogGrammar.Contains(new ExpressionTree(node)));
    }

    [Fact]
    public void Equality_DependsOnStartAndProductions()
    {
        var same = new ExpressionGrammar(new Nonterminal("model"), [.. LogGrammar.Productions]);

        same.ShouldBe(LogGrammar);
        same.GetHashCode().ShouldBe(LogGrammar.GetHashCode());
        new ExpressionGrammar(Input, LogGrammar.Productions).ShouldNotBe(LogGrammar);
    }

    public static TheoryData<string, Production[], string> Mistakes => new()
    {
        { "no production", [Model.Produces(Log(Input))], "'input'" },
        { "no production for the start", [Input.Produces(Variable("x"))], "'model'" },
        { "a start that never ends", [Model.Produces(Log(Model))], "'model' never ends" },
        { "a circle of names", [Model.Produces(Input), Input.Produces(Model), Model.Produces(Variable("x"))], "'input'" },
        { "a name for itself", [Model.Produces(Model), Model.Produces(Variable("x"))], "'model'" },
        { "a pattern twice", [Model.Produces(Log(Variable("x"))), Model.Produces(Log(Variable("x")), weight: 2)], "'model'" },
        { "a pattern that only differs in a start", [Model.Produces(Parameter(1.0)), Model.Produces(Parameter(2.0))], "'model'" },
        { "one name for two parameters", [Model.Produces(Parameter("a", 1.0) + Parameter("a", 1))], "'a'" },
        { "a weight of zero", [Model.Produces(Variable("x"), 0.0)], "weight" },
        { "a negative weight", [Model.Produces(Variable("x"), -1.0)], "weight" },
        { "an infinite weight", [Model.Produces(Variable("x"), double.PositiveInfinity)], "weight" },
        { "no number as a weight", [Model.Produces(Variable("x"), double.NaN)], "weight" }
    };

    [Theory]
    [MemberData(nameof(Mistakes))]
    public void AMistake_IsReportedWithTheName(string mistake, Production[] productions, string expected)
    {
        Should.Throw<ArgumentException>(() => new ExpressionGrammar(Model, productions), mistake).Message.ShouldContain(expected);
    }

    [Fact]
    public void AllMistakes_AreReportedTogether()
    {
        var message = Should.Throw<ArgumentException>(() => new ExpressionGrammar(Model,
        [
            Model.Produces(Log(Input)), Model.Produces(Variable("x"), weight: -1), Model.Produces(Variable("y")), Model.Produces(Variable("y")), Model.Produces(new Nonterminal("unit"))
        ])).Message;

        message.ShouldContain("'input'");
        message.ShouldContain("'unit'");
        message.ShouldContain("weight");
        message.ShouldContain("the same pattern more than once");
    }

    public static TheoryData<Production[], string[]> MistakesWithOthers => new()
    {
        { [Model.Produces(Model + Model, weight: -1)], ["weight", "never ends"] },
        { [Model.Produces(Sin(Model)), Model.Produces(Sin(Model))], ["the same pattern more than once", "never ends"] },
        { [Model.Produces(Variable("x")), Input.Produces(Input), Input.Produces(new Nonterminal("other")), new Nonterminal("other").Produces(Input)], ["'input'", "'other'"] },
        // Two circles that do not touch, and a name that only leads to one of them.
        {
            [
                Model.Produces(Input), Input.Produces(new Nonterminal("a")), new Nonterminal("a").Produces(new Nonterminal("b")), new Nonterminal("b").Produces(new Nonterminal("a")),
                new Nonterminal("c").Produces(new Nonterminal("c"))
            ],
            ["circle: 'a', 'b'.", "circle: 'c'."]
        }
    };

    [Theory]
    [MemberData(nameof(MistakesWithOthers))]
    public void AMistake_DoesNotHideOthers(Production[] productions, string[] expected)
    {
        var message = Should.Throw<ArgumentException>(() => new ExpressionGrammar(Model, productions)).Message;

        foreach (var part in expected)
            message.ShouldContain(part);
    }

    // Twice the columns should need about twice the memory, and not four times as much.
    [Fact]
    public void ManyColumns_AreReadInLittleMemory()
    {
        Measure(100);

        ((double)Measure(4_000) / Measure(1_000)).ShouldBeLessThan(6);

        static long Measure(int count)
        {
            ExpressionDraft[] columns = [.. Enumerable.Range(0, count).Select(i => Variable($"x{i}"))];
            var before = GC.GetAllocatedBytesForCurrentThread();
            _ = new ExpressionGrammar(Input, Input.ProducesAny(columns));
            return GC.GetAllocatedBytesForCurrentThread() - before;
        }
    }

    [Fact]
    public void AnUnreachableCategory_IsNoMistake()
    {
        var grammar = new ExpressionGrammar(Model, [Model.Produces(Variable("x")), Input.Produces(Input + Input)]);

        grammar.Contains(InfixExpressionParser.Parse("x")).ShouldBeTrue();
        GrowTreeCreator.Create(RandomNumberGenerator.Create(1), new ExpressionTreeSearchSpace(grammar: grammar)).ToInfixString().ShouldBe("x");
    }

    // The category of the second alternative never ends, so no random choice may enter it.
    [Fact]
    public void ADeadEnd_IsNeverChosen()
    {
        var endless = new Nonterminal("endless");
        var grammar = new ExpressionGrammar(Model, [Model.Produces(Log(Variable("x"))), Model.Produces(Exp(endless), weight: 100), Model.Produces(endless, weight: 100), endless.Produces(Sin(endless))]);
        var searchSpace = new ExpressionTreeSearchSpace(grammar: grammar);
        var random = RandomNumberGenerator.Create(1);

        for (var i = 0; i < 50; i++)
            GrowTreeCreator.Create(random, searchSpace).ToInfixString().ShouldBe("log(x)");
    }

    [Fact]
    public void ANonterminal_CannotBeBuilt()
    {
        var draft = Log(Input);

        Should.Throw<InvalidOperationException>(() => draft.Build()).Message.ShouldContain("'input'");
        draft.TryBuild(new ExpressionTreeSearchSpace(grammar: LogGrammar), out _).ShouldBeFalse();
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void ABlankName_IsAMistake(string name) => Should.Throw<ArgumentException>(() => new Nonterminal(name));

    // A sum of 40 variables has more than 2^39 derivations, because each sum can be written in two ways.
    [Fact]
    public void AnAmbiguousFormula_IsFoundWithoutCounting()
    {
        var grammar = new ExpressionGrammar(Model, [Model.Produces(Model + Model), Model.Produces(Input), Model.Produces(Variable("x")), Input.Produces(Model + Model), Input.Produces(Variable("x"))]);
        var random = RandomNumberGenerator.Create(0);
        var sum = Enumerable.Repeat(Variable("x").Build().Root, 40).Aggregate((first, second) => Symbols.Addition.CreateNode(random, first, second));

        grammar.Contains(new ExpressionTree(sum)).ShouldBeTrue();
    }

    // Left, right and mutual recursion, each far deeper than the stack would allow.
    [Theory]
    [InlineData("left")]
    [InlineData("right")]
    [InlineData("mutual")]
    public void ADeepFormula_IsChecked(string kind)
    {
        const int depth = 100_000;
        var grammar = new ExpressionGrammar(Model, kind switch
        {
            "left" => [Model.Produces(Model + Variable("x")), Model.Produces(Variable("x"))],
            "right" => [Model.Produces(Variable("x") + Model), Model.Produces(Variable("x"))],
            _ => [Model.Produces(Sin(Input)), Input.Produces(Cos(Model)), Model.Produces(Variable("x"))]
        });
        var random = RandomNumberGenerator.Create(0);
        var x = Variable("x").Build().Root;
        var node = x;
        for (var i = 0; i < depth; i++)
        {
            node = kind switch
            {
                "left" => Symbols.Addition.CreateNode(random, node, x),
                "right" => Symbols.Addition.CreateNode(random, x, node),
                _ => (i % 2 == 0 ? Symbols.Cosine : Symbols.Sine).CreateNode(random, node)
            };
        }

        grammar.Contains(new ExpressionTree(node)).ShouldBeTrue();
        grammar.Contains(new ExpressionTree(Symbols.Logarithm.CreateNode(random, node))).ShouldBeFalse();
    }

    // 64 categories fill one word of the sets in which they are stored.
    [Theory]
    [InlineData(63)]
    [InlineData(64)]
    [InlineData(65)]
    [InlineData(1000)]
    public void ManyCategories_AreAllDistinguished(int count)
    {
        var categories = Enumerable.Range(0, count).Select(i => new Nonterminal($"c{i}")).ToArray();
        var names = new ExpressionGrammar(categories[0], [.. categories.Select((category, i) => category.Produces(i == count - 1 ? Variable("x") : categories[i + 1]))]);
        names.GetMatchingNonterminals(Variable("x").Build()).ShouldBe(categories);

        var columns = new ExpressionGrammar(Model, [.. categories.Select(category => Model.Produces(Log(category))), .. categories.Select(category => category.Produces(Variable(category.Name)))]);
        columns.GetMatchingNonterminals(Variable($"c{count - 1}").Build()).ShouldBe([categories[^1]]);
        columns.Contains(Log(Variable($"c{count - 1}")).Build()).ShouldBeTrue();
        columns.Contains(Log(Variable($"c{count}")).Build()).ShouldBeFalse();
    }
}
