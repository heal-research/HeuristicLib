using HEAL.HeuristicLib.Configuration;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression;

public sealed class ExpressionRuleTests
{
    private static readonly VariableSymbol Variables = Symbols.Variable(["x", "y", "z"]);

    private static readonly ExpressionTreeSearchSpace Space = new(
        25, 8, [Symbols.Addition, Symbols.Power, Symbols.Logarithm, Symbols.Exponential, Symbols.Sine, Symbols.Cosine, Variables, Symbols.Constant(2.0), Symbols.Parameter(1.0)]);

    private static readonly SmallWorld World = SmallWorld.Plain;

    /// <summary>Gets one row for each kind of rule: the rule, a formula that follows it, and one that does not with the places that show it.</summary>
    public static TheoryData<ExpressionRule, string, string, string[]> Examples => new()
    {
        { Symbols.Sine.AtMost(1), "sin(x) + x", "sin(x) + sin(y)", ["sin(y)"] },
        { Symbols.Sine.AtMost(0), "x", "sin(x)", ["sin(x)"] },
        { Symbols.Sine.AtLeast(2), "sin(sin(x))", "sin(x)", [] },
        { Symbols.Sine.Exactly(1), "sin(x)", "sin(sin(x))", ["sin(x)"] },
        { Symbols.Sine.Exactly(1), "sin(x)", "x", [] },
        { ExpressionRule.AnyOf(Symbols.Sine, Symbols.Cosine).AtMost(1), "cos(x)", "sin(x) + cos(x)", ["cos(x)"] },
        { Symbols.Exponential.NoNesting(), "exp(x) + exp(y)", "exp(x + exp(y))", ["exp(y)"] },
        { Symbols.Exponential.MaximumNesting(2), "exp(exp(x))", "exp(exp(exp(x)))", ["exp(x)"] },
        { Symbols.Sine.NotInside(Symbols.Cosine), "cos(x) + sin(x)", "cos(x + sin(y))", ["sin(y)"] },
        { Symbols.Sine.NotInside(Symbols.Cosine, Symbols.Exponential), "sin(cos(x))", "exp(sin(x))", ["sin(x)"] },
        { ExpressionRule.Variables("x").NotInside(ExpressionRule.AnyOf(Symbols.Sine)), "sin(y) + x", "sin(x + y)", ["x"] },
        { Symbols.Logarithm.OnlyOver("x", "y"), "log(x) + log(y)", "log(z) + log(x)", ["z"] },
        { Symbols.Power.OnlyOver(ExpressionRule.AnyConstant, argument: 1), "pow(x, 2)", "pow(2, x)", ["x"] },
        { Symbols.Logarithm.OnlyOver(ExpressionRule.AnyOf(Symbols.Exponential)), "log(exp(log(exp(x))))", "log(x)", ["x"] },
        { ExpressionRule.RequireVariable("y"), "x + y", "x", [] },
        { ExpressionRule.AnyTerminal.AtMost(2), "x + y", "x + x + x", ["x"] },
        { ExpressionRule.AnyVariable.AtMost(1), "x + 2", "x + y", ["y"] }
    };

    [Theory]
    [MemberData(nameof(Examples))]
    public void ARule_NamesThePlacesThatBreakIt(ExpressionRule rule, string valid, string invalid, string[] places)
    {
        var searchSpace = Space with { Rules = [rule] };
        var (validTree, invalidTree) = (InfixExpressionParser.Parse(valid), InfixExpressionParser.Parse(invalid));

        searchSpace.GetRuleViolations(validTree).ShouldBeEmpty();
        rule.IsSatisfiedBy(validTree).ShouldBeTrue();
        rule.IsSatisfiedBy(invalidTree).ShouldBeFalse();
        var violation = searchSpace.GetRuleViolations(invalidTree).ShouldHaveSingleItem();
        violation.Rule.ShouldBe(rule);
        violation.Points.Select(point => point.ToExpression().ToInfixString()).ShouldBe(places);
        violation.Points.ShouldAllBe(point => ReferenceEquals(point.Tree, invalidTree));
    }

