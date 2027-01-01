using System.Diagnostics;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression;

public sealed class ExpressionRepairTests
{
    private static readonly Nonterminal Model = new("model");
    private static readonly Nonterminal Input = new("input");

    private static readonly ExpressionGrammar LogGrammar = new(Model,
        [Model.Produces(Model + Model), Model.Produces(Log(Input)), Model.Produces(Input, weight: 3), .. Input.ProducesAny(Variable("x"), Variable("y"))]);

    private static readonly ExpressionTreeSearchSpace Plain = new(25, 8, [.. Symbols.DefaultOperations, Symbols.Variable(["x", "y"]), Symbols.Parameter(1.0)]);

    [Fact]
    public void AValidFormula_StaysTheSameObject()
    {
        var tree = InfixExpressionParser.Parse("x + log(y)");

        new ExpressionTreeSearchSpace(grammar: LogGrammar).TryRepair(tree, out var repaired).ShouldBeTrue();
        repaired.ShouldBeSameAs(tree);
    }

    [Theory]
    [InlineData("x + log(x + y)", "(x + (x + y))")]
    [InlineData("log(log(x)) + y", "(log(x) + y)")]
    [InlineData("x * y", "(x + y)")]
    [InlineData("log(x) + log(z)", "(log(x) + log(x))")]
    [InlineData("x + 3", "(x + x)")]
    [InlineData("sin(x) + cos(y)", "(log(x) + log(y))")]
    public void AGrammar_GetsASmallChange(string formula, string expected)
    {
        new ExpressionTreeSearchSpace(grammar: LogGrammar).TryRepair(InfixExpressionParser.Parse(formula), out var repaired).ShouldBeTrue();
        repaired.ToInfixString().ShouldBe(expected);
    }

    // The unknown constant becomes a parameter that starts with its value.
    [Fact]
    public void AnUnknownConstant_KeepsItsValueAsAParameter()
    {
        Plain.TryRepair(InfixExpressionParser.Parse("x * 3.5"), out var repaired).ShouldBeTrue();

        repaired.GetParameters<double>().ShouldHaveSingleItem().Value.ShouldBe(3.5);
    }

    [Fact]
    public void AFormulaThatIsSlightlyTooLong_LosesLittle()
    {
        var tree = InfixExpressionParser.Parse("log(x) * y + x * y + exp(x)");
        var searchSpace = Plain with { MaximumLength = tree.Length - 1 };

        searchSpace.TryRepair(tree, out var repaired).ShouldBeTrue();

        repaired.Length.ShouldBe(tree.Length - 1);
    }

    [Fact]
    public void Rules_AreRepairedToo()
    {
        var searchSpace = Plain with { Rules = [Symbols.Logarithm.AtMost(1), Symbols.Exponential.NoNesting(), ExpressionRule.RequireVariable("y")] };

        searchSpace.TryRepair(InfixExpressionParser.Parse("log(x) + log(x) * log(exp(x + exp(x)))"), out var repaired).ShouldBeTrue();

        searchSpace.GetRuleViolations(repaired).ShouldBeEmpty();
    }

    [Fact]
    public void ASpaceWithoutAFormula_HasNoRepair()
    {
        new ExpressionTreeSearchSpace(grammar: LogGrammar).ForResult(new ExpressionType(DType.Boolean)).TryRepair(Variable("x").Build(), out var repaired).ShouldBeFalse();
        repaired.ShouldBeNull();
    }

    // The source has a parameter with the same name and another declaration.
    [Fact]
    public void AnotherDeclarationOfAName_IsReplaced()
    {
        var searchSpace = new ExpressionTreeSearchSpace(25, 8, [Symbols.Addition, Symbols.Variable(["x"]), Symbols.Parameter("a", 1.0)]);

        searchSpace.TryRepair((Variable("x") + Parameter("a", 3)).Build(), out var repaired).ShouldBeTrue();

        searchSpace.Contains(repaired).ShouldBeTrue();
    }

    // Each parameter alone finds a start, but the second one does not find any after the draw of the first.
    [Fact]
    public void AFunctionWithoutAPossibleStart_IsNoReplacement()
    {
        var distribution = new UniformDoubleDistribution(0.0, 1.0);
        var function = Symbols.Define("f", t => t * Parameter(Symbols.Parameter(distribution)) + Parameter(Symbols.Parameter(distribution, minimum: 0.022, maximum: 0.023)));
        var searchSpace = new ExpressionTreeSearchSpace(8, 4, [Symbols.Variable(["y"]), function]);

        searchSpace.TryRepair(Variable("x").Build(), out var repaired).ShouldBeTrue();

        repaired.ToInfixString().ShouldBe("y");
    }

