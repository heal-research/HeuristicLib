#region custom-problem-program-imports
using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Encodings.IntegerVectors;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Random;
#endregion custom-problem-program-imports
using System.Globalization;

namespace HEAL.HeuristicLib.Tests.Docs.Examples.CustomProblem;

public sealed class CustomProblemDocumentationSpecs
{
    [Fact]
    public async Task TheExampleRunPrintsTheQuotedPlan()
    {
        // The page shows the output of an invariant-culture console.
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

#pragma warning disable xUnit1051 // The displayed program has no cancellation token.
        #region custom-problem-program
        var workshop = new ProductionPlan(
            Products: ["stool", "chair", "table", "shelf"],
            ProfitPerUnit: [10, 18, 40, 14],
            CuttingHoursPerUnit: [1, 2, 4, 2],
            AssemblyHoursPerUnit: [2, 3, 5, 1],
            CuttingCapacity: 160,
            AssemblyCapacity: 140,
            MaximumBatchSize: 25);

        var problem = new ProductMixProblem(workshop);

        var algorithm = GeneticAlgorithm.Create(
            new UniformDistributedCreator(),
            new SinglePointCrossover(),
            new UniformMutator { Positions = 0.15 },
            selector: TournamentSelector.For(problem, tournamentSize: 3),
            populationSize: 300,
            maximumGenerations: 500,
            mutationRate: 0.4);

        var finalState = await algorithm.RunToCompletionAsync(
            problem,
            RandomNumberGenerator.Create(seed: 2));

        var best = finalState.Population.EvaluatedCandidates
            .Where(candidate => workshop.IsFeasible(candidate.Candidate))
            .MaxBy(candidate => candidate.ObjectiveVector[0])
            ?? throw new InvalidOperationException("The final population contains no feasible plan.");

        var (cutting, assembly) = workshop.Usage(best.Candidate);

        Console.WriteLine($"Profit: {workshop.Profit(best.Candidate):F0}");
        Console.WriteLine();

        for (var product = 0; product < workshop.Products.Length; product++)
        {
            Console.WriteLine($"  {workshop.Products[product],-6} {best.Candidate[product],3}");
        }

        Console.WriteLine();
        Console.WriteLine($"  cutting   {cutting,3:F0} / {workshop.CuttingCapacity:F0} hours");
        Console.WriteLine($"  assembly  {assembly,3:F0} / {workshop.AssemblyCapacity:F0} hours");
        #endregion custom-problem-program
#pragma warning restore xUnit1051

        // The page quotes this output.
        PrintedOutput.Lines().ShouldBe([
            "Profit: 1270",
            "",
            "  stool    0",
            "  chair    0",
            "  table   23",
            "  shelf   25",
            "",
            "  cutting   142 / 160 hours",
            "  assembly  140 / 140 hours"
        ]);
    }

    [Fact]
    public void ExhaustiveSearchFindsTheQuotedOptimum()
    {
        var workshop = Workshop();
        var optimum = 0.0;
        for (var stools = 0; stools <= workshop.MaximumBatchSize; stools++)
        {
            for (var chairs = 0; chairs <= workshop.MaximumBatchSize; chairs++)
            {
                for (var tables = 0; tables <= workshop.MaximumBatchSize; tables++)
                {
                    for (var shelves = 0; shelves <= workshop.MaximumBatchSize; shelves++)
                    {
                        int[] quantities = [stools, chairs, tables, shelves];
                        if (workshop.IsFeasible(quantities))
                        {
                            optimum = Math.Max(optimum, workshop.Profit(quantities));
                        }
                    }
                }
            }
        }

        optimum.ShouldBe(1270);
    }

    [Fact]
    public async Task TenSeedsReachTheQuotedProfits()
    {
        // The page states how often seeds 0 to 9 reach the optimum and where the others stop.
        var workshop = Workshop();
        var problem = new ProductMixProblem(workshop);
        var profits = new List<int>();
        for (var seed = 0; seed < 10; seed++)
        {
            var algorithm = GeneticAlgorithm.Create(
                new UniformDistributedCreator(),
                new SinglePointCrossover(),
                new UniformMutator { Positions = 0.15 },
                selector: TournamentSelector.For(problem, tournamentSize: 3),
                populationSize: 300,
                maximumGenerations: 500,
                mutationRate: 0.4);
            var finalState = await algorithm.RunToCompletionAsync(
                problem, RandomNumberGenerator.Create(seed: seed), cancellationToken: TestContext.Current.CancellationToken);
            profits.Add((int)finalState.Population.EvaluatedCandidates
                .Where(candidate => workshop.IsFeasible(candidate.Candidate))
                .Max(candidate => workshop.Profit(candidate.Candidate)));
        }

        profits.Order().ShouldBe([1258, 1258, 1270, 1270, 1270, 1270, 1270, 1270, 1270, 1270]);
    }

    private static ProductionPlan Workshop()
    {
        return new ProductionPlan(
            Products: ["stool", "chair", "table", "shelf"],
            ProfitPerUnit: [10, 18, 40, 14],
            CuttingHoursPerUnit: [1, 2, 4, 2],
            AssemblyHoursPerUnit: [2, 3, 5, 1],
            CuttingCapacity: 160,
            AssemblyCapacity: 140,
            MaximumBatchSize: 25);
    }
}
