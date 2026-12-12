#region getting-started-imports
using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems.TestFunctions;
using HEAL.HeuristicLib.Random;
#endregion getting-started-imports
using System.Globalization;
using System.Text.Json.Nodes;
using HEAL.HeuristicLib.Analysis;

namespace HEAL.HeuristicLib.Tests.Docs.GettingStarted;

public sealed class GettingStartedDocumentationSpecs
{
    [Fact]
    public async Task TheFirstProgramPrintsTheQuotedBestCandidate()
    {
        // The page shows the output of an invariant-culture console.
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

#pragma warning disable xUnit1051 // The displayed program has no cancellation token.
        #region getting-started-program
        var problem = new TestFunctionProblem(new RastriginFunction(dimension: 4));

        var algorithm = GeneticAlgorithm.Create(
            new UniformDistributedCreator(),
            new UniformArithmeticCrossover { Alpha = 0.7 },
            new GaussianMutator(positions: 0.2, mutationStrength: 0.15),
            populationSize: 200,
            maximumGenerations: 500,
            mutationRate: 0.2);

        var finalState = await algorithm.RunToCompletionAsync(
            problem,
            RandomNumberGenerator.Create(seed: 1));

        var best = finalState.Population.EvaluatedCandidates
            .MinBy(candidate => candidate.ObjectiveVector, problem.Objective.GetRequiredTotalOrder())!;

        Console.WriteLine($"Best objective: {best.ObjectiveVector[0]:F8}");
        Console.WriteLine($"Candidate: {string.Join(", ", best.Candidate.Select(x => x.ToString("F6")))}");
        #endregion getting-started-program
#pragma warning restore xUnit1051

        // The page quotes this output.
        PrintedOutput.Lines().ShouldBe([
            "Best objective: 0.00000013",
            "Candidate: 0.000020, 0.000010, 0.000000, -0.000013"
        ]);
    }

    [Fact]
    public async Task StreamingPrintsTheQuotedProgress()
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var problem = new TestFunctionProblem(new RastriginFunction(dimension: 4));
        var algorithm = GeneticAlgorithm.Create(
            new UniformDistributedCreator(),
            new UniformArithmeticCrossover { Alpha = 0.7 },
            new GaussianMutator(positions: 0.2, mutationStrength: 0.15),
            populationSize: 200,
            maximumGenerations: 500,
            mutationRate: 0.2);

#pragma warning disable xUnit1051 // The displayed program has no cancellation token.
        #region getting-started-streaming
        var generation = 0;

        await foreach (var state in algorithm.RunStreaming(
            problem,
            RandomNumberGenerator.Create(seed: 1)))
        {
            generation++;
            if (generation % 100 != 0)
            {
                continue;
            }

            var currentBest = state.Population.EvaluatedCandidates
                .MinBy(candidate => candidate.ObjectiveVector, problem.Objective.GetRequiredTotalOrder())!;

            Console.WriteLine($"Generation {generation,3}: {currentBest.ObjectiveVector[0]:F8}");
        }
        #endregion getting-started-streaming
#pragma warning restore xUnit1051

        // The page quotes this output.
        PrintedOutput.Lines().ShouldBe([
            "Generation 100: 0.00049811",
            "Generation 200: 0.00002272",
            "Generation 300: 0.00000262",
            "Generation 400: 0.00000050",
            "Generation 500: 0.00000013"
        ]);
    }

    [Fact]
    public async Task AFirstAnalysisRecordsTheBestSoFarCurveOfTheFirstOptimizer()
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var problem = new TestFunctionProblem(new RastriginFunction(dimension: 4));
        var algorithm = GeneticAlgorithm.Create(
            new UniformDistributedCreator(),
            new UniformArithmeticCrossover { Alpha = 0.7 },
            new GaussianMutator(positions: 0.2, mutationStrength: 0.15),
            populationSize: 200,
            maximumGenerations: 500,
            mutationRate: 0.2);
        var finalState = await algorithm.RunToCompletionAsync(
            problem, RandomNumberGenerator.Create(seed: 1), cancellationToken: TestContext.Current.CancellationToken);
        var finalBest = finalState.Population.EvaluatedCandidates
            .Min(candidate => candidate.ObjectiveVector[0]);
        var printed = new List<double>();