    // Random formulas with unknown symbols and columns, in spaces with random grammars, rules and types.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnyFormula_IsRepairedOrRefused(bool hasData)
    {
        var world = hasData ? SmallWorld.WithData : SmallWorld.Plain;
        var random = RandomNumberGenerator.Create(1);
        var source = new ExpressionTreeSearchSpace(60, 12, [.. Symbols.NumericOperations, Symbols.If, Symbols.Less, Symbols.Variable(["x", "y", "b", "unknown"]), Symbols.Parameter(1.0), Symbols.Constant(2.0)]);
        var (repairedCount, possibleCount) = (0, 0);
        foreach (var space in RestrictedSpace.Draw(world, random, 200, maximumLength: 20, maximumDepth: 7))
        {
            for (var i = 0; i < 5; i++)
            {
                var tree = ExpressionTree.FromNode(GrowTreeCreator.Create(random, source with { MaximumLength = random.NextInt(1, 61) }).Root, random);
                var hasFormula = space.SearchSpace.GetRootPlacement().CreateBuilder().ProjectedMinimumLength < int.MaxValue;
                possibleCount += hasFormula ? 1 : 0;
                var isRepaired = space.SearchSpace.TryRepair(tree, out var repaired);
                isRepaired.ShouldBe(repaired is not null);
                if (repaired is null)
                    continue;

                repairedCount++;
                space.IsValid(repaired).ShouldBeTrue(repaired.ToInfixString());
                space.SearchSpace.TryRepair(tree, out var again).ShouldBeTrue();
                again.ToInfixString().ShouldBe(repaired.ToInfixString(), "nothing is random");
            }
        }

        TestContext.Current.TestOutputHelper!.WriteLine($"{repairedCount} of {possibleCount} formulas repaired where a formula can exist");
        repairedCount.ShouldBeGreaterThan(possibleCount / 2);
    }

    // kind: a chain of functions, sums that grow to the left, and a sum of sums of the same node
    [Theory]
    [InlineData("chain", 200_000)]
    [InlineData("left", 200_000)]
    [InlineData("shared", 28)]
    public void AnEnormousFormula_NeedsLittleTime(string kind, int levelCount)
    {
        var random = RandomNumberGenerator.Create(0);
        var x = Variable("x").Build().Root;
        var node = Variable("unknown").Build().Root;
        for (var i = 0; i < levelCount; i++)
        {
            node = kind switch
            {
                "chain" => Symbols.Sine.CreateNode(random, node),
                "left" => Symbols.Addition.CreateNode(random, node, x),
                _ => Symbols.Addition.CreateNode(random, node, node)
            };
        }

        var tree = new ExpressionTree(node);
        foreach (var searchSpace in new[] { Plain, new ExpressionTreeSearchSpace(grammar: LogGrammar), Plain with { Rules = [Symbols.Addition.AtMost(3)] } })
        {
            var watch = Stopwatch.StartNew();
            searchSpace.TryRepair(tree, out var repaired).ShouldBeTrue();
            watch.Elapsed.TotalSeconds.ShouldBeLessThan(20);
            searchSpace.Contains(repaired).ShouldBeTrue();
        }
    }

    // Without limits, only the unknown variable at the bottom is wrong.
    [Fact]
    public void ADeepFormulaInASpaceWithoutLimits_IsRepaired()
    {
        var random = RandomNumberGenerator.Create(0);
        var searchSpace = new ExpressionTreeSearchSpace(int.MaxValue, int.MaxValue, [Symbols.Sine, Symbols.Variable(["x"])]);
        var node = Variable("unknown").Build().Root;
        for (var i = 0; i < 200_000; i++)
            node = Symbols.Sine.CreateNode(random, node);

        searchSpace.TryRepair(new ExpressionTree(node), out var repaired).ShouldBeTrue();
        searchSpace.Contains(repaired).ShouldBeTrue();
    }

    // The distribution of a new parameter never draws a number within these bounds. Only the production gives a start.
    [Fact]
    public void ABoundedParameter_StartsAsTheProductionSays()
    {
        foreach (var parameter in new[] { Parameter(10.0, minimum: 9.0, maximum: 11.0), Parameter("a", 10.0, minimum: 9.0, maximum: 11.0) })
        {
            new ExpressionTreeSearchSpace(grammar: new ExpressionGrammar(Model, [Model.Produces(parameter)])).TryRepair(Variable("x").Build(), out var repaired).ShouldBeTrue();
            repaired.GetParameters().ShouldHaveSingleItem().Number.ShouldBe(10.0);
        }
    }

    // Without a grammar, nobody gives a start. Then there is no repair, but no exception either.
    [Fact]
    public void AParameterWithoutAPossibleStart_IsNoReplacement()
    {
        var bounded = Symbols.Parameter(new UniformDoubleDistribution(0.0, 1.0), minimum: 9.0, maximum: 11.0);

        new ExpressionTreeSearchSpace(5, 3, [bounded]).TryRepair(Variable("x").Build(), out _).ShouldBeFalse();
        new ExpressionTreeSearchSpace(5, 3, [bounded, Symbols.Variable(["y"])]).TryRepair(Variable("x").Build(), out var repaired).ShouldBeTrue();
        repaired.ToInfixString().ShouldBe("y");
    }
}
