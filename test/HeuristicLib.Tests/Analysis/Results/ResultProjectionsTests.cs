using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Experiments;
using HEAL.HeuristicLib.Permutations;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Analysis;

public sealed class ResultProjectionsTests
{
    private static readonly IProblem<int, DummySearchSpace<int>> Problem = MetaAlgorithmTestHelpers.CreateIntegerProblem();

    [Fact]
    public void ACurve_IsDescribedBeforeAnyRunExists()
    {
        var published = new ResultProjections(Problem, Analyzer.BestSoFar<int>().ToTable("quality"));

        published.Descriptions.ShouldBe(
        [
            new ResultDescription("quality",
            [
                new ResultColumn("evaluations", ResultColumnType.Integer),
                new ResultColumn("quality", ResultColumnType.Real, Problem.Objective.Directions[0])
            ])
        ]);
    }

    [Fact]
    public void ReadsDuringARun_AddUpToTheCompleteTable()
    {
        var best = Analyzer.BestSoFar<int>(retention: TraceRetention.EveryObservation());
        var run = CreateRun([best]);
        var results = new ResultProjections(Problem, best.ToTable("quality")).Open(run);
        var evaluations = new List<long>();
        var cursor = default(ResultCursor);

        foreach (var _ in run.Stream())
            Read();
        Read();

        evaluations.ShouldBe(run.Result(best).Select(point => point.Evaluations));
        evaluations.Count.ShouldBeGreaterThan(1);

        void Read()
        {
            var page = results.Read("quality", cursor);
            page.Keep.ShouldBe(evaluations.Count);
            evaluations.AddRange(Integers(page, 0));
            ResultCursor.TryParse(page.Next.ToString(), out cursor).ShouldBeTrue();
        }
    }

    [Fact]
    public void EveryColumnType_HoldsTheValuesOfTheRows()
    {
        var algorithm = new AdditiveStepAlgorithm(1);
        var trace = algorithm.Evaluator.Invocations.Trace(observation => observation.Candidates[0]);
        var published = new ResultProjections(Problem, trace.ToTable("values", columns =>
        [
            columns.Integer("integer", entry => entry.Value),
            columns.Real("real", entry => entry.Value / 2.0, ObjectiveDirection.Maximize),
            columns.Text("text", entry => $"<{entry.Value}>", "tag"),
            columns.Structured("structured", entry => Permutation.Range(entry.Value), new PermutationConverter())
        ]));
        var run = algorithm.CreateRun(Problem, RandomNumberGenerator.Create(1), [trace],
            cancellationToken: TestContext.Current.CancellationToken);
        run.Complete();

        var page = published.Open(run).Read("values");

        var value = run.Result(trace).ShouldHaveSingleItem().Value;
        published.Descriptions[0].Columns.ShouldBe(
        [
            new("integer", ResultColumnType.Integer), new("real", ResultColumnType.Real, ObjectiveDirection.Maximize),
            new("text", ResultColumnType.Text, Format: "tag"), new("structured", ResultColumnType.Structured, Format: "Permutation")
        ]);
        page.Columns.ShouldBe(
        [
            new ResultColumnData.Integers([value]), new ResultColumnData.Reals([value / 2.0]), new ResultColumnData.Texts([$"<{value}>"]),
            new ResultColumnData.Structured([new PermutationConverter().Encode(Permutation.Range(value))])
        ]);
    }

    [Fact]
    public void SeveralObjectives_AreNumberedColumnsWithTheirDirections()
    {
        var objective = MultiObjective.Create(ObjectiveDirection.Minimize, ObjectiveDirection.Maximize);
        var problem = FuncProblem.Create((int value) => new ObjectiveVector(value, -value), DummySearchSpace<int>.Instance, objective);
        var best = Analyzer.BestSoFar<int>();

        var published = new ResultProjections(problem,
            best.ToTable("problem", columns => columns.Objectives("quality", point => point.Value)),
            best.ToTable("other", columns => columns.Objectives("quality", point => point.Value, SingleObjective.Maximize)));

        published.Descriptions.Select(description => description.Columns).ShouldBe(
        [
            [
                new("quality-1", ResultColumnType.Real, ObjectiveDirection.Minimize),
                new("quality-2", ResultColumnType.Real, ObjectiveDirection.Maximize)
            ],
            [new("quality", ResultColumnType.Real, ObjectiveDirection.Maximize)]
        ]);
    }

