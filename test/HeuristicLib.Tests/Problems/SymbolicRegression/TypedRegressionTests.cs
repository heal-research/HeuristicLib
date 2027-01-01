using HEAL.HeuristicLib.Composition;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.Operators;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression;

/// <summary>Regression on tables that have other columns than one double per row.</summary>
public sealed class TypedRegressionTests
{
    // The target is 2 - 3 * (mean(spectrum) + temperature).
    private static readonly RegressionData Spectra = new(
        new DataFrame(
        [
            Series.FromRows("spectrum", [[0.0, 0.0], [0.0, 2.0], [0.0, 0.0], [0.0, 2.0]]),
            new Series<double>("temperature", [0.0, 0.0, 1.0, 1.0]),
            new Series<int>("count", [1, 2, 3, 4]),
            new Series<bool>("isHot", [false, false, true, true])
        ]),
        new Series<double>("y", [2.0, -1.0, -1.0, -4.0]));

    private static readonly ExpressionTreeSearchSpace Space = new(maximumLength: 12, maximumDepth: 6, inputs: Spectra.Inputs.Schema);

    [Theory]
    [InlineData("mean(spectrum) + temperature", 0.0)]
    [InlineData("param(2) - param(3) * (mean(spectrum) + temperature)", 0.0)]
    [InlineData("if(isHot, mean(spectrum) + param(1), mean(spectrum))", 0.0)]
    // A constant prediction becomes the mean of the target, which is -1.
    [InlineData("param(7)", 4.5)]
    public void AFormulaOverArrays_IsScoredWithLinearScaling(string formula, double expectedError)
    {
        var problem = new SymbolicRegressionProblem(Spectra, Space, useLinearScaling: true);
        var expression = InfixExpressionParser.Parse(formula, problem.SearchSpace);

        problem.Evaluate(expression)[0].ShouldBe(expectedError, tolerance: 1e-12);
    }

    [Fact]
    public void AnIntegerFormula_IsAlsoAPrediction()
    {
        var problem = new SymbolicRegressionProblem(Spectra, Space);

        problem.SearchSpace.RequiredResult.ShouldBe(new ExpressionType(DType.Float64));
        problem.SearchSpace.Contains(Variable("count").Build()).ShouldBeTrue();
        // The errors are 1, 3, 4 and 8.
        problem.Evaluate(Variable("count").Build())[0].ShouldBe((1.0 + 9.0 + 16.0 + 64.0) / 4.0);
    }

    [Fact]
    public void ASearchSpaceThatCannotPredict_IsRejected()
    {
        Should.Throw<ArgumentException>(() => new SymbolicRegressionProblem(Spectra, Space.ForResult(new ExpressionType(DType.Boolean)))).Message.ShouldContain("Boolean");
        // The table has another length than the search space expects.
        var inputs = new DataSchema([new("spectrum", DType.Float64, [3])]);
        Should.Throw<ArgumentException>(() => new SymbolicRegressionProblem(Spectra, new ExpressionTreeSearchSpace(inputs: inputs))).Message.ShouldContain("spectrum");
    }

