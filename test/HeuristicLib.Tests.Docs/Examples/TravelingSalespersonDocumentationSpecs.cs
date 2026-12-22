#region traveling-salesperson-imports
using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Analysis;
using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Inspection;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems.TravelingSalesman;
using HEAL.HeuristicLib.Random;
#endregion traveling-salesperson-imports
using System.Globalization;
using System.Text.Json.Nodes;

namespace HEAL.HeuristicLib.Tests.Docs.Examples;

public sealed class TravelingSalespersonDocumentationSpecs
{
    private const double Optimum = 7542;

    [Fact]
    public async Task DistinctToursAreTracedPerGeneration()
    {
        var problem = TravelingSalesmanProblem.CreateDefault();
        var algorithm = GeneticAlgorithm.For(problem, populationSize: 10, maximumGenerations: 3);

        #region traveling-salesperson-distinct
        var distinctTours = algorithm.Iterations.Trace(observation =>
            observation.State.Population.EvaluatedCandidates
                .Select(evaluated => evaluated.Candidate)
                .Distinct()
                .Count());
        #endregion traveling-salesperson-distinct

        var run = algorithm.CreateRun(
            problem, RandomNumberGenerator.Create(seed: 1), [distinctTours], cancellationToken: TestContext.Current.CancellationToken);
        await run.CompleteAsync();

        var counts = run.Result(distinctTours).Snapshot().Values;
        counts.Length.ShouldBe(3);
        counts.ShouldAllBe(count => count >= 1 && count <= 10);
    }

    [Fact]
    public async Task TheExampleRunPrintsTheQuotedCurveAndDrawsItsTours()
    {
        // The page shows the output of an invariant-culture console. The test output folder holds berlin52.tsp.
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

#pragma warning disable xUnit1051 // The displayed program has no cancellation token.
        #region traveling-salesperson-program
        var instance = TsplibTspInstanceProvider.LoadData(
            "berlin52.tsp",
            bestQuality: 7542);
        var problem = new TravelingSalesmanProblem(instance.ToCoordinatesData());

        var algorithm = GeneticAlgorithm.For(
            problem,
            crossover: new EdgeRecombinationCrossover(),
            selector: TournamentSelector.For(problem, tournamentSize: 3),
            populationSize: 300,
            maximumGenerations: 1000,
            mutationRate: 0.25);

        var qualityAnalyzer = algorithm.Iterations.TracePopulationCandidates();
        var run = algorithm.CreateRun(
            problem, RandomNumberGenerator.Create(seed: 42), [qualityAnalyzer]);

        await run.CompleteAsync();

        var qualityCurve = run.Result(qualityAnalyzer).Snapshot().Values;
        var best = run.Result(qualityAnalyzer).RequireLatestValue().Best;

        Console.WriteLine($"Execution: {instance.Name}");
        Console.WriteLine($"Best tour length: {best.ObjectiveVector[0]:F0}");

        foreach (var (entry, generation) in
                 qualityCurve.Select((entry, index) => (entry, index + 1)))
        {
            if (generation % 100 != 0)
            {
                continue;
            }

            Console.WriteLine(
                $"{generation,4}: " +
                $"best {entry.Best.ObjectiveVector[0],8:F0}  " +
                $"median {entry.Median.ObjectiveVector[0],8:F0}  " +
                $"worst {entry.Worst.ObjectiveVector[0],8:F0}");
        }
        #endregion traveling-salesperson-program
#pragma warning restore xUnit1051

        // The page quotes this output.
        PrintedOutput.Lines().ShouldBe([
            "Execution: berlin52",
            "Best tour length: 7986",
            " 100: best     8340  median     8494  worst    11043",
            " 200: best     8005  median     8005  worst    10280",
            " 300: best     7986  median     7986  worst    10421",
            " 400: best     7986  median     7986  worst    10380",
            " 500: best     7986  median     7986  worst    10499",
            " 600: best     7986  median     7986  worst    10896",
            " 700: best     7986  median     7986  worst    10277",
            " 800: best     7986  median     7986  worst    10927",
            " 900: best     7986  median     7986  worst    10277",
            "1000: best     7986  median     7986  worst    10705"
        ]);

        int[] tourGenerations = [1, 25, 50, 1000];
        var tours = new JsonArray();
        foreach (var generation in tourGenerations)
        {
            var tour = qualityCurve[generation - 1].Best;
            tours.Add(new JsonObject
            {
                ["generation"] = generation,
                ["length"] = Math.Round(tour.ObjectiveVector[0]),
                ["tour"] = FigureData.Numbers(tour.Candidate)
            });
        }

        var coordinates = instance.ToCoordinatesData().Coordinates;
        FigureData.Write("traveling-salesperson", new JsonObject
        {
            ["optimum"] = Optimum,
            ["cities"] = new JsonArray([.. coordinates.Select(city => (JsonNode?)FigureData.Numbers([city.X, city.Y]))]),
            ["tours"] = tours,
            ["x"] = FigureData.Numbers(Enumerable.Range(1, qualityCurve.Length)),
            ["series"] = new JsonObject
            {
                ["best"] = FigureData.Numbers(qualityCurve.Select(entry => AboveOptimum(entry.Best.ObjectiveVector[0]))),
                ["median"] = FigureData.Numbers(qualityCurve.Select(entry => AboveOptimum(entry.Median.ObjectiveVector[0]))),
                ["worst"] = FigureData.Numbers(qualityCurve.Select(entry => AboveOptimum(entry.Worst.ObjectiveVector[0])))
            }
        });
    }

    private static double AboveOptimum(double length)
    {
        return (length / Optimum - 1) * 100;
    }
}
