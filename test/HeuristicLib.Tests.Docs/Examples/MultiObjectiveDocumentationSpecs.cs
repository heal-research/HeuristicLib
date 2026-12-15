#region multi-objective-imports
using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
#endregion multi-objective-imports
#region multi-objective-hypervolume-imports
using HEAL.HeuristicLib.Analysis;
using HEAL.HeuristicLib.Inspection;
#endregion multi-objective-hypervolume-imports
using System.Globalization;
using System.Text.Json.Nodes;

namespace HEAL.HeuristicLib.Tests.Docs.Examples;

public sealed class MultiObjectiveDocumentationSpecs
{
    [Fact]
    public async Task TheExampleRunPrintsTheQuotedFrontAndDrawsIt()
    {
        // The page shows the output of an invariant-culture console.
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

        var problem = CreateProblem();
        var algorithm = CreateAlgorithm(problem);

#pragma warning disable xUnit1051 // The displayed program has no cancellation token.
        #region multi-objective-front
        var finalState = await algorithm.RunToCompletionAsync(problem, RandomNumberGenerator.Create(seed: 5));

        var front = ParetoFront.ExtractFrom(finalState.Population.EvaluatedCandidates, problem.Objective)
            .OrderBy(candidate => candidate.ObjectiveVector[0])
            .ToList();

        Console.WriteLine($"Nondominated: {front.Count} of {finalState.Population.EvaluatedCandidates.Count}");
        Console.WriteLine();
        Console.WriteLine(" material    volume   radius   height    h/r");

        foreach (var candidate in front.Where((_, index) => index % 12 == 0))
        {
            var radius = candidate.Candidate[0];
            var height = candidate.Candidate[1];

            Console.WriteLine(
                $"{candidate.ObjectiveVector[0],9:F1}{candidate.ObjectiveVector[1],10:F1}" +
                $"{radius,9:F2}{height,9:F2}{height / radius,7:F2}");
        }
        #endregion multi-objective-front
#pragma warning restore xUnit1051

        #region multi-objective-choice
        var choice = front.First(candidate => candidate.ObjectiveVector[1] >= 2000);

        Console.WriteLine(
            $"Cheapest design holding at least 2000: " +
            $"radius {choice.Candidate[0]:F2}, height {choice.Candidate[1]:F2}, " +
            $"material {choice.ObjectiveVector[0]:F1}");
        #endregion multi-objective-choice

        // The page quotes this output.
        PrintedOutput.Lines().ShouldBe([
            "Nondominated: 100 of 100",
            "",
            " material    volume   radius   height    h/r",
            "     69.2      43.6     2.10     3.14   1.50",
            "    398.1     609.8     4.63     9.05   1.95",
            "    723.6    1494.3     6.23    12.24   1.96",
            "   1073.8    2700.7     7.43    15.58   2.10",
            "   1337.8    3754.5     8.26    17.52   2.12",
            "   1610.7    4959.1     9.04    19.34   2.14",
            "   1868.7    6196.4     9.71    20.91   2.15",
            "   2117.8    7474.5    10.32    22.35   2.17",
            "   2359.4    8788.0    10.86    23.70   2.18",
            "Cheapest design holding at least 2000: radius 6.74, height 14.00, material 879.0"
        ]);

        // The same seed again, generation by generation, for the initial population and the hypervolume curve. The
        // curve accumulates the nondominated designs of every population, so it never decreases.
        IReadOnlyList<EvaluatedCandidate<RealVector>>? initial = null;
        (double Material, double Volume)[] archive = [];
        var hyperVolume = new List<double>();
        await foreach (var state in algorithm.RunStreaming(
                           problem, RandomNumberGenerator.Create(seed: 5), cancellationToken: TestContext.Current.CancellationToken))
        {
            initial ??= state.Population.EvaluatedCandidates;
            archive = Nondominated([
                .. archive,
                .. state.Population.EvaluatedCandidates.Select(design => (design.ObjectiveVector[0], design.ObjectiveVector[1]))
            ]);
            hyperVolume.Add(HyperVolume(archive));
        }

        FigureData.Write("multi-objective", new JsonObject
        {
            ["initial"] = Designs(initial!),
            ["front"] = Designs(front),
            ["choice"] = front.IndexOf(choice),
            ["generations"] = FigureData.Numbers(Enumerable.Range(1, hyperVolume.Count)),
            ["hyperVolume"] = FigureData.Numbers(hyperVolume.Select(value => value / 1e6))
        });
    }