    // Each kind alone and every pair, for every formula of the tiny world.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EveryPairOfRules_AgreesWithASimpleCount(bool hasData)
    {
        var world = hasData ? SmallWorld.WithData : SmallWorld.Plain;
        foreach (var first in world.Rules)
        {
            foreach (var second in world.Rules)
            {
                var searchSpace = new ExpressionTreeSearchSpace(world.MaximumLength, 4, world.AllSymbols, world.Inputs, rules: [first.Rule, second.Rule]);
                foreach (var tree in world.Formulas)
                {
                    searchSpace.GetRuleViolations(tree).Count.ShouldBe(
                        (first.IsSatisfiedBy(tree.Root) ? 0 : 1) + (second.IsSatisfiedBy(tree.Root) ? 0 : 1),
                        $"{tree.ToInfixString()}: {first.Rule.Description}; {second.Rule.Description}");
                }
            }
        }
    }

    [Fact]
    public void Violations_FollowTheOrderOfTheRules()
    {
        ExpressionRule[] rules = [ExpressionRule.RequireVariable("z"), Symbols.Sine.AtMost(0), Symbols.Cosine.AtMost(0), Symbols.Sine.NoNesting()];

        (Space with { Rules = [.. rules] }).GetRuleViolations(InfixExpressionParser.Parse("sin(sin(x))")).Select(violation => violation.Rule)
            .ShouldBe([rules[0], rules[1], rules[3]]);
    }

    // An occurrence counts at each of its places, and also where it has no effect on the result.
    [Fact]
    public void Occurrences_CountByPlace()
    {
        var sine = Sin(Variable("x")).Build().Root;
        var tree = new ExpressionTree(Symbols.Multiplication.CreateNode(
            RandomNumberGenerator.Create(0), Constant(0.0).Build().Root, Symbols.Addition.CreateNode(RandomNumberGenerator.Create(0), sine, sine)));

        Symbols.Sine.Exactly(2).IsSatisfiedBy(tree).ShouldBeTrue();
    }

    [Fact]
    public void AParameter_IsNoConstantAndMatchesByItsDeclaration()
    {
        var tree = (Parameter(3.0) + Constant(3.0)).Build();

        ExpressionRule.AnyConstant.Exactly(1).IsSatisfiedBy(tree).ShouldBeTrue();
        Symbols.Parameter(1.0).Exactly(1).IsSatisfiedBy(tree).ShouldBeTrue("the value does not matter");
        Symbols.Parameter(1).Exactly(0).IsSatisfiedBy(tree).ShouldBeTrue("the number type matters");
    }

    [Fact]
    public void RepeatedEntriesOfAGroup_CountOnce()
    {
        ExpressionRule.AnyOf(Symbols.Sine, Symbols.Sine).AtMost(1).ShouldBe(Symbols.Sine.AtMost(1));
        ExpressionRule.Variables("x", "x").AtMost(1).IsSatisfiedBy(Variable("x").Build()).ShouldBeTrue();
    }

