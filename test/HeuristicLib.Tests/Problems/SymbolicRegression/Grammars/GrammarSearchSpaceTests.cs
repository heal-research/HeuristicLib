using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression;

public sealed class GrammarSearchSpaceTests
{
    private const int DrawCount = 20_000;
    private const double Tolerance = 0.015;

    private static readonly Nonterminal Model = new("model");
    private static readonly Nonterminal Input = new("input");

    private static readonly ExpressionGrammar LogGrammar = new(Model,
    [
        Model.Produces(Model + Model),
        Model.Produces(Log(Input)),
        Model.Produces(Input, weight: 3),
        .. Input.ProducesAny(Variable("x"), Variable("y"))
    ]);

    [Fact]
    public void WithoutSymbols_TheSpaceHasThoseOfTheGrammar()
    {
        var searchSpace = new ExpressionTreeSearchSpace(grammar: LogGrammar, inputs: new DataSchema([new("x"), new("y"), new("z")]));

        searchSpace.Symbols.ShouldBe([Symbols.Addition, Symbols.Logarithm, Symbols.Variable(["x", "y"])]);
        searchSpace.HasPlacementRestrictions.ShouldBeTrue();
        searchSpace.ForResult(new ExpressionType()).Grammar.ShouldBe(LogGrammar);
    }

    [Fact]
    public void WithSymbols_TheGrammarMayOnlyUseThose()
    {
        new ExpressionTreeSearchSpace(symbols: [.. Symbols.NumericOperations, Symbols.Variable(["x", "y", "z"])], grammar: LogGrammar).Grammar.ShouldBe(LogGrammar);

        var message = Should.Throw<ArgumentException>(() => new ExpressionTreeSearchSpace(symbols: [Symbols.Addition, Symbols.Variable(["x"])], grammar: LogGrammar)).Message;
        message.ShouldContain("'log'");
        message.ShouldContain("'y'");
        message.ShouldNotContain("'x'");
    }

    // The pattern without bounds also fits to the parameter with bounds, but it has a symbol of its own.
    [Fact]
    public void TheOrderOfTheSymbols_DoesNotMatter()
    {
        var grammar = new ExpressionGrammar(Model, Model.ProducesAny(Parameter(1.0) * Variable("x"), Parameter(0.5, 0.0, 1.0) + Variable("x")));
        var symbols = new ExpressionTreeSearchSpace(10, 5, grammar: grammar).Symbols;

        foreach (var list in new ValueArray<Symbol>[] { symbols, [.. symbols.Reverse()], [.. symbols, Symbols.Sine] })
        {
            var searchSpace = new ExpressionTreeSearchSpace(10, 5, list, grammar: grammar);

            searchSpace.Contains((Parameter(1.0) * Variable("x")).Build()).ShouldBeTrue();
        }

        // Without its own symbol, a pattern cannot decide between two others.
        Should.Throw<ArgumentException>(() => new ExpressionTreeSearchSpace(
            10, 5, [Symbols.Multiplication, Symbols.Variable(["x"]), Symbols.Parameter(0.5, 0.0, 1.0), Symbols.Parameter(0.5, 0.0, 2.0)],
            grammar: new ExpressionGrammar(Model, [Model.Produces(Parameter(1.0) * Variable("x"))]))).Message.ShouldContain("Several symbols");
    }

    // Only productions have weights. A with expression cannot check this, so the validation or the first use does.
    [Fact]
    public void OtherWeights_AreAMistake()
    {
        var weightedVariables = new VariableSymbol(["x", "y"], [1.0, 2.0]);
        Should.Throw<ArgumentException>(() => new ExpressionTreeSearchSpace(symbols: [Symbols.Addition, Symbols.Logarithm, weightedVariables], grammar: LogGrammar))
            .Message.ShouldContain("only its productions have weights");

        var weighted = new ExpressionTreeSearchSpace(25, 8, [(Symbols.Addition, 1.0), (Symbols.Logarithm, 2.0), (Symbols.Variable(["x", "y"]), 1.0)]) with { Grammar = LogGrammar };
        ShouldReport(weighted, "only its productions have weights");
        Should.Throw<InvalidOperationException>(() => weighted.Contains(Variable("x").Build())).Message.ShouldContain("only its productions have weights");

        (weighted with { SelectionWeights = [] }).Contains(Variable("x").Build()).ShouldBeTrue();
    }