    // The grammar and the rules hold for everything between creation and the best formula. Two runs with one seed agree.
    [Fact]
    public async Task ASearchWithAGrammarAndRules_FindsTheFormulaTwice()
    {
        var (model, input) = (new Nonterminal("model"), new Nonterminal("input"));
        var grammar = new ExpressionGrammar(model,
        [
            model.Produces(model + model), model.Produces(model * model), model.Produces(Mean(Variable("spectrum"))), model.Produces(Parameter(1.0)),
            model.Produces(input, weight: 3), .. input.ProducesAny(Variable("temperature"), Variable("count"))
        ]);
        var space = new ExpressionTreeSearchSpace(
            maximumLength: 12, maximumDepth: 6, inputs: Spectra.Inputs.Schema, grammar: grammar, rules: [Symbols.Mean.Exactly(1), ExpressionRule.RequireVariable("temperature")]);
        var problem = new SymbolicRegressionProblem(Spectra, space, useLinearScaling: true);
        var algorithm = GeneticAlgorithm.Create(
            new RampedHalfAndHalfTreeCreator(),
            new SubtreeCrossover { DonorSelection = PointSelection.PreferInternalNodes(0.9) },
            ChoosePerItemOperator.Create([.. SymbolicExpressionMutators.Default, new SubtreeInsertionMutator(), new ChildPromotionMutator()]),
            selector: TournamentSelector.For(problem, tournamentSize: 3),
            populationSize: 100,
            maximumGenerations: 15,
            mutationRate: 0.25);

        var results = new List<(string Formula, double Error)[]>();
        for (var run = 0; run < 2; run++)
        {
            var result = await algorithm.RunToCompletionAsync(problem, RandomNumberGenerator.Create(1), cancellationToken: TestContext.Current.CancellationToken);
            var formulas = result.Population.EvaluatedCandidates.Select(candidate => candidate.Candidate);
            formulas.ShouldAllBe(formula => WrittenStructure.Count(formula.Root, node => node.Symbol.Equals(Symbols.Mean)) == 1 && problem.SearchSpace.Contains(formula));
            results.Add([.. result.Population.EvaluatedCandidates.Select(candidate => (candidate.Candidate.ToInfixString(), candidate.ObjectiveVector[0]))]);
        }

        results[0].Min(entry => entry.Error).ShouldBe(0.0, tolerance: 1e-12);
        results[1].ShouldBe(results[0]);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task ASearchWithAllOperators_FindsTheFormula(int seed)
    {
        var space = new ExpressionTreeSearchSpace(
            maximumLength: 12, maximumDepth: 6, symbols: [.. Symbols.Defaults(Spectra.Inputs.Schema), Symbols.Element, Symbols.Segment], inputs: Spectra.Inputs.Schema);
        var problem = new SymbolicRegressionProblem(Spectra, space, useLinearScaling: true);
        var algorithm = GeneticAlgorithm.Create(
            new RampedHalfAndHalfTreeCreator(),
            new SubtreeCrossover(),
            ChoosePerItemOperator.Create(
                [new SubtreeMutator(), new SubtreeMutator { Creator = new ProbabilisticTreeCreator() }, new NodeReplacementMutator(), new ShrinkSubtreeMutator(), new LocalPerturbationMutator()],
                [1.0, 1.0, 1.0, 1.0, 1.0]),
            selector: TournamentSelector.For(problem, tournamentSize: 3),
            populationSize: 200,
            maximumGenerations: 30,
            mutationRate: 0.25) with
        {
            Refiner = new NumericParameterFittingRefiner { MaximumIterations = 1 }
        };

        var result = await algorithm.RunToCompletionAsync(problem, RandomNumberGenerator.Create(seed), cancellationToken: TestContext.Current.CancellationToken);

        var errors = result.Population.EvaluatedCandidates.Select(candidate => candidate.ObjectiveVector[0]).Where(double.IsFinite);
        errors.Min().ShouldBe(0.0, tolerance: 1e-12);
        result.Population.EvaluatedCandidates.ShouldAllBe(candidate => problem.SearchSpace.Contains(candidate.Candidate));
    }

    // The parameter decides only between integers, so the prediction changes in steps.
    [Theory]
    [InlineData("if(greater(temperature, param(0.3)), count, 2 * count)")]
    [InlineData("argmax(param(0.3) * spectrum)")]
    [InlineData("count")]
    public void AnIntegerFormula_IsNotFittedButDoesNotEndTheSearch(string formula)
    {
        var problem = new SymbolicRegressionProblem(Spectra, Space);
        var expression = InfixExpressionParser.Parse(formula);

        new NumericParameterFittingRefiner().RefineCandidate(expression, RandomNumberGenerator.Create(1), problem.SearchSpace, problem, TestContext.Current.CancellationToken).ShouldBeSameAs(expression);
    }

    [Fact]
    public void ANumberBesideArrays_IsFitted()
    {
        var problem = new SymbolicRegressionProblem(Spectra, Space);
        var expression = InfixExpressionParser.Parse("param(1) + param(1) * (mean(spectrum) + temperature)");

        var refined = new NumericParameterFittingRefiner().RefineCandidate(expression, RandomNumberGenerator.Create(1), problem.SearchSpace, problem, TestContext.Current.CancellationToken);

        problem.Evaluate(refined)[0].ShouldBe(0.0, tolerance: 1e-12);
    }
}