    [Fact]
    public void WrongArguments_AreReported()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => Symbols.Sine.AtMost(-1));
        Should.Throw<ArgumentOutOfRangeException>(() => Symbols.Sine.AtLeast(-1));
        Should.Throw<ArgumentOutOfRangeException>(() => Symbols.Sine.Exactly(-1));
        Should.Throw<ArgumentOutOfRangeException>(() => Symbols.Sine.MaximumNesting(-1));
        Should.Throw<ArgumentException>(() => ExpressionRule.AnyOf());
        Should.Throw<ArgumentException>(() => ExpressionRule.Variables());
        Should.Throw<ArgumentException>(() => ExpressionRule.RequireVariable(" "));
        Should.Throw<ArgumentException>(() => Variables.OnlyOver("x")).Message.ShouldContain("has no children");
        Should.Throw<ArgumentException>(() => Symbols.Power.OnlyOver("x")).Message.ShouldContain("'argument'");
        Should.Throw<ArgumentOutOfRangeException>(() => Symbols.Power.OnlyOver(ExpressionRule.AnyVariable, argument: 2));
        Should.Throw<ArgumentOutOfRangeException>(() => Symbols.Power.OnlyOver(ExpressionRule.AnyVariable, argument: -1));
    }

    public static TheoryData<ExpressionRule, string?> RulesBeforeARun => new()
    {
        { Symbols.Logarithm.OnlyOver("presure"), "'presure'" },
        { Symbols.Logarithm.OnlyOver("x", "presure"), "'presure'" },
        { ExpressionRule.Variables("presure").AtMost(1), "'presure'" },
        { ExpressionRule.Variables("presure").NoNesting(), "'presure'" },
        { ExpressionRule.AnyVariable.NotInside(ExpressionRule.Variables("presure")), "'presure'" },
        { ExpressionRule.RequireVariable("presure"), "'presure'" },
        { Symbols.Tangent.AtLeast(1), "No formula of the search space has such an occurrence." },
        { Symbols.Sine.Exactly(26), "The maximum length is only 25." },
        { Symbols.Sine.Exactly(25), null },
        { ExpressionRule.AnyOf(Symbols.Tangent, Symbols.Sine).AtLeast(1), null },
        { Symbols.Tangent.AtMost(1), null },
        { Symbols.Sine.NotInside(Symbols.Tangent), null }
    };

    [Theory]
    [MemberData(nameof(RulesBeforeARun))]
    public void TheValidation_ReportsWhatARuleCannotMean(ExpressionRule rule, string? expected)
    {
        var diagnostics = SearchConfigurationValidation.Validate(new GrowTreeCreator(), Space with { Rules = [rule] }).Diagnostics;

        if (expected is null)
            diagnostics.ShouldBeEmpty();
        else
            diagnostics.ShouldHaveSingleItem().Message.ShouldContain(expected);
    }

    // The search space offers the sine, but its grammar never uses it.
    [Fact]
    public void TheValidation_AlsoLooksAtTheGrammar()
    {
        var model = new Nonterminal("model");
        var searchSpace = Space with { Grammar = new ExpressionGrammar(model, model.ProducesAny(Variable("x"), Log(Variable("x")))), Rules = [Symbols.Sine.AtLeast(1)] };

        SearchConfigurationValidation.Validate(new GrowTreeCreator(), searchSpace).Diagnostics.ShouldHaveSingleItem().Message.ShouldContain("No formula of the search space");
    }

    // The rest of the formula already has one sine, and lies below an exponential.
    [Fact]
    public void APart_CountsTogetherWithTheRest()
    {
        var parent = InfixExpressionParser.Parse("sin(x) + exp(y)");
        var place = parent.RootPoint.Child(1).Child(0);

        GetAllowed(Symbols.Sine.AtMost(1)).ShouldNotContain(Symbols.Sine);
        GetAllowed(Symbols.Sine.AtMost(2)).ShouldContain(Symbols.Sine);
        GetAllowed(Symbols.Exponential.NoNesting()).ShouldNotContain(Symbols.Exponential);
        GetAllowed(Symbols.Exponential.OnlyOver("x")).ShouldBe([Variables]);
        GetAllowed(ExpressionRule.RequireVariable("z"), maximumLength: 5).ShouldBe([Variables]);

        IReadOnlyList<Symbol> GetAllowed(ExpressionRule rule, int maximumLength = 25)
        {
            var builder = (Space with { Rules = [rule], MaximumLength = maximumLength }).GetPlacement(place).CreateBuilder();
            return builder.GetAllowedSymbols(builder.Root);
        }
    }

    [Fact]
    public void AllowedVariables_FollowTheRules()
    {
        var builder = (Space with { Rules = [Symbols.Logarithm.OnlyOver("x", "z")] }).GetRootPlacement().CreateBuilder();
        builder.GetAllowedVariableNames(builder.Root, Variables).ShouldBe(["x", "y", "z"]);

        builder.TryExpand(builder.Root, Symbols.Logarithm).ShouldBeTrue();

        builder.GetAllowedVariableNames(builder.Root.Child(0), Variables).ShouldBe(["x", "z"]);
        builder.Pending.ShouldHaveSingleItem();
    }

    // The draw works as if the forbidden variables were not there.
    [Fact]
    public void ARuleBelowASymbol_KeepsTheSharesOfTheOthers()
    {
        var random = RandomNumberGenerator.Create(1);
        var weighted = new VariableSymbol(["x", "y", "z"], [1.0, 3.0, 96.0]);
        var placement = new ExpressionTreeSearchSpace(2, 2, [Symbols.Logarithm, weighted], rules: [Symbols.Logarithm.OnlyOver("x", "y"), Symbols.Logarithm.Exactly(1)]).GetRootPlacement();
        var count = 0;
        for (var i = 0; i < 20_000; i++)
        {
            new GrowTreeCreator().TryCreateSubtree(random, placement, out var tree).ShouldBeTrue();
            count += tree.ToInfixString() == "log(y)" ? 1 : 0;
        }

        (count / 20_000.0).ShouldBe(0.75, 0.015);
    }

    // Only a chain of functions reaches the depth 3 or more with a single variable, and the rule allows one function.
    [Fact]
    public void ADepthThatARuleForbids_LeavesItsPlaceToAnother()
    {
        var searchSpace = new ExpressionTreeSearchSpace(25, 5, [Symbols.Sine, Symbols.Cosine, Variables], rules: [ExpressionRule.AnyOf(Symbols.Sine, Symbols.Cosine).AtMost(1)]);
        var random = RandomNumberGenerator.Create(1);

        searchSpace.GetRootPlacement().GetCandidateFullDepths().ShouldBe([1, 2, 3, 4, 5]);
        FullTreeCreator.Create(random, searchSpace).Depth.ShouldBe(2);
        new RampedHalfAndHalfTreeCreator().Create(40, random, searchSpace).Where((_, index) => index % 2 == 0).ShouldAllBe(tree => tree.Depth == 2);
    }

    // The heavy productions have nothing left that the rules allow. So another one must be drawn for the open ancestor.
    [Fact]
    public void ARandomExpansion_LeavesAProductionWhoseChildrenTheRulesForbid()
    {
        var model = new Nonterminal("model");
        var products = new ExpressionTreeSearchSpace(
            grammar: new ExpressionGrammar(model, [model.Produces(Variable("x") * Sin(Variable("x")), 50), model.Produces(Variable("x") * Cos(Variable("x")))]),
            rules: [Symbols.Sine.AtMost(0)]);
        var logarithms = new ExpressionTreeSearchSpace(
            grammar: new ExpressionGrammar(model, model.ProducesAny(Variable("x"), Log(Variable("x")), Log(Variable("y")), Log(Variable("z")))),
            rules: [Symbols.Logarithm.OnlyOver("z")]);
        var random = RandomNumberGenerator.Create(1);
        for (var i = 0; i < 200; i++)
        {
            ExpandBelow(products, Symbols.Multiplication, childIndex: 1).Symbol.ShouldBe(Symbols.Cosine);
            ExpandBelow(logarithms, Symbols.Logarithm, childIndex: 0).TryGetValue<string>(out var name).ShouldBeTrue();
            name.ShouldBe("z");
        }

        ExpressionTreeBuilder.Position ExpandBelow(ExpressionTreeSearchSpace searchSpace, Symbol symbol, int childIndex)
        {
            var builder = searchSpace.GetRootPlacement().CreateBuilder();
            builder.TryExpand(builder.Root, symbol).ShouldBeTrue();
            var child = builder.Root.Child(childIndex);
            builder.TryExpand(child, random).ShouldBeTrue();
            return child;
        }
    }

    // Two groups have the same name, and the rule only accepts one of them. The grammar uses the other one.
    [Fact]
    public void ARandomExpansion_AsksAboutTheGroupThatTheCallerNames()
    {
        var (one, two) = (Symbols.Variable(["x"]), Symbols.Variable(["x", "y"]));
        var model = new Nonterminal("model");
        var searchSpace = new ExpressionTreeSearchSpace(
            symbols: [Symbols.Logarithm, one, two], grammar: new ExpressionGrammar(model, model.ProducesAny(Log(Apply(two, "x")), Log(Apply(two, "y")))), rules: [new OnlyGroup(one)]);
        var builder = searchSpace.GetRootPlacement().CreateBuilder();
        builder.TryExpand(builder.Root, Symbols.Logarithm).ShouldBeTrue();
        builder.GetAllowedVariableNames(builder.Root.Child(0), one).ShouldBe(["x"]);

        builder.TryExpand(builder.Root.Child(0), one, RandomNumberGenerator.Create(1), ["x"]).ShouldBeTrue();

        builder.TryBuild(out var tree).ShouldBeTrue();
        tree.Root.GetChild(0).Symbol.ShouldBeSameAs(one);
    }

    private sealed record OnlyGroup(VariableSymbol Group) : ExpressionRule
    {
        public override string Description => "only one group";

        public override bool IsSatisfiedBy(ExpressionTree tree) => tree.TraversePreOrder().All(node => IsAllowed(node.Symbol));

        protected override bool RejectsPartial(ExpressionPlacement placement, ExpressionTreeBuilder.Position root)
        {
            return !root.TraversePreOrder().All(position => IsAllowed(position.Symbol));
        }

        private bool IsAllowed(Symbol? symbol) => symbol is not VariableSymbol || ReferenceEquals(symbol, Group);
    }

    // Nine operations stand above the position, and each of them can still be one of 30 productions.
    [Fact]
    public void ARandomExpansionThatCannotSucceed_AsksAFewTimes()
    {
        const int alternativeCount = 30;
        var model = new Nonterminal("model");
        var others = Enumerable.Range(0, alternativeCount).Select(i => new Nonterminal($"a{i}")).ToArray();
        var rule = new NoLeaf();
        var searchSpace = new ExpressionTreeSearchSpace(
            25, 25, grammar: new ExpressionGrammar(model, [.. others.Select(other => model.Produces(Sin(other))), .. others.SelectMany(other => other.ProducesAny(Sin(model), Variable("x")))]),
            rules: [rule]);
        var builder = searchSpace.GetRootPlacement().CreateBuilder();
        for (var i = 0; i < 9; i++)
            builder.TryExpand(builder.Pending[0], Symbols.Sine).ShouldBeTrue();
        NoLeaf.QuestionCount = 0;

        builder.TryExpand(builder.Pending[0], Symbols.Variable(["x"]), RandomNumberGenerator.Create(1), ["x"]).ShouldBeFalse();

        NoLeaf.QuestionCount.ShouldBeInRange(1, alternativeCount);
        builder.Pending.Count.ShouldBe(1);
    }

    private sealed record NoLeaf : ExpressionRule
    {
        [ThreadStatic]
        internal static int QuestionCount;

        public override string Description => "no leaf";

        public override bool IsSatisfiedBy(ExpressionTree tree) => false;

        protected override bool RejectsPartial(ExpressionPlacement placement, ExpressionTreeBuilder.Position root)
        {
            QuestionCount++;
            return root.TraversePreOrder().Any(position => position.Symbol?.Arity == 0);
        }
    }

    // The question of the rule needs no value, so a parameter with narrow bounds stays possible whatever a draw gives.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AParameterWithNarrowBounds_IsOfferedWithoutADraw(bool isInsideAFunction)
    {
        var parameter = Symbols.Parameter(new UniformDoubleDistribution(0.0, 1.0), minimum: 0.022195816037102866, maximum: 0.034291306856064394);
        var symbol = isInsideAFunction ? Symbols.Define("scale", t => t * Parameter(parameter)) : (Symbol)parameter;
        var searchSpace = new ExpressionTreeSearchSpace(10, 5, [Symbols.Addition, Symbols.Variable(["x"]), symbol], rules: [Symbols.Addition.NoNesting()]);
        var builder = searchSpace.GetRootPlacement().CreateBuilder();

        builder.GetAllowedSymbols(builder.Root).ShouldBe(searchSpace.Symbols);

        // The declaration itself finds a start with about two of three seeds.
        Enumerable.Range(0, 100).Count(CanCreate).ShouldBeGreaterThan(50);

        bool CanCreate(int seed)
        {
            try
            {
                return searchSpace.Contains(new GrowTreeCreator().CreateCandidate(RandomNumberGenerator.Create(seed), searchSpace));
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        }
    }

    // The light production has the same parameter, and the draw never gets to it.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AParameterOfAnotherProduction_IsNeverDrawn(bool isInsideAFunction)
    {
        var model = new Nonterminal("model");
        var parameter = Parameter(Symbols.Parameter(new UniformDoubleDistribution(0.0, 1.0), minimum: 0.07, maximum: 0.08));
        var narrow = isInsideAFunction ? Apply(Symbols.Define("scale", t => t * parameter * parameter), Variable("y")) : parameter;
        var limit = isInsideAFunction ? 3 : 2;
        var searchSpace = new ExpressionTreeSearchSpace(
            limit, limit, grammar: new ExpressionGrammar(model, [model.Produces(Sin(narrow)), model.Produces(Sin(Variable("x")), 1e9)]), rules: [Symbols.Sine.AtMost(1)]);
        var builder = searchSpace.GetRootPlacement().CreateBuilder();
        builder.TryExpand(builder.Root, Symbols.Sine).ShouldBeTrue();

        builder.TryExpand(builder.Root.Child(0), RandomNumberGenerator.Create(1)).ShouldBeTrue();

        builder.TryBuild(out var tree).ShouldBeTrue();
        tree.ToInfixString().ShouldBe("sin(x)");
    }

    // A rule can see the part, so what it sees must be valid.
    [Fact]
    public void AQuestion_ShowsAValidStart()
    {
        ParameterSymbol[] parameters =
        [
            Symbols.Parameter(new UniformDoubleDistribution(0.0, 1.0), minimum: 0.5), Symbols.Parameter(new UniformDoubleDistribution(-1.0, 0.0), maximum: -0.5),
            Symbols.Parameter(new UniformDoubleDistribution(0.0, 1.0)), Symbols.Parameter("a", new UniformDoubleDistribution(0.0, 1.0), minimum: 0.5)
        ];
        var builder = new ExpressionTreeSearchSpace(5, 5, [Symbols.Addition, .. parameters], rules: [Symbols.Addition.NoNesting()]).GetRootPlacement().CreateBuilder();

        builder.GetAllowedSymbols(builder.Root).Count.ShouldBe(parameters.Length + 1);
    }

    // Asking changes nothing that the caller can see, also if the rules have to try each symbol.
    [Fact]
    public void Questions_LeaveTheListOfOpenPositionsAlone()
    {
        var builder = (Space with { Rules = [Symbols.Logarithm.NoNesting()] }).GetRootPlacement().CreateBuilder();
        builder.TryExpand(builder.Root, Symbols.Addition).ShouldBeTrue();

        foreach (var position in builder.Pending)
        {
            builder.GetAllowedSymbols(position).ShouldContain(Symbols.Logarithm);
            builder.GetAllowedVariableNames(position, Variables).Count.ShouldBe(3);
            position.MaximumLength.ShouldBe(23);
        }

        builder.Pending.Count.ShouldBe(2);
    }

    // The own rule says the same as the built-in one, with or without a check of unfinished parts.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnOwnRule_ReachesTheSameFormulasAsABuiltInOne(bool checksParts)
    {
        ExpressionRule[] rules = [Symbols.Logarithm.AtMost(1), new AtMostLogarithms(1, checksParts)];
        var created = rules.Select(rule =>
        {
            var searchSpace = new ExpressionTreeSearchSpace(5, 4, World.AllSymbols, World.Inputs, rules: [rule]).ForResult(new ExpressionType());
            var random = RandomNumberGenerator.Create(1);
            return Enumerable.Range(0, 30_000).Select(_ => GrowTreeCreator.Create(random, searchSpace).Root).ToHashSet();
        }).ToArray();

        created[1].SetEquals(created[0]).ShouldBeTrue();
    }

    // With the check of unfinished parts, both draw the same formulas from the same numbers.
    [Fact]
    public void AnOwnRuleWithACheckOfParts_ChangesNoDraw()
    {
        string[][] created =
        [
            .. new ExpressionRule[] { Symbols.Logarithm.AtMost(1), new AtMostLogarithms(1, ChecksParts: true) }.Select(rule =>
            {
                var searchSpace = Space with { Rules = [rule] };
                var random = RandomNumberGenerator.Create(1);
                return Enumerable.Range(0, 500).Select(_ => GrowTreeCreator.Create(random, searchSpace).ToInfixString()).ToArray();
            })
        ];

        created[1].ShouldBe(created[0]);
    }

    [Fact]
    public void AnExceptionOfAnOwnRule_LeavesTheBuilderAsItWas()
    {
        var rule = new FailingRule();
        var builder = (Space with { Rules = [rule] }).GetRootPlacement().CreateBuilder();
        builder.TryExpand(builder.Root, Symbols.Addition).ShouldBeTrue();
        var (length, pending) = (builder.ProjectedMinimumLength, builder.Pending.ToArray());

        rule.Fails = true;
        Should.Throw<NotSupportedException>(() => builder.TryExpand(pending[0], Symbols.Sine));
        Should.Throw<NotSupportedException>(() => builder.TryExpand(pending[0], RandomNumberGenerator.Create(1)));
        Should.Throw<NotSupportedException>(() => builder.TryAttach(pending[0], Variable("x").Build()));
        Should.Throw<NotSupportedException>(() => builder.GetAllowedSymbols(pending[0]));

        builder.Pending.ShouldBe(pending);
        builder.ProjectedMinimumLength.ShouldBe(length);
        rule.Fails = false;
        builder.TryAttach(pending[0], Variable("x").Build()).ShouldBeTrue();
        builder.TryAttach(pending[1], Variable("y").Build()).ShouldBeTrue();
        builder.TryBuild(out var tree).ShouldBeTrue();
        tree.ToInfixString().ShouldBe("(x + y)");
    }

    [Fact]
    public void AnOwnRule_CanNamePlaces()
    {
        var tree = InfixExpressionParser.Parse("(x + x) + log(y + y)");

        (Space with { Rules = [new NoDoubledPart()] }).GetRuleViolations(tree).ShouldHaveSingleItem().Points.Select(point => point.ToExpression().ToInfixString())
            .ShouldBe(["(x + x)", "(y + y)"]);
        (Space with { Rules = [new AtMostLogarithms(0, ChecksParts: false)] }).GetRuleViolations(tree).ShouldHaveSingleItem().Points.ShouldBeEmpty();
    }

    [Fact]
    public void Rules_ArePartOfTheSearchSpace()
    {
        var searchSpace = Space with { Rules = [Symbols.Sine.AtMost(1)] };

        searchSpace.HasPlacementRestrictions.ShouldBeTrue();
        Space.HasPlacementRestrictions.ShouldBeFalse();
        searchSpace.ShouldBe(Space with { Rules = [Symbols.Sine.AtMost(1)] });
        searchSpace.ShouldNotBe(Space);
        searchSpace.ForResult(new ExpressionType()).Rules.ShouldBe(searchSpace.Rules);
        Should.Throw<InvalidOperationException>(() => (Sin(Variable("x")) + Sin(Variable("x"))).Build(searchSpace)).Message.ShouldContain("at most 1 of sin");
    }

    private sealed record AtMostLogarithms(int Maximum, bool ChecksParts) : ExpressionRule
    {
        public override string Description => $"at most {Maximum} logarithms";

        public override bool IsSatisfiedBy(ExpressionTree tree) => tree.TraversePreOrder().Count(node => node.Symbol.Equals(Symbols.Logarithm)) <= Maximum;

        protected override bool RejectsPartial(ExpressionPlacement placement, ExpressionTreeBuilder.Position root)
        {
            return ChecksParts
                && root.TraversePreOrder().Count(position => Symbols.Logarithm.Equals(position.Symbol))
                + placement.TraverseRetainedPoints().Count(point => point.Node.Symbol.Equals(Symbols.Logarithm)) > Maximum;
        }
    }

    private sealed record FailingRule : ExpressionRule
    {
        internal bool Fails { get; set; }

        public override string Description => "fails on request";

        public override bool IsSatisfiedBy(ExpressionTree tree) => true;

        protected override bool RejectsPartial(ExpressionPlacement placement, ExpressionTreeBuilder.Position root) => Fails ? throw new NotSupportedException() : false;
    }
}