    [Fact]
    public void AGrammarThatIsSetLater_IsCheckedLater()
    {
        var searchSpace = new ExpressionTreeSearchSpace(symbols: [Symbols.Addition, Symbols.Variable(["x", "y"])]) with { Grammar = LogGrammar };

        ShouldReport(searchSpace, "'log'");
        Should.Throw<InvalidOperationException>(() => searchSpace.Contains(Variable("x").Build())).Message.ShouldContain("'log'");
        (searchSpace with { Grammar = null }).Contains(Variable("x").Build()).ShouldBeTrue();
    }

    public static TheoryData<IOperator> Creators =>
    [
        new GrowTreeCreator(), new GrowTreeCreator { MaximumDepth = 1 }, new FullTreeCreator(), new FullTreeCreator { Depth = 1 }, new RampedHalfAndHalfTreeCreator(),
        new RampedHalfAndHalfTreeCreator { MinimumDepth = 1, MaximumDepth = 1 }, new RampedHalfAndHalfTreeCreator { MinimumDepth = 1 }, new BalancedTreeCreator(), new ProbabilisticTreeCreator()
    ];

    [Theory]
    [MemberData(nameof(Creators))]
    public void EveryCreator_ReportsAGrammarThatDoesNotFit(IOperator creator)
    {
        var searchSpace = new ExpressionTreeSearchSpace(symbols: [Symbols.Variable(["x"])]) with { Grammar = new ExpressionGrammar(Model, [Model.Produces(Variable("y"))]) };

        SearchConfigurationValidation.Validate(creator, searchSpace).Diagnostics.ShouldHaveSingleItem().Message.ShouldContain("'y'");
    }

    // Full trees only exist at the depths 1, 3, 5 and so on. Looking at all of them would never end.
    [Fact(Timeout = 20_000)]
    public async Task ADepthWithoutAFullTree_DoesNotStopTheRamp()
    {
        var searchSpace = new ExpressionTreeSearchSpace(int.MaxValue, int.MaxValue, grammar: new ExpressionGrammar(Model, Model.ProducesAny(Variable("x"), Sin(Sin(Model)))));
        var creator = new RampedHalfAndHalfTreeCreator { MinimumDepth = 1, MaximumDepth = 4 };

        var validation = await Task.Run(() => SearchConfigurationValidation.Validate(creator, searchSpace), TestContext.Current.CancellationToken);

        validation.IsValid.ShouldBeTrue();
        creator.Create(8, RandomNumberGenerator.Create(1), searchSpace).Where((_, index) => index % 2 == 0).Select(tree => tree.Depth).ShouldBe([1, 3, 1, 3]);
        SearchConfigurationValidation.Validate(new RampedHalfAndHalfTreeCreator { MinimumDepth = 2, MaximumDepth = 2 }, searchSpace).Diagnostics
            .ShouldHaveSingleItem().Message.ShouldContain("finds no depth in its range");
    }