    [Fact]
    public async Task TheHypervolumeAnalyzersPrintTheQuotedProgress()
    {
        // The page shows the output of an invariant-culture console.
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var problem = CreateProblem();
        var algorithm = CreateAlgorithm(problem);

#pragma warning disable xUnit1051 // The displayed program has no cancellation token.
        #region multi-objective-hypervolume
        var referencePoint = new ObjectiveVector(3000.0, 0.0);
        var evaluations = new Counter();

        var hyperVolume = algorithm.Evaluator.Invocations.TraceHyperVolume(
            referencePoint,
            clocks: [evaluations.Clock],
            retention: TraceRetention.OnChange());
        var archive = new ParetoFrontAnalyzer<RealVector>(
            problem.Objective,
            referencePoint,
            algorithm.Evaluator);

        var run = algorithm.CreateRun(
            problem,
            RandomNumberGenerator.Create(seed: 5),
            [
                hyperVolume,
                archive,
                algorithm.Evaluator.Invocations.CountingCandidates(evaluations)
            ]);
        await run.CompleteAsync();

        var curve = run.Result(hyperVolume).By(evaluations.Clock);
        foreach (var budget in new[] { 1_000, 5_000, 20_000 })
        {
            var point = curve.Last(entry => entry.Time <= budget);
            Console.WriteLine($"Hypervolume within {budget,6} evaluations: {point.Value:F0}");
        }

        Console.WriteLine($"Archived nondominated designs: {run.Result(archive).Count}");
        #endregion multi-objective-hypervolume
#pragma warning restore xUnit1051

        // The page quotes this output.
        PrintedOutput.Lines().ShouldBe([
            "Hypervolume within   1000 evaluations: 14087931",
            "Hypervolume within   5000 evaluations: 14112925",
            "Hypervolume within  20000 evaluations: 14116001",
            "Archived nondominated designs: 10440"
        ]);
    }

    private static FuncProblem<RealVector, BoundedRealVectorSearchSpace> CreateProblem()
    {
        #region multi-objective-problem
        var searchSpace = new BoundedRealVectorSearchSpace(
            length: 2,
            minimum: [2.0, 2.0],
            maximum: [12.0, 25.0]);

        var problem = new FuncProblem<RealVector, BoundedRealVectorSearchSpace>(
            (RealVector candidate) =>
            {
                var radius = candidate[0];
                var height = candidate[1];

                var material = 2 * Math.PI * radius * radius + 2 * Math.PI * radius * height;
                var volume = Math.PI * radius * radius * height;

                return new[] { material, volume };
            },
            searchSpace,
            MultiObjective.Create(ObjectiveDirection.Minimize, ObjectiveDirection.Maximize));
        #endregion multi-objective-problem

        return problem;
    }

    private static NSGA2<RealVector> CreateAlgorithm(FuncProblem<RealVector, BoundedRealVectorSearchSpace> problem)
    {
        #region multi-objective-algorithm
        var algorithm = NSGA2.Create(
            new UniformDistributedCreator(),
            new UniformArithmeticCrossover { Alpha = 0.7 },
            new GaussianMutator(positions: 0.2, mutationStrength: 0.1),
            selector: ParetoCrowdingTournamentSelector.For(problem, dominateOnEqualities: false, tournamentSize: 2),
            replacer: ParetoCrowdingReplacer.For(problem, dominateOnEqualities: false),
            populationSize: 100,
            maximumGenerations: 200);
        #endregion multi-objective-algorithm

        return algorithm;
    }

    // The designs that no other design beats on both less material and more volume. Sorted by material, each kept
    // design holds more than every cheaper one.
    private static (double Material, double Volume)[] Nondominated(IEnumerable<(double Material, double Volume)> designs)
    {
        var kept = new List<(double Material, double Volume)>();
        foreach (var design in designs.OrderBy(design => design.Material).ThenByDescending(design => design.Volume))
        {
            if (kept.Count == 0 || design.Volume > kept[^1].Volume)
            {
                kept.Add(design);
            }
        }

        return [.. kept];
    }

    // The area between the nondominated designs and the reference point (3000, 0) that some design dominates.
    private static double HyperVolume((double Material, double Volume)[] front)
    {
        var area = 0.0;
        var previousVolume = 0.0;
        foreach (var (material, volume) in front)
        {
            area += (3000 - material) * (volume - previousVolume);
            previousVolume = volume;
        }

        return area;
    }

    // Each design as material, volume, radius and height.
    private static JsonArray Designs(IEnumerable<EvaluatedCandidate<RealVector>> candidates)
    {
        return new JsonArray([.. candidates.Select(candidate => (JsonNode?)FigureData.Numbers([
            candidate.ObjectiveVector[0],
            candidate.ObjectiveVector[1],
            candidate.Candidate[0],
            candidate.Candidate[1]
        ]))]);
    }
}