    [Fact]
    public void TwoInstancesOfOneAnalyzer_AreTwoTables()
    {
        var first = Analyzer.BestSoFar<int>();
        var second = Analyzer.BestSoFar<int>(retention: TraceRetention.LatestOnly());
        var run = CreateRun([first, second]);
        run.Complete();

        var results = new ResultProjections(Problem, first.ToTable("history"), second.ToTable("latest")).Open(run);

        results.Read("history").Count.ShouldBe(run.Result(first).Count);
        results.Read("history").Count.ShouldBeGreaterThan(1);
        results.Read("latest").Count.ShouldBe(1);
    }

    [Fact]
    public void TheLatestPoint_IsComputedOnlyWhenItIsAnotherOne()
    {
        var computed = 0;
        var best = Analyzer.BestSoFar<int>();
        var run = CreateRun([best]);
        var results = new ResultProjections(Problem, best.ToLatest("best", point =>
        {
            computed++;
            return point.Candidate * 10;
        }, columns => [columns.Integer("scaled", row => row), columns.Integer("again", row => row)])).Open(run);

        results.Read("best").Count.ShouldBe(0);
        run.Complete();
        var page = results.Read("best");
        results.Read("best", page.Next).Count.ShouldBe(0);

        results.Read("best").Columns.ShouldBe(page.Columns);

        Integers(page, 0).ShouldBe([run.Result(best).Latest!.Value.Candidate * 10L]);
        computed.ShouldBe(1);
    }

    [Fact]
    public void AnAggregate_IsSentAgainAfterEachUpdate()
    {
        var algorithm = new AdditiveStepAlgorithm(1);
        var totals = algorithm.Evaluator.Invocations.Aggregate(() => new SortedDictionary<int, int>(), (state, observation) =>
        {
            foreach (var candidate in observation.Candidates)
                state[candidate] = state.GetValueOrDefault(candidate) + 1;
        });
        var run = CreateRun(algorithm, [totals]);
        var results = new ResultProjections(Problem, totals.ToTable("totals", state => state,
            columns => [columns.Integer("candidate", entry => entry.Key), columns.Integer("count", entry => entry.Value)])).Open(run);

        var before = results.Read("totals");
        run.Complete();
        var after = results.Read("totals", before.Next);
        var again = results.Read("totals", after.Next);

        before.Count.ShouldBe(0);
        (after.Keep, after.Count).ShouldBe((0, run.Result(totals).Value.Count));
        Integers(after, 0).ShouldBe(run.Result(totals).Value.Keys.Select(key => (long)key));
        (again.Keep, again.Count).ShouldBe((after.Count, 0));
    }

    [Fact]
    public void ACursorOfAnotherOpenedTable_ReadsEverything()
    {
        var best = Analyzer.BestSoFar<int>();
        var published = new ResultProjections(Problem, best.ToTable("quality"), best.ToTable("same"));
        var run = CreateRun([best]);
        run.Complete();
        var results = published.Open(run);
        var complete = results.Read("quality");

        foreach (var foreign in new[] { published.Open(run).Read("quality", complete.Next), results.Read("same", complete.Next) })
            (foreign.Keep, foreign.Count).ShouldBe((0, complete.Count));
        results.Read("quality", complete.Next).Count.ShouldBe(0);
    }

    [Fact]
    public void AFailingColumn_LeavesTheOtherTablesReadable()
    {
        var best = Analyzer.BestSoFar<int>();
        var run = CreateRun([best]);
        var results = new ResultProjections(Problem, best.ToTable("quality"),
            best.ToTable("broken", columns => [columns.Integer("value", _ => throw new FormatException("no value"))])).Open(run);
        run.Complete();

        Should.Throw<FormatException>(() => results.Read("broken")).Message.ShouldBe("no value");

        results.Read("quality").Count.ShouldBeGreaterThan(0);
    }

