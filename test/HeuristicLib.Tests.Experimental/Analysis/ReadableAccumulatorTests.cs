using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.IntegerVectors;
using HEAL.HeuristicLib.Permutations;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;
using HEAL.HeuristicLib.TravelingSalesman;

namespace HEAL.HeuristicLib.Tests.Analysis;

// The accumulators can be read during a run, although their live views cannot.
public sealed class ReadableAccumulatorTests
{
    private static readonly ObjectiveDirections TwoMinimized =
        new([ObjectiveDirection.Minimize, ObjectiveDirection.Minimize], totalOrderComparer: null);

    public static TheoryData<int> Seeds => [.. Enumerable.Range(1, 20)];

    [Theory]
    [MemberData(nameof(Seeds))]
    public void AFront_BringsEveryReaderToThePresentPoints(int seed)
    {
        var front = new ParetoFront<int>(new ObjectiveVector(100, 100), TwoMinimized);

        RowSourceChecks.CheckRandomHistories(front, random =>
        {
            if (random.Next(20) == 0)
                front.Clear();
            else
                front.AddPoints([Point(random.Next(12), random.Next(12)), Point(random.Next(12), random.Next(12))]);
        }, () => front.Points, seed);
    }

    [Fact]
    public void ADominatedPoint_SendsNothing()
    {
        var front = new ParetoFront<int>(new ObjectiveVector(100, 100), TwoMinimized);
        var reader = new RowReader<EvaluatedCandidate<int>>(front);
        front.AddPoints([Point(1, 4), Point(4, 1)]);
        reader.Read().ShouldBe(2);

        front.AddPoints([Point(5, 5)]);

        reader.Read().ShouldBe(0);
    }

    // The first point of the batch is on the front although the second one fails.
    [Fact]
    public void AFailingBatch_StillSendsItsFirstPoints()
    {
        var front = new ParetoFront<int>(new ObjectiveVector(100, 100), TwoMinimized);
        var reader = new RowReader<EvaluatedCandidate<int>>(front);
        reader.Read();

        Should.Throw<Exception>(() => front.AddPoints([Point(1, 4), new EvaluatedCandidate<int>(0, new ObjectiveVector(1))]));

        reader.Read().ShouldBe(1);
        reader.Rows.ShouldBe([Point(1, 4)]);
    }

