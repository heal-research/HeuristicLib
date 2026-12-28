using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Analysis;

// A result that is read from a cursor sends only what changed and can be read while the run records.
public sealed class ReadableResultTests
{
    private static readonly IProblem<int, DummySearchSpace<int>> Problem = MetaAlgorithmTestHelpers.CreateIntegerProblem();

    private static readonly ProblemEvaluator<int> Evaluator = new();

    [Fact]
    public void ATrace_SendsOnlyNewEntries()
    {
        var (trace, record) = Trace(TraceRetention.EveryObservation());
        var reader = new RowReader<TraceEntry<int>>(trace);

        reader.Read().ShouldBe(0);
        record(1);
        record(2);
        reader.Read().ShouldBe(2);
        reader.Read().ShouldBe(0);
        record(3);
        reader.Read().ShouldBe(1);

        reader.Rows.Select(entry => entry.Value).ShouldBe([1, 2, 3]);
    }

    [Fact]
    public void ATraceOfTheLatestValue_ReplacesTheRowOfAReader()
    {
        var (trace, record) = Trace(TraceRetention.LatestOnly());
        var reader = new RowReader<TraceEntry<int>>(trace);

        foreach (var value in new[] { 5, 6, 6 })
        {
            record(value);
            reader.Read().ShouldBe(1);
            reader.Rows.Select(entry => entry.Value).ShouldBe([value]);
        }
        reader.Read().ShouldBe(0);
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void ATrace_BringsEveryReaderToThePresentEntries(int seed)
    {
        var (trace, record) = Trace(new MixedRetention());

        RowSourceChecks.CheckRandomHistories(trace, random => record(random.Next(100)), () => trace, seed);
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void ABestSoFarCurve_BringsEveryReaderToThePresentPoints(int seed)
    {
        var (curve, record) = Curve(new MixedRetention());

        RowSourceChecks.CheckRandomHistories(curve, random => record(random.Next(100)), () => curve, seed);
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void TheLatestPoint_IsNeverOutdated(int seed)
    {
        var (curve, record) = Curve(new MixedRetention());
        var latest = new BestSoFarAnalyzer<int>.LatestRow<BestSoFarPoint<int>>(curve.ReadLatest, point => point);

        RowSourceChecks.CheckRandomHistories(latest, random => record(random.Next(100)), () => curve.TakeLast(1), seed);
    }

    // An update can add rows, remove them or change nothing.
    [Theory]
    [MemberData(nameof(Seeds))]
    public void AState_BringsEveryReaderToThePresentRows(int seed)
    {
        var totals = Evaluator.Invocations.Aggregate(() => new List<int>(), (state, observation) =>
        {
            var candidate = observation.Candidates[0];
            if (candidate < 60)
                state.Add(candidate);
            else if (candidate < 80)
                state.RemoveRange(0, state.Count / 2);
        });
        var results = ResolutionScope.Create(TestContext.Current.CancellationToken).Results;
        var record = totals.CreateRecorder(results);
        var aggregate = results.Result(totals);
        var rows = new AggregateAnalyzer<EvaluationObservation<int>, List<int>>.StateRows<int>(aggregate, state => state);

        RowSourceChecks.CheckRandomHistories(rows, random => record(Observation(random.Next(100))), () => aggregate.Value, seed);
    }

    // The slow reader receives a point and stops. Meanwhile another reader finds the next point and computes its row.
    [Fact]
    public async Task TheRowOfALatestPoint_IsNotReplacedByAnOlderOne()
    {
        var token = TestContext.Current.CancellationToken;
        var (curve, record) = Curve(TraceRetention.OnChange());
        using var slowHasPoint = new ManualResetEventSlim();
        using var slowMayContinue = new ManualResetEventSlim();
        var stops = true;
        var computed = new List<int>();
        var table = new BestSoFarAnalyzer<int>.LatestRow<int>(since =>
        {
            var latest = curve.ReadLatest(since);
            if (stops)
            {
                stops = false;
                slowHasPoint.Set();
                slowMayContinue.Wait(token);
            }
            return latest;
        }, point =>
        {
            computed.Add(point.Candidate);
            return point.Candidate;
        });

        record(5);
        var slow = Task.Run(() => table.Read(default), token);
        slowHasPoint.Wait(token);
        record(3);
        table.Read(default).Rows.ShouldBe([3]);
        slowMayContinue.Set();
        var late = await slow;
        table.Read(default).Rows.ShouldBe([3]);

        computed.ShouldBe([3]);
        (late.Keep, late.Rows).ShouldBe((0, [3]));
        table.Read(new ResultCursor(1, late.Version)).Rows.ShouldBeEmpty();
    }

    [Fact]
    public async Task ATrace_CanBeReadWhileTheRunRecords()
    {
        var (trace, record) = Trace(TraceRetention.EveryObservation());

        await RowSourceChecks.CheckConcurrentReads(trace, record,
            rows => rows.Select(entry => entry.Value).ShouldBe(Enumerable.Range(0, rows.Count)));
    }

    [Fact]
    public async Task ABestSoFarCurve_CanBeReadWhileTheRunRecords()
    {
        var (curve, record) = Curve(TraceRetention.OnChange());

        // Each step improves, so the curve has one point for each.
        await RowSourceChecks.CheckConcurrentReads(curve, step => record(-step),
            rows => rows.Select(point => point.Candidate).ShouldBe(Enumerable.Range(0, rows.Count).Select(step => -step)));
    }

    [Fact]
    public async Task AnAggregate_IsReadBetweenTwoUpdates()
    {
        var totals = Evaluator.Invocations.Aggregate(() => new int[2], (state, observation) =>
        {
            state[0] = observation.Candidates[0];
            state[1] = observation.Candidates[0];
        });
        var results = ResolutionScope.Create(TestContext.Current.CancellationToken).Results;
        var record = totals.CreateRecorder(results);
        var aggregate = results.Result(totals);

        var writer = Task.Run(() =>
        {
            for (var step = 1; step <= 200_000; step++)
                record(Observation(step));
        }, TestContext.Current.CancellationToken);
        do
            aggregate.Read(state => state[0] - state[1]).ShouldBe(0);
        while (!writer.IsCompleted);
        await writer;

        aggregate.Read(state => state[0]).ShouldBe(200_000);
    }

    [Fact]
    public void AnUpdateThatThrows_StillSendsWhatItChanged()
    {
        var algorithm = new AdditiveStepAlgorithm(1);
        var totals = algorithm.Evaluator.Invocations.Aggregate(() => new List<int>(), (state, observation) =>
        {
            state.AddRange(observation.Candidates);
            throw new FormatException("late");
        });
        var run = algorithm.CreateRun(Problem, RandomNumberGenerator.Create(1), [totals],
            cancellationToken: TestContext.Current.CancellationToken);
        var results = new ResultProjections(Problem, Table(totals, state => state)).Open(run);
        var before = results.Read("totals");

        Should.Throw<FormatException>(() => run.Complete());

        results.Read("totals", before.Next).Columns.ShouldBe([new ResultColumnData.Integers([1])]);
    }

    // The update reads its own table between its two changes. The reader must not keep that half of the update.
    [Fact]
    public void AStateThatIsReadByItsOwnUpdate_IsSentAgain()
    {
        var algorithm = new AdditiveStepAlgorithm(1);
        PublishedResults? results = null;
        ResultPage? half = null;
        var totals = algorithm.Evaluator.Invocations.Aggregate(() => new List<int>(), (state, _) =>
        {
            state.Add(1);
            half = results!.Read("totals");
            state[0] = 2;
        });
        var run = algorithm.CreateRun(Problem, RandomNumberGenerator.Create(1), [totals],
            cancellationToken: TestContext.Current.CancellationToken);
        results = new ResultProjections(Problem, Table(totals, state => state)).Open(run);

        run.Complete();

        var page = results.Read("totals", half!.Next);
        (page.Keep, page.Columns[0]).ShouldBe((0, new ResultColumnData.Integers([2])));
    }

    [Fact]
    public void AnUnchangedState_IsReadOnce()
    {
        var algorithm = new AdditiveStepAlgorithm(1);
        var totals = algorithm.Evaluator.Invocations.Aggregate(() => new List<int>(),
            (state, observation) => state.AddRange(observation.Candidates));
        var reads = 0;
        var run = algorithm.CreateRun(Problem, RandomNumberGenerator.Create(1), [totals],
            cancellationToken: TestContext.Current.CancellationToken);
        var results = new ResultProjections(Problem, Table(totals, state =>
        {
            reads++;
            return state;
        })).Open(run);
        run.Complete();

        var first = results.Read("totals");
        results.Read("totals").Columns.ShouldBe(first.Columns);
        results.Read("totals", first.Next).Count.ShouldBe(0);

        reads.ShouldBe(1);
    }

    [Fact]
    public async Task ATableOfAState_IsReadBetweenTwoUpdates()
    {
        var algorithm = CycleAlgorithm.Create(new AdditiveStepAlgorithm(1)) with { MaximumCycles = 5_000 };
        var totals = algorithm.Iterations.Aggregate(() => new int[2], (state, _) =>
        {
            state[0]++;
            Thread.SpinWait(50);
            state[1]++;
        });
        var run = algorithm.CreateRun(Problem, RandomNumberGenerator.Create(1), [totals],
            cancellationToken: TestContext.Current.CancellationToken);
        var results = new ResultProjections(Problem, Table(totals, state => state)).Open(run);

        var completion = Task.Run(() => run.CompleteAsync(), TestContext.Current.CancellationToken);
        do
        {
            var counts = results.Read("totals").Columns[0].ShouldBeOfType<ResultColumnData.Integers>().Values;
            counts[0].ShouldBe(counts[1]);
        } while (!completion.IsCompleted);
        await completion;

        results.Read("totals").Columns.ShouldBe([new ResultColumnData.Integers([5_000, 5_000])]);
    }

    public static TheoryData<int> Seeds => [.. Enumerable.Range(1, 20)];

    private static (Trace<int> Trace, Action<int> Record) Trace(TraceRetention retention)
    {
        var analyzer = Evaluator.Invocations.Trace(observation => observation.Candidates[0], retention: retention);
        var results = ResolutionScope.Create(TestContext.Current.CancellationToken).Results;
        var record = analyzer.CreateRecorder(results);
        return (results.Result(analyzer), value => record(Observation(value)));
    }

    private static (BestSoFarCurve<int> Curve, Action<int> Record) Curve(TraceRetention retention)
    {
        var analyzer = Analyzer.BestSoFar(Evaluator, retention: retention);
        var results = ResolutionScope.Create(TestContext.Current.CancellationToken).Results;
        var record = analyzer.CreateRecorder(results);
        return (results.Result(analyzer), value => record(Observation(value)));
    }

    private static ResultProjection Table<TObservation, TState>(AggregateAnalyzer<TObservation, TState> totals,
        Func<TState, IEnumerable<int>> rows)
        where TState : class
    {
        return totals.ToTable("totals", rows, columns => [columns.Integer("value", row => row)]);
    }

    private static EvaluationObservation<int> Observation(int candidate) =>
        new(Evaluator, [candidate], [new ObjectiveVector(candidate)], Problem.SearchSpace, Problem);

    // Appends, replaces and skips in an irregular order, starting with a replacement of nothing.
    private sealed record MixedRetention : TraceRetention
    {
        public override IReadOnlyList<IParameter> GetParameters() => [];

        public override RetentionDecider<TValue> CreateDecider<TValue>() => new Decider<TValue>();

        private sealed class Decider<TValue> : RetentionDecider<TValue>
        {
            private static readonly RetentionDecision[] Order =
            [
                RetentionDecision.ReplaceLatest, RetentionDecision.Append, RetentionDecision.Append, RetentionDecision.Skip,
                RetentionDecision.ReplaceLatest, RetentionDecision.Append, RetentionDecision.ReplaceLatest
            ];

            private int step;

            public override RetentionDecision Decide(TValue value) => Order[step++ % Order.Length];
        }
    }
}