    [Fact]
    public void TheFormatOfAStructuredColumn_IsAReadableNameOrTheGivenOne()
    {
        var best = Analyzer.BestSoFar<int>();
        ValueArray<double> values = [1.0];

        var published = new ResultProjections(Problem, best.ToTable("formats", columns =>
        [
            columns.Structured("default", _ => values, new RealArrayConverter()),
            columns.Structured("given", _ => values, new RealArrayConverter(), "weights")
        ]));

        published.Descriptions[0].Columns.Select(column => column.Format).ShouldBe(["ValueArray", "weights"]);
    }

    // A wrong page would destroy the copy of a reader, so the author of the source is told instead.
    [Theory]
    [InlineData(1, 0)]
    [InlineData(-1, 0)]
    [InlineData(0, -1)]
    public void ASourceThatBreaksItsContract_IsReported(int keep, long version)
    {
        var best = Analyzer.BestSoFar<int>();
        var results = new ResultProjections(Problem, ResultProjection.Create("wrong", best, _ => new FixedSource(new(keep, version, [7])),
            columns => [columns.Integer("value", row => row)])).Open(CreateRun([best]));

        Should.Throw<InvalidOperationException>(() => results.Read("wrong")).Message.ShouldContain("'wrong'");
    }

    [Fact]
    public void ARunThatFailed_KeepsItsRows()
    {
        var algorithm = new AdditiveStepAlgorithm(1);
        var trace = algorithm.Evaluator.Invocations.Trace(observation => observation.Candidates[0]);
        var failing = algorithm.Iterations.Observing(_ => throw new InvalidOperationException("stop"));
        var run = CreateRun(algorithm, [trace, failing]);
        var results = new ResultProjections(Problem,
            trace.ToTable("values", columns => [columns.Integer("value", entry => entry.Value)])).Open(run);

        Should.Throw<InvalidOperationException>(() => run.Complete());

        run.LifecycleState.ShouldBe(RunLifecycleState.Failed);
        results.Read("values").Count.ShouldBe(run.Result(trace).SampleCount);
        results.Read("values").Count.ShouldBeGreaterThan(0);
    }

    [Fact]
    public void ARunThatWasPaused_ContinuesItsTables()
    {
        var best = Analyzer.BestSoFar<int>();
        var run = CreateRun([best]);
        var results = new ResultProjections(Problem, best.ToTable("quality")).Open(run);

        foreach (var _ in run.Stream())
            if (results.Read("quality").Count == 2)
                run.RequestPause();
        run.LifecycleState.ShouldBe(RunLifecycleState.Paused);
        var paused = results.Read("quality");
        run.Complete();
        var rest = results.Read("quality", paused.Next);

        (paused.Count, rest.Keep, rest.Count).ShouldBe((2, 2, 2));
        Integers(paused, 0).Concat(Integers(rest, 0)).ShouldBe(run.Result(best).Select(point => point.Evaluations));
    }

    [Fact]
    public void ACanceledRun_KeepsItsRows()
    {
        using var cancellation = new CancellationTokenSource();
        var best = Analyzer.BestSoFar<int>();
        var run = CycleAlgorithm.Create(new AdditiveStepAlgorithm(-1)).CreateRun(Problem, RandomNumberGenerator.Create(1), [best],
            cancellationToken: cancellation.Token);
        var results = new ResultProjections(Problem, best.ToTable("quality")).Open(run);

        Should.Throw<OperationCanceledException>(() =>
        {
            foreach (var _ in run.Stream())
                if (results.Read("quality").Count == 3)
                    cancellation.Cancel();
        });

        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
        results.Read("quality").Count.ShouldBe(3);
    }

    [Fact]
    public void TwoRuns_HaveTheirOwnTables()
    {
        var best = Analyzer.BestSoFar<int>();
        var published = new ResultProjections(Problem, best.ToTable("quality"));
        var shorter = CreateRun([best], steps: 2);
        var longer = CreateRun([best], steps: 5);
        var (first, second) = (published.Open(shorter), published.Open(longer));

        shorter.Complete();
        second.Read("quality").Count.ShouldBe(0);
        longer.Complete();

        first.Read("quality").Count.ShouldBe(2);
        var foreign = second.Read("quality", first.Read("quality").Next);
        (foreign.Keep, foreign.Count).ShouldBe((0, 5));
    }

