using HEAL.HeuristicLib.Composition;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Permutations;
using HEAL.HeuristicLib.SymbolicRegression;
using HEAL.HeuristicLib.TravelingSalesman;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.Analysis;

// An application names the results that programs outside the process may read, as tables of typed columns.
public class PublishedResultSpecs
{
    // A server lists and sends results without knowing the problem, the analyzers or the candidate type.
    [Fact]
    public async Task AServerSendsAnyPublishedResultWithoutKnowingItsTypes()
    {
        var problem = new TravelingSalesmanProblem();
        var algorithm = GeneticAlgorithm.For(problem, new RandomPermutationCreator(), new OrderCrossover(), new InversionMutator(),
            populationSize: 20, maximumGenerations: 10);
        var best = Analyzer.BestSoFar<Permutation>();
        var size = algorithm.Iterations.Trace(observation => observation.State.Population.EvaluatedCandidates.Count, [Clock.Elapsed]);
        var published = new ResultProjections(problem,
            best.ToTable("quality"),
            best.ToLatest("tour", point => point.Candidate,
                columns => [columns.Structured("stops", tour => tour, new PermutationConverter())]),
            size.ToTable("population", columns =>
                [columns.Real("seconds", entry => entry.At(Clock.Elapsed).TotalSeconds), columns.Integer("size", entry => entry.Value)]));
        var run = algorithm.CreateRun(problem, RandomNumberGenerator.Create(42), [best, size],
            cancellationToken: TestContext.Current.CancellationToken);
        var results = published.Open(run);

        await run.CompleteAsync();

        var sent = results.Descriptions.ToDictionary(description => description.Name, description => results.Read(description.Name));
        sent.Keys.ShouldBe(["quality", "tour", "population"], ignoreOrder: true);
        sent["quality"].Count.ShouldBe(run.Result(best).Count);
        sent["population"].Count.ShouldBe(10);
        var tour = sent["tour"].Columns.ShouldHaveSingleItem().ShouldBeOfType<ResultColumnData.Structured>().Values.ShouldHaveSingleItem();
        new PermutationConverter().Decode(tour).ShouldBe(run.Result(best).Latest!.Value.Candidate);
    }

    // The formula alone does not have the reported error, because the problem scales its output. The scaling belongs in the same
    // row, so that a reader never combines the values of two models.
    [Fact]
    public async Task AFittedModelIsPublishedWithItsScalingAndCanBeRebuiltFromText()
    {
        var problem = CreateRegressionProblem();
        var algorithm = GeneticAlgorithm.Create(new RampedHalfAndHalfTreeCreator(), new SubtreeCrossover(), new SubtreeMutator(),
            selector: TournamentSelector.For(problem, tournamentSize: 3), populationSize: 50, maximumGenerations: 10, mutationRate: 0.25);
        var best = Analyzer.BestSoFar<ExpressionTree>();
        var published = new ResultProjections(problem, best.ToLatest("model",
            point => (Point: point, Scaling: point.Candidate.ToRegressor().FitLinearScaling(problem.TrainingData).Parameters),
            columns =>
            [
                columns.Text("expression", row => row.Point.Candidate.ToInfixString(InfixConstantNotation.MarkAll), format: "infix"),
                columns.Real("slope", row => row.Scaling.Slope),
                columns.Real("intercept", row => row.Scaling.Intercept),
                .. columns.Objectives("training-mse", row => row.Point.Value)
            ]));
        var run = algorithm.CreateRun(problem, RandomNumberGenerator.Create(3), [best],
            cancellationToken: TestContext.Current.CancellationToken);

        await run.CompleteAsync();

        var page = published.Open(run).Read("model");
        var expression = page.Columns[0].ShouldBeOfType<ResultColumnData.Texts>().Values.ShouldHaveSingleItem();
        var numbers = page.Columns.Skip(1)
            .Select(column => column.ShouldBeOfType<ResultColumnData.Reals>().Values.ShouldHaveSingleItem())
            .ToArray();
        var rebuilt = new LinearlyScaledRegressor(InfixExpressionParser.Parse(expression).ToRegressor(), new(numbers[0], numbers[1]));
        MeanSquaredError(rebuilt, problem.TrainingData).ShouldBe(numbers[2], tolerance: numbers[2] * 1e-9);
    }

    private static double MeanSquaredError(LinearlyScaledRegressor model, RegressionData data)
    {
        return Metrics.MSE.Evaluate(model.Predict(data.Inputs).Values.Span, data.Target.Values.Span);
    }

    private static SymbolicRegressionProblem CreateRegressionProblem()
    {
        var x = Enumerable.Range(0, 40).Select(index => (index - 20) * 0.25).ToArray();
        var y = x.Select(value => (2.5 * value * value * value) + (100 * Math.Sin(value)) + 300).ToArray();
        var data = new RegressionData(new DataFrame([Series<double>.FromOwnedArray("x", x)]), Series<double>.FromOwnedArray("y", y));
        var searchSpace = new ExpressionTreeSearchSpace(15, 5, [Symbols.Addition, Symbols.Multiplication], ["x"],
            [new EvolvableConstantSymbol()]);
        return new(data, Metrics.MSE, searchSpace, useLinearScaling: true);
    }
}
