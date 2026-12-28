using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;
using HEAL.HeuristicLib.Tests.ExecutionInfrastructure.OperatorFoundation;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Analysis;

public class AnalysisUsabilityTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EachTraceCountsRetentionIndependently(bool sharePolicy)
    {
        IOperator<Evaluation, int> evaluator = new ManualEvaluator();
        var firstPolicy = TraceRetention.EveryNth(2);
        var secondPolicy = sharePolicy ? firstPolicy : TraceRetention.EveryNth(2);
        var first = evaluator.Invocations.Trace(observation => observation.ObjectiveVectors[0][0], retention: firstPolicy);
        var second = evaluator.Invocations.Trace(observation => observation.ObjectiveVectors[0][0], retention: secondPolicy);
        var placed = evaluator.Substitute(first, second);
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken);

        foreach (var candidate in Enumerable.Range(1, 5))
            Evaluate(scope, placed, candidate);

        scope.Results.Result(first).Snapshot().Select(entry => entry.Value).ShouldBe([2, 4]);
        scope.Results.Result(second).Snapshot().Select(entry => entry.Value).ShouldBe([2, 4]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void AnIntervalThatIsNotPositiveIsRejectedAtOnce(int interval)
    {
        var error = Should.Throw<ArgumentOutOfRangeException>(() => TraceRetention.EveryNth(interval));
        error.ActualValue.ShouldBe(interval);
        error.ParamName.ShouldBe("Interval");
        Should.Throw<ArgumentOutOfRangeException>(() => new EveryNthRetention(2) with { Interval = interval });
    }

    [Fact]
    public void OneTrace_CanObserveSeveralEvaluators()
    {
        var firstEvaluator = new ManualEvaluator();
        var secondEvaluator = new ManualEvaluator();
        var count = 0;
        var trace = Analyzer.Trace([firstEvaluator.Invocations, secondEvaluator.Invocations], observation => count += observation.ObjectiveVectors.Count);
        var placed = new TwoEvaluators(firstEvaluator, secondEvaluator).Substitute(trace.Expand());
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken);

        Evaluate(scope, placed.First, 1, 2);
        Evaluate(scope, placed.Second, 3, 4);

        scope.Results.Result(trace).Snapshot().Select(entry => entry.Value).ShouldBe([2, 4]);
    }

    [Fact]
    public void OneTrace_ObservesASourceOnceWhenGivenItTwice()
    {
        IOperator<Evaluation, int> evaluator = new ManualEvaluator();
        var count = 0;
        var trace = Analyzer.Trace([evaluator.Invocations, evaluator.Invocations], observation => count += observation.ObjectiveVectors.Count);
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken);

        Evaluate(scope, evaluator.Substitute(trace), 1, 2);

        scope.Results.Result(trace).Snapshot().Select(entry => entry.Value).ShouldBe([2]);
    }

    [Fact]
    public void TracesOfEachOperationOfOneConfiguration_ObserveTheirOwnCalls()
    {
        var source = new SharedOperations(new ProbeLog());
        IOperator<Mutation, RealVector> mutator = source;
        IOperator<Evaluation, RealVector> evaluator = source;
        var problem = new TestFunctionProblem(new SphereFunction(1));
        var mutations = mutator.Invocations.Trace(observation => observation.Offspring.Count);
        var evaluations = evaluator.Invocations.Trace(observation => observation.Candidates.Count);
        var root = ResolutionScope.Create(TestContext.Current.CancellationToken);
        var scope = root.For<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem>(problem);

        scope.Resolve(mutator.Substitute(mutations)).Mutate([new RealVector(2.0)], RandomNumberGenerator.Create(1));
        scope.Resolve(evaluator.Substitute(evaluations)).Evaluate([new RealVector(2.0), new RealVector(3.0)], RandomNumberGenerator.Create(1));

        root.Results.Result(mutations).Snapshot().Select(entry => entry.Value).ShouldBe([1]);
        root.Results.Result(evaluations).Snapshot().Select(entry => entry.Value).ShouldBe([2]);
    }

    // The scopes of one run share its trace, so calls from concurrent child scopes, such as parallel contenders, record
    // into one trace whose function sees one observation at a time.
    [Fact]
    public async Task OneRunsTrace_SerializesItsFunctionAcrossConcurrentScopes()
    {
        IOperator<Evaluation, int> evaluator = new ManualEvaluator();
        var activeCalls = 0;
        var overlappingCalls = 0;
        var count = 0;
        var trace = evaluator.Invocations.Trace(observation =>
        {
            if (Interlocked.Increment(ref activeCalls) > 1)
                Interlocked.Increment(ref overlappingCalls);
            try
            {
                // Keep the function active long enough for another worker to reach the same trace.
#pragma warning disable S2925 // the sleep widens the overlap and nothing waits for it
                Thread.Sleep(1);
#pragma warning restore S2925
                return count += observation.ObjectiveVectors.Count;
            }
            finally
            {
                Interlocked.Decrement(ref activeCalls);
            }
        });
        var placed = evaluator.Substitute(trace);
        var root = ResolutionScope.Create(TestContext.Current.CancellationToken);
        using var start = new Barrier(4);
        var workers = Enumerable.Range(0, 4).Select(_ => Task.Run(() =>
        {
            var scope = root.CreateChildScope();
            start.SignalAndWait(TestContext.Current.CancellationToken);
            for (var i = 0; i < 8; i++)
                Evaluate(scope, placed, i);
        }, TestContext.Current.CancellationToken)).ToArray();

        await Task.WhenAll(workers);

        overlappingCalls.ShouldBe(0);
        root.Results.Result(trace).Snapshot().Select(entry => entry.Value).ShouldBe(Enumerable.Range(1, 32));
    }

    [Fact]
    public void Analyzer_CanUseDifferentCallbacksForTheSameOperatorRole()
    {
        var firstEvaluator = new ManualEvaluator();
        var secondEvaluator = new ManualEvaluator();
        var analyzer = new SeparateEvaluatorAnalyzer(firstEvaluator, secondEvaluator);
        var placed = new TwoEvaluators(firstEvaluator, secondEvaluator).Substitute(analyzer);
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken);

        Evaluate(scope, placed.First, 1, 2);
        Evaluate(scope, placed.Second, 3, 4, 5);

        analyzer.FirstCandidates.ShouldBe(2);
        analyzer.SecondCandidates.ShouldBe(3);
    }

    [Fact]
    public void SharedClock_IsInstalledOnce()
    {
        IOperator<Evaluation, int> evaluator = new ManualEvaluator();
        var clock = new Counter();
        var first = evaluator.Invocations.Trace(observation => observation.ObjectiveVectors.Count, clocks: [clock.Clock, clock.Clock]);
        var second = evaluator.Invocations.Trace(observation => observation.ObjectiveVectors.Count, clocks: [clock.Clock]);
        var placed = evaluator.Substitute(first, second, evaluator.Invocations.CountingCandidates(clock));
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken);

        Evaluate(scope, placed, 1, 2);
        Evaluate(scope, placed, 3, 4, 5);

        scope.Results.Result(first).By(clock.Clock).Select(point => point.Time).ShouldBe([2L, 5L]);
        scope.Results.Result(second).By(clock.Clock).Select(point => point.Time).ShouldBe([2L, 5L]);
        scope.Results.Result(clock).CurrentCount.ShouldBe(5);
    }

    [Fact]
    public void BestSoFar_ReadsAClockThatIsListedTwiceOnce()
    {
        var clock = new ReadCountingClock();
        var best = new BestSoFarAnalyzer<int>(new Counter()) { Clocks = [clock, clock], Retention = TraceRetention.EveryObservation() };
        IOperator<Evaluation, int> evaluator = new ManualEvaluator();
        var placed = evaluator.Substitute(best);
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken);

        Evaluate(scope, placed, 5);
        Evaluate(scope, placed, 4);

        scope.Results.Result(best).Select(point => point.At(clock)).ShouldBe([1L, 2L]);
    }

    [Fact]
    public void RetentionOnChange_HandlesNullAndUsesTypedEquality()
    {
        var retention = TraceRetention.OnChange();
        var strings = retention.CreateDecider<string?>();
        strings.Decide(null).ShouldBe(RetentionDecision.Append);
        strings.Decide(null).ShouldBe(RetentionDecision.Skip);
        strings.Decide("value").ShouldBe(RetentionDecision.Append);
        strings.Decide("value").ShouldBe(RetentionDecision.Skip);
        strings.Decide(null).ShouldBe(RetentionDecision.Append);
        var numbers = retention.CreateDecider<int>();
        numbers.Decide(0).ShouldBe(RetentionDecision.Append);
        numbers.Decide(0).ShouldBe(RetentionDecision.Skip);
    }

    [Fact]
    public void RetentionOnChange_CanBeGivenAComparer()
    {
        var retention = TraceRetention.OnChange(StringComparer.OrdinalIgnoreCase).CreateDecider<string>();
        retention.Decide("value").ShouldBe(RetentionDecision.Append);
        retention.Decide("VALUE").ShouldBe(RetentionDecision.Skip);
        retention.Decide("other").ShouldBe(RetentionDecision.Append);
    }

    [Fact]
    public void ARetentionReturningAnUnknownDecision_FailsWhereItIsUsed()
    {
        IOperator<Evaluation, int> evaluator = new ManualEvaluator();
        var trace = evaluator.Invocations.Trace(observation => observation.ObjectiveVectors[0][0],
            retention: new UnknownDecisionRetention());
        var placed = evaluator.Substitute(trace);
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken);

        var exception = Should.Throw<InvalidOperationException>(() => Evaluate(scope, placed, 1));
        exception.Message.ShouldContain("unknown decision");
    }

    private sealed record TwoEvaluators(IOperator<Evaluation, int> First, IOperator<Evaluation, int> Second) : IConfigurationNode
    {
        public static Parameter<TwoEvaluators, IOperator<Evaluation, int>> FirstParameter { get; } =
            new(nameof(First), static node => node.First, static (node, value) => node with { First = value });

        public static Parameter<TwoEvaluators, IOperator<Evaluation, int>> SecondParameter { get; } =
            new(nameof(Second), static node => node.Second, static (node, value) => node with { Second = value });

        public IReadOnlyList<IParameter> GetParameters() => [FirstParameter, SecondParameter];
    }

    private static void Evaluate(ResolutionScope scope, IOperator<Evaluation, int> evaluator, params int[] candidates) =>
        scope.Resolve<int, DummySearchSpace<int>, TestProblem>(evaluator, TestProblem.Instance).Evaluate(candidates, RandomNumberGenerator.Create(1));

    // Each reading returns how often the clock was read so far.
    private sealed record ReadCountingClock : IClock<long>
    {
        public IReadOnlyList<IParameter> GetParameters() => [];

        public IClockReading<long> CreateExecutionNode(ResolutionScope scope) => new Reading();

        private sealed class Reading : IClockReading<long>
        {
            private long reads;

            public long Read() => ++reads;
        }
    }

    private sealed class SeparateEvaluatorAnalyzer : SubstitutionGroup
    {
        public int FirstCandidates { get; private set; }
        public int SecondCandidates { get; private set; }

        private readonly IReadOnlyList<ISubstitution> parts;

        protected override IReadOnlyList<ISubstitution> CreateSubstitutions() => parts;

        public SeparateEvaluatorAnalyzer(ManualEvaluator first, ManualEvaluator second)
        {
            parts =
            [
                first.Invocations.Observing(observation => FirstCandidates += observation.Candidates.Count),
                second.Invocations.Observing(observation => SecondCandidates += observation.Candidates.Count)
            ];
        }
    }

    private sealed record ManualEvaluator : Evaluator<int, DummySearchSpace<int>, TestProblem>
    {
        protected override IEvaluationExecutor<int> CreateExecutor<TRunSearchState>(ResolutionScope<int, DummySearchSpace<int>, TestProblem, TRunSearchState> scope) => new Executor();

        private sealed class Executor : EvaluationExecutor<int>
        {
            public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<int> candidates, IRandomNumberGenerator random) =>
                [.. candidates.Select(candidate => new ObjectiveVector(candidate))];

            public override IReadOnlyList<ObjectiveVector>? TryScore(
                Neighbors<int> neighbors, ObjectiveVector quality, IRandomNumberGenerator random)
            {
                return null;
            }

            public override IReadOnlyList<ObjectiveVector> EvaluateWithinLimit(IReadOnlyList<int> candidates, IRandomNumberGenerator random)
            {
                return Evaluate(candidates, random);
            }
        }
    }

    private sealed class TestProblem : IProblem<int, DummySearchSpace<int>>
    {
        public static TestProblem Instance { get; } = new();
        public ObjectiveDirections Objective => SingleObjective.Minimize;
        public DummySearchSpace<int> SearchSpace => DummySearchSpace<int>.Instance;
        public IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<int> candidates, IRandomNumberGenerator random, CancellationToken cancellationToken = default) =>
            [.. candidates.Select(candidate => new ObjectiveVector(candidate))];
    }

    private sealed record UnknownDecisionRetention : TraceRetention
    {
        public override RetentionDecider<TValue> CreateDecider<TValue>() => new Decider<TValue>();

        private sealed class Decider<TValue> : RetentionDecider<TValue>
        {
            public override RetentionDecision Decide(TValue value) => (RetentionDecision)99;
        }
    }
}