#pragma warning disable xUnit1051 // The displayed program has no cancellation token.
        #region getting-started-best-so-far
        var bestSoFar = Analyzer.BestSoFar<RealVector>();
        var run = algorithm.CreateRun(
            problem,
            RandomNumberGenerator.Create(seed: 1),
            [bestSoFar]);

        await run.CompleteAsync();

        var curve = run.Result(bestSoFar);
        Console.WriteLine($"Improvements: {curve.Count}");

        foreach (var budget in new[] { 1_000, 10_000, 50_000 })
        {
            var point = curve.Last(entry => entry.Evaluations <= budget);
            Console.WriteLine($"Best within {budget,6} evaluations: {point.Value[0]:F8}");
        }

        var last = curve.Last();
        Console.WriteLine($"Best reached at {last.Evaluations} evaluations: {last.Value[0]:F8}");
        #endregion getting-started-best-so-far
#pragma warning restore xUnit1051

        // The page quotes this output.
        PrintedOutput.Lines().ShouldBe([
            "Improvements: 76",
            "Best within   1000 evaluations: 6.30305031",
            "Best within  10000 evaluations: 0.00383421",
            "Best within  50000 evaluations: 0.00001091",
            "Best reached at 97200 evaluations: 0.00000013"
        ]);

        foreach (var budget in new[] { 1_000, 10_000, 50_000 })
            printed.Add(curve.Last(entry => entry.Evaluations <= budget).Value[0]);

        // The curve covers every evaluated candidate, including offspring that replacement
        // discarded, so it can only match or beat the best member of the final population.
        curve.Count.ShouldBeGreaterThan(1);
        curve.Select(entry => entry.Value[0]).ShouldBeInOrder(SortDirection.Descending);
        printed.ShouldBeInOrder(SortDirection.Descending);
        last.Value[0].ShouldBeLessThanOrEqualTo(finalBest);
    }

    [Fact]
    public async Task TheProgressFigureShowsEveryGenerationOfTheStreamedRun()
    {
        var problem = new TestFunctionProblem(new RastriginFunction(dimension: 4));
        var algorithm = GeneticAlgorithm.Create(
            new UniformDistributedCreator(),
            new UniformArithmeticCrossover { Alpha = 0.7 },
            new GaussianMutator(positions: 0.2, mutationStrength: 0.15),
            populationSize: 200,
            maximumGenerations: 500,
            mutationRate: 0.2);

        var generations = new List<int>();
        var best = new List<double>();
        var median = new List<double>();
        var worst = new List<double>();
        await foreach (var state in algorithm.RunStreaming(
                           problem, RandomNumberGenerator.Create(seed: 1), cancellationToken: TestContext.Current.CancellationToken))
        {
            var values = state.Population.EvaluatedCandidates
                .Select(candidate => candidate.ObjectiveVector[0])
                .Order()
                .ToArray();
            generations.Add(generations.Count + 1);
            best.Add(values[0]);
            median.Add(values[values.Length / 2]);
            worst.Add(values[^1]);
        }

        // The page prints the best objective of every hundredth generation.
        double[] printed = [0.00049811, 0.00002272, 0.00000262, 0.00000050, 0.00000013];
        for (var i = 0; i < printed.Length; i++)
            Math.Round(best[(i + 1) * 100 - 1], 8).ShouldBe(printed[i]);

        FigureData.Write("getting-started-convergence", new JsonObject
        {
            ["x"] = FigureData.Numbers(generations),
            ["series"] = new JsonObject
            {
                ["best"] = FigureData.Numbers(best),
                ["median"] = FigureData.Numbers(median),
                ["worst"] = FigureData.Numbers(worst)
            }
        });
    }
}
