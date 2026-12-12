#region compare-algorithms-imports
using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Analysis;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Experiments;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems.TestFunctions;
using HEAL.HeuristicLib.Random;
#endregion compare-algorithms-imports
using System.Globalization;
using System.Text.Json.Nodes;

namespace HEAL.HeuristicLib.Tests.Docs.Examples;

public sealed class CompareAlgorithmsDocumentationSpecs
{
    [Fact]
    public async Task AGeneticAlgorithmAndAHillClimberAreComparedAtTheSameBudget()
    {
        // The page shows the output of an invariant-culture console.
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

#pragma warning disable xUnit1051 // The displayed program has no cancellation token.
        #region compare-algorithms-program
        const int budget = 20_000;
        (string Name, ITestFunction Function)[] functions =
        [
            ("Sphere", new SphereFunction(dimension: 10)),
            ("Rastrigin", new RastriginFunction(dimension: 10))
        ];

        var rows = new List<(string Label, double[] Qualities, double Evaluations)>();
        foreach (var (name, function) in functions)
        {
            var problem = new TestFunctionProblem(function);
            var creator = new UniformDistributedCreator();

            var geneticAlgorithm = GeneticAlgorithm.Create(
                creator,
                new UniformArithmeticCrossover { Alpha = 0.7 },
                new GaussianMutator(positions: 0.2, mutationStrength: 0.15),
                populationSize: 100,
                maximumGenerations: null,
                mutationRate: 0.2);
            var hillClimber = HillClimber.Create(
                creator,
                new GaussianMutator(positions: 1.0, mutationStrength: 0.1));

            rows.Add(await Summarize(problem, $"{name}, GA",
                geneticAlgorithm.LimitedToCandidates(geneticAlgorithm.Evaluator, budget)));
            rows.Add(await Summarize(problem, $"{name}, hill climber",
                hillClimber.LimitedToCandidates(hillClimber.Evaluator, budget)));
        }

        Console.WriteLine("configuration                best     median      worst  evaluations");
        foreach (var (label, qualities, evaluations) in rows)
        {
            var median = (qualities[9] + qualities[10]) / 2;
            Console.WriteLine($"{label,-24}{qualities[0],10:G3}{median,11:G3}{qualities[^1],11:G3}{evaluations,13:F0}");
        }

        static async Task<(string, double[], double)> Summarize<TSearchState>(
            TestFunctionProblem problem, string label, IAlgorithm<RealVector, TSearchState> algorithm)
            where TSearchState : class, ISearchState
        {
            var best = Analyzer.BestSoFar<RealVector>();
            var run = algorithm.Repeat(20).CreateRun(problem, RandomNumberGenerator.Create(seed: 999), [best]);
            await run.CompleteAsync();

            var qualities = run.Trials
                .Select(trial => trial.Run.Result(best).Last(point => point.Evaluations <= budget).Value[0])
                .Order()
                .ToArray();
            var evaluations = run.Trials.Average(trial => trial.Run.Result(best.Evaluations).CurrentCount);

            return (label, qualities, evaluations);
        }
        #endregion compare-algorithms-program
#pragma warning restore xUnit1051

        PrintedOutput.Lines().Skip(1).ShouldBe(Expected);
        var series = new JsonArray();
        foreach (var (label, qualities, evaluations) in rows)
        {
            series.Add(new JsonObject
            {
                ["label"] = label,
                ["qualities"] = FigureData.Numbers(qualities),
                ["evaluations"] = Math.Round(evaluations)
            });
        }
        FigureData.Write("compare-algorithms", new JsonObject { ["budget"] = budget, ["series"] = series });
    }

    // The page quotes these rows.
    private static readonly string[] Expected =
    [
        "Sphere, GA                9.68E-06   2.16E-05   4.34E-05        20000",
        "Sphere, hill climber        0.0122     0.0298     0.0514         4421",
        "Rastrigin, GA              0.00439       2.99       4.98        20000",
        "Rastrigin, hill climber       42.1        103        167          751"
    ];
}
