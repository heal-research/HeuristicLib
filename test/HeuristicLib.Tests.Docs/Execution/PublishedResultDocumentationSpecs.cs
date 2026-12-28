#region published-imports
using HEAL.HeuristicLib;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Permutations;
using HEAL.HeuristicLib.TravelingSalesman;
#endregion published-imports

namespace HEAL.HeuristicLib.Tests.Docs.Execution;

#region published-client
// What a program outside the process keeps of the table "quality".
public sealed class QualityChart
{
    private readonly List<double> lengths = [];
    private string cursor = "";

    public IReadOnlyList<double> Lengths => lengths;

    public void Refresh(PublishedResults results)
    {
        if (!ResultCursor.TryParse(cursor, out var since))
            throw new FormatException("The text is no cursor.");
        var page = results.Read("quality", since);

        lengths.RemoveRange(page.Keep, lengths.Count - page.Keep);
        if (page.Columns[1] is ResultColumnData.Reals quality)
            lengths.AddRange(quality.Values);
        cursor = page.Next.ToString();
    }
}
#endregion published-client

public sealed class PublishedResultDocumentationSpecs
{
    [Fact]
    public async Task AProgramFollowsTheTablesOfARun()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        #region published-tables
        var problem = new TravelingSalesmanProblem();
        var algorithm = GeneticAlgorithm.For(problem,
            new RandomPermutationCreator(), new OrderCrossover(), new InversionMutator(),
            populationSize: 50, maximumGenerations: 100);
        var best = Analyzer.BestSoFar<Permutation>();

        var published = new ResultProjections(problem,
            best.ToTable("quality"),
            best.ToLatest("tour", point => point, columns =>
            [
                columns.Structured("stops", point => point.Candidate, new PermutationConverter()),
                .. columns.Objectives("length", point => point.Value)
            ]));
        #endregion published-tables

        #region published-descriptions
        foreach (var table in published.Descriptions)
        {
            foreach (var column in table.Columns)
            {
                var detail = column.Direction?.ToString() ?? column.Format;
                Console.WriteLine($"{table.Name}.{column.Name}: {column.Type} {detail}".TrimEnd());
            }
        }
        #endregion published-descriptions
        PrintedOutput.Lines().ShouldBe(
        [
            "quality.evaluations: Integer", "quality.quality: Real Minimize",
            "tour.stops: Structured Permutation", "tour.length: Real Minimize"
        ]);

        #region published-open
        var run = algorithm.CreateRun(problem, RandomNumberGenerator.Create(42), [best], cancellationToken: cancellationToken);
        var results = published.Open(run);
        #endregion published-open

        #region published-follow
        var chart = new QualityChart();
        var completion = Task.Run(() => run.CompleteAsync(), cancellationToken);
        while (!completion.IsCompleted)
        {
            chart.Refresh(results);
            await Task.Delay(TimeSpan.FromMilliseconds(20), cancellationToken);
        }
        await completion;
        chart.Refresh(results);
        #endregion published-follow

        chart.Lengths.ShouldBe(run.Result(best).Select(point => point.Value[0]));
        chart.Lengths.Count.ShouldBeGreaterThan(1);
        results.Read("tour").Count.ShouldBe(1);
    }

    [Fact]
    public async Task TracesAndSummariesChooseTheirColumns()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var problem = new TravelingSalesmanProblem();
        var algorithm = GeneticAlgorithm.For(problem, new RandomPermutationCreator(), new OrderCrossover(), new InversionMutator(),
            populationSize: 10, maximumGenerations: 5);

        #region published-trace
        var spread = algorithm.Iterations.TracePopulationQuality(clocks: [Clock.Elapsed]);
        var parents = algorithm.Crossover.Invocations.Aggregate(() => new SortedDictionary<int, int>(),
            (counts, observation) =>
            {
                foreach (var pair in observation.Parents)
                    counts[pair.Parent1[0]] = counts.GetValueOrDefault(pair.Parent1[0]) + 1;
            });

        var published = new ResultProjections(problem,
            spread.ToTable("population", columns =>
            [
                columns.Real("seconds", entry => entry.At(Clock.Elapsed).TotalSeconds),
                .. columns.Objectives("best", entry => entry.Value.Best),
                .. columns.Objectives("median", entry => entry.Value.Median)
            ]),
            parents.ToTable("first-stops", counts => counts, columns =>
            [
                columns.Integer("stop", entry => entry.Key),
                columns.Integer("parents", entry => entry.Value)
            ]));
        #endregion published-trace
        var run = algorithm.CreateRun(problem, RandomNumberGenerator.Create(42), [spread, parents], cancellationToken: cancellationToken);
        await run.CompleteAsync();

        var results = published.Open(run);
        results.Read("population").Count.ShouldBe(5);
        results.Read("first-stops").Count.ShouldBe(run.Result(parents).Value.Count);
    }
}