    [Fact]
    public void AGrammarWithoutAFittingFormula_IsReportedBeforeTheRun()
    {
        var grammar = new ExpressionGrammar(Model, [Model.Produces(Log(Input) + Log(Input)), Input.Produces(Variable("x"))]);

        ShouldReport(new ExpressionTreeSearchSpace(4, 8, grammar: grammar), "needs at least 5 nodes");
        ShouldReport(new ExpressionTreeSearchSpace(25, 2, grammar: grammar), "needs a depth of more than 2");
        ShouldReport(new ExpressionTreeSearchSpace(grammar: grammar).ForResult(new ExpressionType(DType.Boolean)), "No formula of the grammar returns Boolean.");
        SearchConfigurationValidation.Validate(new GrowTreeCreator(), new ExpressionTreeSearchSpace(5, 3, grammar: grammar)).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void FindProblems_ListsWhatIsWrong()
    {
        var ordinary = new ExpressionTreeSearchSpace(25, 8, [Symbols.Sine, Symbols.Variable(["x"])]);
        ordinary.FindProblems().ShouldBeEmpty();
        (ordinary with { Rules = [Symbols.Sine.AtMost(1)] }).FindProblems().ShouldBeEmpty();

        // The grammar needs a logarithm at the depth 2.
        var searchSpace = new ExpressionTreeSearchSpace(grammar: new ExpressionGrammar(Model, [Model.Produces(Log(Variable("x")))]));
        searchSpace.FindProblems().ShouldBeEmpty();
        searchSpace.FindProblems(maximumDepth: 2).ShouldBeEmpty();
        searchSpace.FindProblems(maximumDepth: 1).ShouldBe(["A formula that returns a value needs a depth of more than 1."]);
        (searchSpace with { MaximumDepth = 1 }).FindProblems(maximumDepth: 2).ShouldHaveSingleItem().ShouldContain("more than 1");
        Should.Throw<ArgumentOutOfRangeException>(() => searchSpace.FindProblems(maximumDepth: 0));

        // The longer formula is the only one that is flat enough for the smaller depth.
        var flat = new ExpressionTreeSearchSpace(4, int.MaxValue, grammar: new ExpressionGrammar(Model, [Model.Produces(Sin(Sin(Sin(Variable("x"))))), Model.Produces((Variable("x") + Variable("x")) + (Variable("x") + Variable("x")))]));
        flat.FindProblems().ShouldBeEmpty();
        flat.FindProblems(maximumDepth: 3).ShouldBe(["A formula that returns a value needs at least 7 nodes within a depth of 3, but the maximum length is 4."]);
        (flat with { MaximumLength = 3 }).FindProblems().ShouldBe(["A formula that returns a value needs at least 4 nodes, but the maximum length is 3."]);

        // Mistakes of rules and the limits are independent of each other.
        var rule = ExpressionRule.RequireVariable("presure");
        (searchSpace with { MaximumDepth = 1, Rules = [rule] }).FindProblems().ShouldBe(
        [
            $"The rule '{rule.Description}' does not fit to the search space. No variable is called 'presure'.", "A formula that returns a value needs a depth of more than 1."
        ]);

        // Without a grammar that fits, there is nothing else to say.
        var misfit = ordinary with { Grammar = searchSpace.Grammar, Rules = [rule] };
        misfit.FindProblems().ShouldHaveSingleItem().ShouldContain("'log'");
    }

    // The grammar takes any parameter and has the one without bounds as its own, but the other one belongs to it as well.
    [Fact]
    public void ARequiredParameterWithBounds_IsNoProblem()
    {
        var bounded = Symbols.Parameter(0.5, 0.0, 1.0);
        var searchSpace = new ExpressionTreeSearchSpace(
            1, 1, [Symbols.Parameter(), bounded, Symbols.Cosine], grammar: new ExpressionGrammar(Model, [Model.Produces(Parameter(1.0))]), rules: [bounded.AtLeast(1)]);

        searchSpace.Contains(Parameter(bounded).Build()).ShouldBeTrue();
        searchSpace.FindProblems().ShouldBeEmpty();
        (searchSpace with { Rules = [Symbols.Cosine.AtLeast(1)] }).FindProblems().ShouldHaveSingleItem().ShouldContain("No formula of the search space has such an occurrence.");
    }

    [Fact]
    public void AnEmptySpace_FailsBeforeTheFirstDraw()
    {
        var builder = new ExpressionTreeSearchSpace(grammar: LogGrammar).ForResult(new ExpressionType(DType.Boolean)).GetRootPlacement().CreateBuilder();

        builder.ProjectedMinimumLength.ShouldBe(int.MaxValue);
        builder.GetAllowedSymbols(builder.Root).ShouldBeEmpty();
        builder.TryExpand(builder.Root, DummyRandomNumberGenerator.Instance).ShouldBeFalse();
    }

    // The same grammar reads numbers, integers or truth values. What fits depends on the columns.
    [Fact]
    public void Types_RestrictWhatTheGrammarAllows()
    {
        var inputs = new DataSchema([new("x"), new("y", DType.Boolean)]);
        var searchSpace = new ExpressionTreeSearchSpace(5, 3, inputs: inputs, grammar: LogGrammar);

        searchSpace.Contains(InfixExpressionParser.Parse("x + log(x)")).ShouldBeTrue();
        searchSpace.Contains(InfixExpressionParser.Parse("x + log(y)")).ShouldBeFalse();
        LogGrammar.Contains(InfixExpressionParser.Parse("x + log(y)")).ShouldBeTrue();
    }

    [Fact]
    public void EveryPairOfSmallLimits_AllowsExactlyTheWrittenFormulas()
    {
        var formulas = WrittenStructure.ListFormulas([Symbols.Addition, Symbols.Logarithm, Symbols.Variable(["x", "y"])], maximumLength: 6)
            .Where(node => WrittenStructure.Matches(LogGrammar, node))
            .ToArray();
        var random = RandomNumberGenerator.Create(1);
        for (var maximumLength = 1; maximumLength <= 6; maximumLength++)
        {
            for (var maximumDepth = 1; maximumDepth <= 6; maximumDepth++)
            {
                var searchSpace = new ExpressionTreeSearchSpace(maximumLength, maximumDepth, grammar: LogGrammar);
                var expected = formulas.Where(node => node.Length <= maximumLength && node.Depth <= maximumDepth).ToHashSet();
                var created = Enumerable.Range(0, 5_000).Select(_ => GrowTreeCreator.Create(random, searchSpace).Root).ToHashSet();
                created.ShouldBeSubsetOf(expected);
                if (expected.Count <= 20)
                    created.Count.ShouldBe(expected.Count, $"length {maximumLength}, depth {maximumDepth}");
            }
        }
    }

    [Theory]
    [InlineData(31)]
    [InlineData(32)]
    [InlineData(63)]
    [InlineData(65)]
    public void ADepthAboveTheBitsOfAnInteger_Works(int depth)
    {
        var grammar = new ExpressionGrammar(Model, [Model.Produces(Sin(Model)), Model.Produces(Variable("x"))]);
        var searchSpace = new ExpressionTreeSearchSpace(int.MaxValue, depth, grammar: grammar);

        FullTreeCreator.Create(RandomNumberGenerator.Create(1), searchSpace, depth).Depth.ShouldBe(depth);
        searchSpace.Contains(GrowTreeCreator.Create(RandomNumberGenerator.Create(1), searchSpace)).ShouldBeTrue();
    }

    [Fact]
    public void WithoutAnyLimit_CreationEnds()
    {
        var searchSpace = new ExpressionTreeSearchSpace(int.MaxValue, int.MaxValue, grammar: LogGrammar);
        var random = RandomNumberGenerator.Create(1);

        for (var i = 0; i < 100; i++)
            searchSpace.Contains(GrowTreeCreator.Create(random, searchSpace)).ShouldBeTrue();
        searchSpace.Contains(FullTreeCreator.Create(random, searchSpace, 5)).ShouldBeTrue();
    }

    // This grammar only has formulas with an odd depth.
    [Fact]
    public void FullDepths_CanHaveGaps()
    {
        var grammar = new ExpressionGrammar(Model, [Model.Produces(Sin(Cos(Model))), Model.Produces(Variable("x"))]);
        var searchSpace = new ExpressionTreeSearchSpace(25, 6, grammar: grammar);

        searchSpace.GetRootPlacement().GetCandidateFullDepths().ShouldBe([1, 3, 5]);
        var random = RandomNumberGenerator.Create(1);
        var depths = new RampedHalfAndHalfTreeCreator().Create(200, random, searchSpace).Select(tree => tree.Depth).Distinct();
        depths.ShouldBeSubsetOf([1, 3, 5]);
        depths.ShouldContain(5);
    }

    [Fact]
    public void AlternativesOfACategory_HaveTheSharesOfTheirWeights()
    {
        var grammar = new ExpressionGrammar(Model,
        [
            Model.Produces(Log(Input), 1), Model.Produces(Input, 3), Model.Produces(Exp(Sin(Input)), 2), Input.Produces(Variable("x"), 1), Input.Produces(Variable("y"), 4)
        ]);

        var shares = GetShares(new ExpressionTreeSearchSpace(grammar: grammar).GetRootPlacement());

        foreach (var (pattern, share) in new[] { ("log({0})", 1.0 / 6), ("{0}", 3.0 / 6), ("exp(sin({0}))", 2.0 / 6) })
        {
            shares[string.Format(null, pattern, "x")].ShouldBe(share * 0.2, Tolerance);
            shares[string.Format(null, pattern, "y")].ShouldBe(share * 0.8, Tolerance);
        }
    }

    // The name keeps its whole weight, although only one of its four alternatives fits to the type.
    [Fact]
    public void ANameWithFewFittingAlternatives_KeepsItsWeight()
    {
        var inputs = new DataSchema([new("x"), new("a", DType.Boolean), new("b", DType.Boolean), new("c", DType.Boolean)]);
        var grammar = new ExpressionGrammar(Model, [Model.Produces(Log(Variable("x"))), Model.Produces(Input, 3), .. Input.ProducesAny(Variable("x"), Variable("a"), Variable("b"), Variable("c"))]);

        var shares = GetShares(new ExpressionTreeSearchSpace(inputs: inputs, grammar: grammar).ForResult(new ExpressionType()).GetRootPlacement());

        shares.Keys.Order().ShouldBe(["log(x)", "x"]);
        shares["x"].ShouldBe(0.75, Tolerance);
    }

    // Both categories fit below the logarithm, so each gets one half before the weights count.
    [Fact]
    public void SeveralCategoriesAtAPlace_HaveTheSameChance()
    {
        var (first, second) = (new Nonterminal("first"), new Nonterminal("second"));
        var grammar = new ExpressionGrammar(Model,
        [
            Model.Produces(Log(first), 9), Model.Produces(Log(second)), first.Produces(Variable("x")), first.Produces(Variable("y"), 9), .. second.ProducesAny(Variable("x"), Variable("z"))
        ]);
        var parent = InfixExpressionParser.Parse("log(x)");

        var shares = GetShares(new ExpressionTreeSearchSpace(grammar: grammar).GetPlacement(parent.RootPoint.Child(0)));

        shares["x"].ShouldBe(0.3, Tolerance);
        shares["y"].ShouldBe(0.45, Tolerance);
        shares["z"].ShouldBe(0.25, Tolerance);
    }

    // The caller chooses the product and creates the right child first. The draw still decides by the weights of the products.
    [Fact]
    public void AnOpenAncestor_IsDecidedBeforeItsChild()
    {
        var grammar = new ExpressionGrammar(Model,
            [Model.Produces(Variable("x") * Input, 3), Model.Produces(Variable("y") * Variable("x")), .. Input.ProducesAny(Variable("x"), Variable("y"))]);
        var placement = new ExpressionTreeSearchSpace(grammar: grammar).GetRootPlacement();
        var random = RandomNumberGenerator.Create(1);

        var count = 0;
        for (var i = 0; i < DrawCount; i++)
        {
            var builder = placement.CreateBuilder();
            builder.TryExpand(builder.Root, Symbols.Multiplication).ShouldBeTrue();
            builder.TryExpand(builder.Root.Child(1), random).ShouldBeTrue();
            builder.TryExpand(builder.Root.Child(0), random).ShouldBeTrue();
            builder.TryBuild(out var tree).ShouldBeTrue();
            count += tree.ToInfixString().StartsWith("(x") || tree.ToInfixString().StartsWith('x') ? 1 : 0;
        }

        ((double)count / DrawCount).ShouldBe(0.75, Tolerance);
    }

    [Fact]
    public void AChosenChild_DecidesAboutItsSibling_UntilItIsTakenBack()
    {
        var grammar = new ExpressionGrammar(Model, Model.ProducesAny(Variable("a") * Variable("b"), Variable("c") * Variable("d")));
        var searchSpace = new ExpressionTreeSearchSpace(grammar: grammar);
        var variables = (VariableSymbol)searchSpace.Symbols.Single(symbol => symbol.Arity == 0);
        var builder = searchSpace.GetRootPlacement().CreateBuilder();
        builder.TryExpand(builder.Root, Symbols.Multiplication).ShouldBeTrue();
        var (left, right) = (builder.Root.Child(0), builder.Root.Child(1));
        builder.GetAllowedVariableNames(right, variables).ShouldBe(["b", "d"]);

        builder.TryExpand(left, variables, "a").ShouldBeTrue();
        builder.GetAllowedVariableNames(right, variables).ShouldBe(["b"]);
        builder.TryExpand(right, variables, "d").ShouldBeFalse();

        builder.TryUndo().ShouldBeTrue();
        builder.GetAllowedVariableNames(right, variables).ShouldBe(["b", "d"]);

        // A random draw decides for a product first. Taking it back also opens this decision.
        builder.TryExpand(left, RandomNumberGenerator.Create(1)).ShouldBeTrue();
        builder.GetAllowedVariableNames(right, variables).Count.ShouldBe(1);
        builder.TryUndo().ShouldBeTrue();
        builder.GetAllowedVariableNames(right, variables).ShouldBe(["b", "d"]);

        // A draw that fails leaves everything open as well.
        builder.TryExpand(left, RandomNumberGenerator.Create(1), allowedSymbols: [Symbols.Sine]).ShouldBeFalse();
        builder.GetAllowedVariableNames(right, variables).ShouldBe(["b", "d"]);
    }

    // The place keeps its surroundings, but the production above it may become another one.
    [Fact]
    public void AReplacement_CanChangeTheProductionAboveIt()
    {
        var grammar = new ExpressionGrammar(Model, [Model.Produces(Variable("x") * Variable("y")), Model.Produces(Variable("x") * Log(Variable("z")))]);
        var placement = new ExpressionTreeSearchSpace(grammar: grammar).GetPlacement(InfixExpressionParser.Parse("x * y").RootPoint.Child(1));

        placement.Allows(InfixExpressionParser.Parse("log(z)")).ShouldBeTrue();
        placement.Allows(InfixExpressionParser.Parse("z")).ShouldBeFalse();
    }

    [Fact]
    public void AMisfit_IsExplained()
    {
        var searchSpace = new ExpressionTreeSearchSpace(grammar: LogGrammar);

        Should.Throw<InvalidOperationException>(() => Log(Variable("x") + Variable("y")).Build(searchSpace)).Message.ShouldContain("does not follow the grammar");
        Log(Variable("x") + Variable("y")).TryBuild(searchSpace, out _).ShouldBeFalse();
        Log(Variable("x")).TryBuild(searchSpace, out _).ShouldBeTrue();
    }

    // All tasks prepare the grammar at the same time.
    [Fact]
    public async Task OneGrammar_ServesManyTasks()
    {
        var expected = Create(new ExpressionTreeSearchSpace(grammar: LogGrammar), 1);
        var shared = new ExpressionTreeSearchSpace(grammar: LogGrammar);

        var results = await Task.WhenAll(Enumerable.Range(0, 32).Select(_ => Task.Run(() => Create(shared, 1), TestContext.Current.CancellationToken)));

        results.ShouldAllBe(formulas => formulas.SequenceEqual(expected));

        static string[] Create(ExpressionTreeSearchSpace searchSpace, int seed)
        {
            var random = RandomNumberGenerator.Create(seed);
            return [.. Enumerable.Range(0, 200).Select(_ => GrowTreeCreator.Create(random, searchSpace).ToInfixString())];
        }
    }

    // The second argument has no effect on the result, but it cannot calculate.
    [Fact]
    public void APartWithoutAnEffect_MustStillCalculate()
    {
        var first = Symbols.Define("first", (u, _) => u);
        var formula = Apply(first, Variable("x"), Log(Constant(true)));
        var searchSpace = new ExpressionTreeSearchSpace(grammar: new ExpressionGrammar(Model, [Model.Produces(formula)]));
        var tree = formula.Build();

        searchSpace.Contains(tree).ShouldBeFalse();
        searchSpace.GetRootPlacement().Allows(tree).ShouldBeFalse();
        var builder = searchSpace.GetRootPlacement().CreateBuilder();
        builder.TryAttach(builder.Root, tree).ShouldBeFalse();
        Should.Throw<InvalidOperationException>(() => formula.Build(searchSpace)).Message.ShouldContain("'log' cannot calculate with Boolean");
        ShouldReport(searchSpace, "No formula of the grammar returns a value.");

        // The same far deeper than the stack would allow.
        var root = tree.Root;
        for (var i = 0; i < 1_000; i++)
            root = Symbols.Sine.CreateNode(RandomNumberGenerator.Create(0), root);
        new ExpressionTreeSearchSpace(int.MaxValue, int.MaxValue, [.. searchSpace.Symbols, Symbols.Sine]).Contains(new ExpressionTree(root)).ShouldBeFalse();
    }

    // Two groups have the same variable. The caller names one, and the grammar was written with the other.
    [Fact]
    public void AGroupThatTheCallerNames_IsUsed()
    {
        var (one, two) = (Symbols.Variable(["x"]), Symbols.Variable(["x", "y"]));
        var searchSpace = new ExpressionTreeSearchSpace(symbols: [one, two], grammar: new ExpressionGrammar(Model, Model.ProducesAny(Variable("x", two), Variable("y", two))));
        foreach (var group in new[] { one, two })
        {
            var builder = searchSpace.GetRootPlacement().CreateBuilder();

            builder.TryExpand(builder.Root, group, RandomNumberGenerator.Create(1), ["x"]).ShouldBeTrue();

            builder.Root.Symbol.ShouldBeSameAs(group);
        }
    }

    // The table knows 256 types of each category. The required one must be among them, as without a grammar.
    [Fact]
    public void TheOnlyFormulaAmongManyTypes_IsFound()
    {
        var names = Enumerable.Range(1, 257).Select(length => $"v{length}").ToArray();
        var inputs = new DataSchema([.. names.Select((name, i) => new ColumnSchema(name, DType.Float64, [i + 1]))]);
        var searchSpace = new ExpressionTreeSearchSpace(1, 1, inputs: inputs, grammar: new ExpressionGrammar(Model, Model.ProducesAny([.. names.Select(name => Variable(name))])))
            .ForResult(new ExpressionType(DType.Float64, [257]));

        SearchConfigurationValidation.Validate(new GrowTreeCreator(), searchSpace).IsValid.ShouldBeTrue();
        GrowTreeCreator.Create(RandomNumberGenerator.Create(1), searchSpace).ToInfixString().ShouldBe("v257");
        var builder = searchSpace.GetRootPlacement().CreateBuilder();
        builder.ProjectedMinimumLength.ShouldBe(1);
        builder.TryAttach(builder.Root, Variable("v257").Build()).ShouldBeTrue();
        builder.TryUndo().ShouldBeTrue();
        builder.TryExpand(builder.Root, (VariableSymbol)searchSpace.Symbols[0], "v257").ShouldBeTrue();
    }

    // The table has no place for all types and combinations, and the limits cut exactly those that the result needs.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WhatTheTableLacks_IsNeverCalledImpossible(bool hasManyCombinations)
    {
        var lengths = Enumerable.Range(1, hasManyCombinations ? 65 : 300).ToArray();
        var inputs = new DataSchema([.. lengths.Select(length => new ColumnSchema($"v{length}", DType.Float64, [length])), new ColumnSchema("b", DType.Boolean)]);
        ExpressionDraft[] columns = [.. lengths.Select(length => Variable($"v{length}"))];
        var pair = Symbols.Define("pair", (u, v) => Mean(u) + Mean(v));
        var part = hasManyCombinations ? Apply(pair, Input, Input) : Apply(Symbols.Element, new Index(290), Input);
        var searchSpace = new ExpressionTreeSearchSpace(inputs: inputs, grammar: new ExpressionGrammar(Model, [Model.Produces(part), .. Input.ProducesAny(columns)]));

        searchSpace.KnowsAllTypes.ShouldBeFalse();
        if (hasManyCombinations)
            searchSpace.Table.Combinations.Max(combinations => combinations.Length).ShouldBe(4_096);
        searchSpace.FindProblems().ShouldBeEmpty();
        foreach (var creator in new IOperator[] { new GrowTreeCreator(), new BalancedTreeCreator() })
            SearchConfigurationValidation.Validate(creator, searchSpace).Diagnostics.ShouldBeEmpty(creator.GetType().Name);
        searchSpace.Contains((hasManyCombinations ? Apply(pair, columns[^1], columns[^2]) : Apply(Symbols.Element, new Index(290), columns[^1])).Build()).ShouldBeTrue();
    }

    // These creators only use depths that the table lists, so they fail without one, although the search space has a formula.
    [Fact]
    public void ACreatorThatFindsNoDepth_IsReported()
    {
        var inputs = new DataSchema([.. Enumerable.Range(1, 300).Select(length => new ColumnSchema($"v{length}", DType.Float64, [length]))]);
        ExpressionDraft[] columns = [.. inputs.Columns.Select(column => Variable(column.Name))];
        var grammar = new ExpressionGrammar(Model, [Model.Produces(Apply(Symbols.Element, new Index(290), Input)), .. Input.ProducesAny(columns)]);
        var searchSpace = new ExpressionTreeSearchSpace(inputs: inputs, grammar: grammar);

        searchSpace.GetRootPlacement().GetCandidateFullDepths().ShouldBeEmpty();
        searchSpace.Contains(Apply(Symbols.Element, new Index(290), Variable("v300")).Build()).ShouldBeTrue();
        SearchConfigurationValidation.Validate(new FullTreeCreator(), searchSpace).Diagnostics.ShouldHaveSingleItem().Message
            .ShouldContain("finds no formula in this search space whose leaves all have the same depth");
        SearchConfigurationValidation.Validate(new FullTreeCreator { Depth = 2 }, searchSpace).Diagnostics.ShouldHaveSingleItem().Message
            .ShouldContain("must be a depth at which the creator can put all leaves");
        SearchConfigurationValidation.Validate(new RampedHalfAndHalfTreeCreator(), searchSpace).Diagnostics.ShouldHaveSingleItem().Message
            .ShouldContain("finds no depth in its range at which it can put all leaves");
        Should.Throw<RetryableOperationException>(() => FullTreeCreator.Create(RandomNumberGenerator.Create(1), searchSpace));
        Should.Throw<RetryableOperationException>(() => FullTreeCreator.Create(RandomNumberGenerator.Create(1), searchSpace, depth: 2));
        Should.Throw<RetryableOperationException>(() => new RampedHalfAndHalfTreeCreator().Create(2, RandomNumberGenerator.Create(1), searchSpace));
    }

    private static Dictionary<string, double> GetShares(ExpressionPlacement placement)
    {
        var random = RandomNumberGenerator.Create(1);
        var counts = new Dictionary<string, int>();
        for (var i = 0; i < DrawCount; i++)
        {
            var builder = placement.CreateBuilder();
            while (builder.Pending.Count > 0)
                builder.TryExpand(builder.Pending[0], random).ShouldBeTrue();
            builder.TryBuild(out var tree).ShouldBeTrue();
            counts[tree.ToInfixString()] = counts.GetValueOrDefault(tree.ToInfixString()) + 1;
        }

        return counts.ToDictionary(entry => entry.Key, entry => (double)entry.Value / DrawCount);
    }

    private static void ShouldReport(ExpressionTreeSearchSpace searchSpace, string expected)
    {
        SearchConfigurationValidation.Validate(new GrowTreeCreator(), searchSpace).Diagnostics.ShouldHaveSingleItem().Message.ShouldContain(expected);
    }
}
