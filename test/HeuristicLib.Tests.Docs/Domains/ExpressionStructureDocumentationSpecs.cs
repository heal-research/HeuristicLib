using HEAL.HeuristicLib.Composition;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.SymbolicRegression;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.Docs.Domains;

public sealed class ExpressionStructureDocumentationSpecs
{
    private static readonly DataSchema Inputs = new([new("pressure"), new("speed"), new("temperature")]);

    [Fact]
    public async Task ASearchFollowsAGrammar()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var inputs = Inputs;

        #region grammar
        var model = new Nonterminal("model");
        var input = new Nonterminal("input");
        var grammar = new ExpressionGrammar(model,
        [
            model.Produces(model + model),
            model.Produces(Parameter(1.0) * model),
            model.Produces(Log(input)),
            model.Produces(input, weight: 3),
            .. input.ProducesAny(Variable("pressure"), Variable("speed"), Variable("temperature"))
        ]);

        var searchSpace = new ExpressionTreeSearchSpace(maximumLength: 15, maximumDepth: 6, inputs: inputs, grammar: grammar);
        #endregion grammar

        #region grammar-contains
        var isAllowed = searchSpace.Contains(InfixExpressionParser.Parse("log(speed) + pressure"));         // true
        var isForbidden = !searchSpace.Contains(InfixExpressionParser.Parse("log(speed + pressure)"));      // true
        #endregion grammar-contains

        isAllowed.ShouldBeTrue();
        isForbidden.ShouldBeTrue();
        grammar.GetMatchingNonterminals(Variable("speed").Build()).ShouldBe([model, input]);

        var random = RandomNumberGenerator.Create(seed: 3);
        double[][] columns = [.. Enumerable.Range(0, 3).Select(_ => random.NextDoubles(40))];
        var target = columns[0].Zip(columns[1], (pressure, speed) => (2 * Math.Log(speed)) + pressure).ToArray();
        var data = new RegressionData(
            new DataFrame([new Series<double>("pressure", columns[0]), new Series<double>("speed", columns[1]), new Series<double>("temperature", columns[2])]),
            new Series<double>("friction", target));
        var problem = new SymbolicRegressionProblem(data, searchSpace);
        var algorithm = GeneticAlgorithm.Create(
            new RampedHalfAndHalfTreeCreator(),
            new SubtreeCrossover(),
            ChoosePerItemOperator.Create(new SubtreeMutator(), new NodeReplacementMutator(), new SubtreeInsertionMutator(), new ChildPromotionMutator()),
            selector: TournamentSelector.For(problem, tournamentSize: 3),
            populationSize: 100,
            maximumGenerations: 15,
            mutationRate: 0.25) with
        {
            Refiner = new NumericParameterFittingRefiner()
        };

        var result = await algorithm.RunToCompletionAsync(problem, RandomNumberGenerator.Create(seed: 1), cancellationToken: cancellationToken);