    [Fact]
    public void ARunOfAnotherProblem_IsRejected()
    {
        var best = Analyzer.BestSoFar<int>();
        var published = new ResultProjections(MetaAlgorithmTestHelpers.CreateIntegerProblem(), best.ToTable("quality"));

        Should.Throw<ArgumentException>(() => published.Open(CreateRun([best]))).ParamName.ShouldBe("run");
    }

    [Fact]
    public void ARunWithoutTheAnalyzer_IsRejected()
    {
        var published = new ResultProjections(Problem, Analyzer.BestSoFar<int>().ToTable("quality"));

        Should.Throw<InvalidOperationException>(() => published.Open(CreateRun([]))).Message.ShouldContain("does not hold");
    }

    [Fact]
    public void AnUnknownName_IsReported()
    {
        var best = Analyzer.BestSoFar<int>();
        var results = new ResultProjections(Problem, best.ToTable("quality")).Open(CreateRun([best]));

        Should.Throw<KeyNotFoundException>(() => results.Read("Quality")).Message.ShouldContain("Quality");
    }

    [Fact]
    public void AmbiguousOrEmptyTables_AreRejected()
    {
        var best = Analyzer.BestSoFar<int>();

        Should.Throw<ArgumentException>(() => new ResultProjections(Problem, best.ToTable("same"), best.ToTable("same")))
            .Message.ShouldStartWith("Two results have the name 'same'.");
        Should.Throw<ArgumentException>(() => new ResultProjections(Problem, best.ToTable("empty", _ => [])))
            .Message.ShouldStartWith("The result 'empty' has no columns.");
        Should.Throw<ArgumentException>(() => new ResultProjections(Problem, best.ToTable("twice", columns =>
                [columns.Integer("x", point => point.Candidate), columns.Real("x", point => point.Candidate)])))
            .Message.ShouldStartWith("The result 'twice' has two columns with the name 'x'.");
    }

    [Fact]
    public async Task EachTrialOfAnExperiment_HasItsOwnTables()
    {
        var problem = MetaAlgorithmTestHelpers.CreateIntegerProblem();
        var best = Analyzer.BestSoFar<int>();
        var published = new ResultProjections(problem, best.ToTable("quality"));
        var run = new AdditiveStepAlgorithm(1).Repeat(3)
            .CreateRun(problem, RandomNumberGenerator.Create(1), [best], cancellationToken: TestContext.Current.CancellationToken);
        await run.CompleteAsync();

        run.Trials.Length.ShouldBe(3);
        foreach (var trial in run.Trials)
            Integers(published.Open(trial.Run).Read("quality"), 0).ShouldBe(trial.Run.Result(best).Select(point => point.Evaluations));
    }

    private sealed class FixedSource(RowSlice<int> slice) : IRowSource<int>
    {
        public RowSlice<int> Read(ResultCursor since) => slice;
    }

    private static IEnumerable<long> Integers(ResultPage page, int column) =>
        page.Columns[column].ShouldBeOfType<ResultColumnData.Integers>().Values;

    // Each cycle evaluates one more candidate, which is better than all before.
    private static AlgorithmRun<int, DummySearchSpace<int>, IProblem<int, DummySearchSpace<int>>, PopulationState<int>> CreateRun(
        IReadOnlyList<ISubstitution> analyzers, int steps = 4)
    {
        return CreateRun(CycleAlgorithm.Create(new AdditiveStepAlgorithm(-1)) with { MaximumCycles = steps }, analyzers);
    }

    private static AlgorithmRun<int, DummySearchSpace<int>, IProblem<int, DummySearchSpace<int>>, PopulationState<int>> CreateRun(
        IAlgorithm<int, PopulationState<int>> algorithm, IReadOnlyList<ISubstitution> analyzers)
    {
        return algorithm.CreateRun(Problem, RandomNumberGenerator.Create(1), analyzers,
            cancellationToken: TestContext.Current.CancellationToken);
    }
}