    // Each step replaces the point of the step before or stands beside it, so a torn front has a dominated point.
    [Fact]
    public async Task AFront_CanBeReadWhileTheRunRecords()
    {
        var front = new ParetoFront<int>(new ObjectiveVector(0, 0), TwoMinimized);

        await RowSourceChecks.CheckConcurrentReads(front, step => front.AddPoints([Point(-step, step % 5), Point(step % 5, -step)]), rows =>
        {
            foreach (var row in rows)
                rows.ShouldNotContain(other => other.ObjectiveVector[0] < row.ObjectiveVector[0]
                    && other.ObjectiveVector[1] < row.ObjectiveVector[1]);
        });
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void AGenealogy_BringsEveryReaderToThePresentNodes(int seed)
    {
        // Every third history forgets old generations and every third one mixes both.
        var graph = new GenealogyGraph<int>(EqualityComparer<int>.Default);
        RowSourceChecks.CheckACursorBeyondTheRows(graph);
        graph.SetAsNewGeneration([1, 2, 3]);

        RowSourceChecks.CheckRandomHistories(graph, random =>
        {
            var current = graph.CurrentGeneration.Select(node => node.Value).ToArray();
            if (random.Next(4) == 0)
                graph.SetAsNewGeneration(random.GetItems(current, 3), saveSpace: seed % 3 == 0 || (seed % 3 == 1 && random.Next(2) == 0));
            else
                graph.AddConnection(random.GetItems(current, 2), random.Next(30));
        }, () => Present(graph), seed);
    }

    // A graph can have hundreds of thousands of nodes, so a reader must not receive the closed generations again.
    [Fact]
    public void AGenealogy_SendsOnlyTheGenerationsThatCanHaveChanged()
    {
        var graph = new GenealogyGraph<int>(EqualityComparer<int>.Default);
        var reader = new RowReader<GenealogyRow<int>>(graph);
        graph.SetAsNewGeneration([1, 2, 3]);
        reader.Read().ShouldBe(3);

        graph.AddConnection([1, 2], 4);
        reader.Read().ShouldBe(4);
        graph.SetAsNewGeneration([4, 1]);
        reader.Read().ShouldBe(6);
        graph.AddConnection([4], 5);

        reader.Read().ShouldBe(3);
        reader.Rows.ShouldBe(Present(graph));
    }

    [Fact]
    public async Task AGenealogy_CanBeReadWhileTheRunRecords()
    {
        var graph = new GenealogyGraph<int>(EqualityComparer<int>.Default);
        graph.SetAsNewGeneration([0]);

        await RowSourceChecks.CheckConcurrentReads(graph, step =>
        {
            if (step % 10 == 9)
                graph.SetAsNewGeneration([step], saveSpace: step % 1000 != 999);
            else
                graph.AddConnection([step - (step % 10) - 1, step - 1], step);
        }, rows =>
        {
            rows.Select(row => row.Id).ShouldBeUnique();
            var ids = rows.Select(row => row.Id).ToHashSet();
            rows.SelectMany(row => row.Parents).ShouldAllBe(parent => ids.Contains(parent));
        });
    }

    [Fact]
    public void RanksOfClosedGenerations_AreAppended()
    {
        var graph = new GenealogyGraph<int>(EqualityComparer<int>.Default);
        var state = new RankState<int>(graph);
        var reader = new RowReader<ValueArray<double>>(state);
        graph.SetAsNewGeneration([1, 2]);

        for (var generation = 1; generation <= 3; generation++)
        {
            graph.AddConnection([1], 2 + generation);
            graph.SetAsNewGeneration([1, 2 + generation]);
            state.RecordRanks();
            reader.Read().ShouldBe(1);
            reader.Read().ShouldBe(0);
        }

        reader.Rows.ShouldBe(state.Ranks.Select(row => row.ToValueArray()));
    }

    [Fact]
    public async Task Ranks_CanBeReadWhileTheRunRecords()
    {
        var graph = new GenealogyGraph<int>(EqualityComparer<int>.Default);
        var state = new RankState<int>(graph);
        graph.SetAsNewGeneration([0]);

        await RowSourceChecks.CheckConcurrentReads(state, step =>
        {
            graph.SetAsNewGeneration([step], saveSpace: true);
            state.RecordRanks();
        }, rows => rows.ShouldAllBe(row => row.Count == 1));

        state.Ranks.Count.ShouldBe(20_000);
    }

    [Fact]
    public void AFrontTable_HasTheDirectionsOfItsAnalyzer()
    {
        var problem = new TestFunctionProblem(new SphereFunction(2));
        var evaluator = new ProblemEvaluator<RealVector>();
        var directions = MultiObjective.Create(ObjectiveDirection.Maximize, ObjectiveDirection.Minimize);
        var analyzer = new ParetoFrontAnalyzer<RealVector>(directions, new ObjectiveVector(0, 0), evaluator);

        var published = new ResultProjections(problem, analyzer.ToTable("front", new RealVectorConverter()));

        published.Descriptions.ShouldHaveSingleItem().Columns.ShouldBe(
        [
            new ResultColumn("candidate", ResultColumnType.Structured, Format: "RealVector"),
            new ResultColumn("objective-1", ResultColumnType.Real, ObjectiveDirection.Maximize),
            new ResultColumn("objective-2", ResultColumnType.Real, ObjectiveDirection.Minimize)
        ]);
    }

    [Fact]
    public void AFrontTable_HasTheCandidatesAndObjectivesOfTheFront()
    {
        var problem = new TestFunctionProblem(new SphereFunction(2));
        var algorithm = GeneticAlgorithm.For(problem, new RealVectors.UniformDistributedCreator(problem.SearchSpace),
            new UniformArithmeticCrossover(), new GaussianMutator(1.0, 0.1), populationSize: 6, maximumGenerations: 3);
        var analyzer = new ParetoFrontAnalyzer<RealVector>(problem.Objective, new ObjectiveVector(100), algorithm.Evaluator);
        var run = algorithm.CreateRun(problem, RandomNumberGenerator.Create(1), [analyzer],
            cancellationToken: TestContext.Current.CancellationToken);
        run.Complete();

        var page = new ResultProjections(problem, analyzer.ToTable("front", new RealVectorConverter())).Open(run).Read("front");

        var points = run.Result(analyzer).Points;
        page.Columns.ShouldBe(
        [
            new ResultColumnData.Structured([.. points.Select(point => new RealVectorConverter().Encode(point.Candidate))]),
            new ResultColumnData.Reals([.. points.Select(point => point.ObjectiveVector[0])])
        ]);
    }

    [Fact]
    public void AGenealogyTable_HasARowForEachNode()
    {
        var problem = new TravelingSalesmanProblem();
        var algorithm = GeneticAlgorithm.For(problem, new RandomPermutationCreator(), new OrderCrossover(), new InversionMutator(),
            populationSize: 4, maximumGenerations: 3);
        var genealogy = Analyzer.Genealogy(algorithm.Crossover, algorithm.Mutator, algorithm);
        var published = new ResultProjections(problem, genealogy.ToTable("genealogy", new PermutationConverter()));
        var run = algorithm.CreateRun(problem, RandomNumberGenerator.Create(1), [genealogy],
            cancellationToken: TestContext.Current.CancellationToken);
        run.Complete();

        var page = published.Open(run).Read("genealogy");

        published.Descriptions[0].Columns.Select(column => column.Name)
            .ShouldBe(["id", "generation", "layer", "rank", "candidate", "parents"]);
        var rows = Present(run.Result(genealogy)).ToArray();
        page.Columns.ShouldBe(
        [
            Integers(row => row.Id), Integers(row => row.Generation), Integers(row => row.Layer), Integers(row => row.Rank),
            new ResultColumnData.Structured([.. rows.Select(row => new PermutationConverter().Encode(row.Candidate))]),
            new ResultColumnData.Structured([.. rows.Select(row => new IntegerVectorConverter().Encode(new IntegerVector(row.Parents)))])
        ]);

        ResultColumnData Integers(Func<GenealogyRow<Permutation>, long> read) => new ResultColumnData.Integers([.. rows.Select(read)]);
    }

    private static EvaluatedCandidate<int> Point(int first, int second) => new((100 * first) + second, new ObjectiveVector(first, second));

    // The rows that the live graph has, for a graph that no run writes to.
    private static IEnumerable<GenealogyRow<T>> Present<T>(GenealogyGraph<T> graph)
        where T : notnull
    {
        return Enumerable.Range(0, graph.GenerationCount)
            .SelectMany(graph.Generation)
            .Select(node => new GenealogyRow<T>(node.Id, node.Generation, node.Layer, node.Rank, node.Value,
                [.. node.Parents.Select(parent => parent.Id).Order()]));
    }
}