        result.Population.EvaluatedCandidates.ShouldAllBe(candidate => grammar.Contains(candidate.Candidate));
        result.Population.EvaluatedCandidates.Min(candidate => candidate.ObjectiveVector[0]).ShouldBeLessThan(1e-12);
    }

    [Fact]
    public void RulesRestrictSingleSymbols()
    {
        var inputs = Inputs;

        #region rules
        var searchSpace = new ExpressionTreeSearchSpace(
            inputs: inputs,
            symbols: [.. Symbols.NumericOperations, Symbols.Variable(["pressure", "speed", "temperature"]), Symbols.Parameter()],
            rules:
            [
                Symbols.Logarithm.OnlyOver("pressure", "speed"),
                Symbols.Exponential.NoNesting(),
                Symbols.Sine.NotInside(Symbols.Cosine),
                ExpressionRule.AnyOf(Symbols.Sine, Symbols.Cosine).AtMost(2),
                ExpressionRule.RequireVariable("pressure")
            ]);
        #endregion rules

        #region rule-violations
        var formula = InfixExpressionParser.Parse("exp(speed * exp(speed)) + log(temperature)");

        foreach (var violation in searchSpace.GetRuleViolations(formula))
        {
            var places = violation.Points.Select(point => point.ToExpression().ToInfixString());
            Console.WriteLine($"{violation.Rule.Description}: {string.Join(", ", places)}");
        }
        #endregion rule-violations

        searchSpace.GetRuleViolations(formula)
            .Select(violation => $"{violation.Rule.Description}: {string.Join(", ", violation.Points.Select(point => point.ToExpression().ToInfixString()))}".TrimEnd())
            .ShouldBe(
            [
                "log only over 'pressure' or 'speed': temperature",
                "exp not inside itself: exp(speed)",
                "at least 1 of 'pressure':"
            ]);
    }

    [Fact]
    public void AnOwnRuleRestrictsASearchToo()
    {
        #region use-own-rule
        var searchSpace = new ExpressionTreeSearchSpace(inputs: Inputs, rules: [new NoCancellation()]);
        #endregion use-own-rule

        var useless = InfixExpressionParser.Parse("log(speed - speed) + pressure");
        searchSpace.Contains(useless).ShouldBeFalse();
        searchSpace.GetRuleViolations(useless).Single().Points.Single().ToExpression().ToInfixString().ShouldBe("(speed - speed)");
        new RampedHalfAndHalfTreeCreator().Create(200, RandomNumberGenerator.Create(seed: 1), searchSpace).ShouldAllBe(tree => searchSpace.Contains(tree));
    }

    [Fact]
    public void AFormulaFromElsewhereIsRepaired()
    {
        #region repair
        var searchSpace = new ExpressionTreeSearchSpace(
            maximumLength: 10, maximumDepth: 5, inputs: Inputs,
            rules: [Symbols.Logarithm.OnlyOver("pressure", "speed")]);
        var published = InfixExpressionParser.Parse("log(speed + density) * temperature");

        if (searchSpace.TryRepair(published, out var repaired))
            Console.WriteLine(repaired.ToInfixString());
        #endregion repair

        repaired.ShouldNotBeNull();
        searchSpace.Contains(repaired).ShouldBeTrue();
        repaired.ToInfixString().ShouldBe("(exp((speed + pressure)) * temperature)");
    }

    [Fact]
    public void OperatorsPreferSomePlaces()
    {
        #region point-selection
        var crossover = new SubtreeCrossover
        {
            DestinationSelection = PointSelection.PreferInternalNodes(0.9),
            DonorSelection = PointSelection.Prefer(new PreferPartsWith(ExpressionRule.Variables("pressure")))
        };
        var mutator = new SubtreeMutator { PointSelection = PointSelection.PreferInternalNodes(0.9) };
        #endregion point-selection

        var searchSpace = new ExpressionTreeSearchSpace(inputs: Inputs);
        SearchConfigurationValidation.Validate(mutator, searchSpace).IsValid.ShouldBeTrue();
        var parents = new Parents<ExpressionTree>(InfixExpressionParser.Parse("speed + speed"), InfixExpressionParser.Parse("log(pressure) * temperature"));
        var random = RandomNumberGenerator.Create(seed: 1);
        for (var i = 0; i < 50; i++)
            crossover.CrossParents(parents, random, searchSpace).ToInfixString().ShouldContain("pressure");
    }
}

#region own-rule
/// <summary>Forbids to subtract a part from itself or to divide it by itself.</summary>
public sealed record NoCancellation : ExpressionRule
{
    public override string Description => "no part cancels itself out";

    public override bool IsSatisfiedBy(ExpressionTree tree) => FindViolations(tree).IsEmpty;

    protected override ValueArray<ExpressionPoint> FindViolations(ExpressionTree tree)
    {
        return [.. tree.RootPoint.TraversePreOrder().Where(CancelsOut)];
    }

    private static bool CancelsOut(ExpressionPoint point)
    {
        return (point.Node.Symbol == Symbols.Subtraction || point.Node.Symbol == Symbols.Division)
            && point.Child(0).Node.Equals(point.Child(1).Node);
    }
}
#endregion own-rule

#region own-preference
/// <summary>Prefers parts that contain one of the selected symbols.</summary>
public sealed record PreferPartsWith(ExpressionSelector Selector) : IExpressionPointPreference
{
    public void Rank(
        IRandomNumberGenerator random, IReadOnlyList<ExpressionPoint> candidates, ExpressionPoint? destination, Span<int> priorities)
    {
        for (var i = 0; i < candidates.Count; i++)
            priorities[i] = candidates[i].TraversePreOrder().Any(Selector.Matches) ? 1 : 0;
    }
}
#endregion own-preference
