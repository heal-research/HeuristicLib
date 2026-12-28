using System.Runtime.CompilerServices;
using HEAL.HeuristicLib.Tests.Analysis;

namespace HEAL.HeuristicLib.Tests.DynamicProblems.Analysis;

public class DynamicAnalysisTests
{
    [Fact]
    public void RelativeQuality_RefreshesAfterDeferredBatchUpdatesWithoutSubscriptions()
    {
        var problem = new IntegerDynamicProblem(epochLength: 2);
        var provider = new EpochBestKnown();
        var evaluator = new ProblemEvaluator().ScaledToDynamicBestKnown(provider);
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<int, IntegerSearchSpace, IntegerDynamicProblem>(evaluator, problem);

        executor.ShouldNotBeAssignableTo<IDisposable>();
        executor.Evaluate([2, 2], RandomNumberGenerator.Create(0))
            .Select(value => value[0]).ShouldBe([1d, 1d]);
        executor.Evaluate([2], RandomNumberGenerator.Create(0))
            .Single()[0].ShouldBe(0);
        executor.Evaluate([2], RandomNumberGenerator.Create(0))
            .Single()[0].ShouldBe(0);
        provider.Epochs.ShouldBe([0, 1]);
    }

    [Fact]
    public void RelativeQuality_DoesNotKeepTheReferenceOfAnEpochThatEndsWhileItIsComputed()
    {
        var problem = new IntegerDynamicProblem(epochLength: 100);
        var requestedEpochs = new List<int>();
        var evaluator = new ProblemEvaluator().ScaledToDynamicBestKnown<int, IntegerSearchSpace, IntegerDynamicProblem>(current =>
        {
            var epoch = current.CurrentEpoch;
            requestedEpochs.Add(epoch);
            // A concurrent evaluation can end the epoch at this point.
            if (epoch == 0)
                current.UpdateOnce();
            return new ObjectiveVector(epoch + 1);
        });
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<int, IntegerSearchSpace, IntegerDynamicProblem>(evaluator, problem);

        executor.Evaluate([2], RandomNumberGenerator.Create(0));

        executor.Evaluate([2], RandomNumberGenerator.Create(0)).Single()[0].ShouldBe(0);
        requestedEpochs.ShouldBe([0, 1]);
    }

    private sealed class EpochBestKnown : IBestKnownObjectiveProvider<int, IntegerSearchSpace, IntegerDynamicProblem>
    {
        public List<int> Epochs { get; } = [];
        public ObjectiveVector GetBestKnown(IntegerDynamicProblem problem)
        {
            Epochs.Add(problem.CurrentEpoch);
            return new ObjectiveVector(problem.CurrentEpoch + 1);
        }
    }

    [Fact]
    public void BestPerEpoch_IsAnOrdinaryTraceReadAgainstTheEpochSchedule()
    {
        var problem = new IntegerDynamicProblem(epochLength: 2);
        var algorithm = new BatchEvaluationAlgorithm([
            [5, 3],
            [10, 1],
            [4]
        ]);
        var epoch = Clock.FromEpoch(problem);
        var bestPerEpoch = algorithm.Evaluator.Invocations.Trace(o => o.Candidates.ToEvaluated(o.ObjectiveVectors).Best(o.Problem.Objective), [epoch]);

        var run = algorithm.CreateRun(problem, RandomNumberGenerator.Create(0), [bestPerEpoch], cancellationToken: TestContext.Current.CancellationToken);

        run.Complete();

        // One entry per firing, each tagged with the environment version its batch was evaluated against.
        run.Result(bestPerEpoch).By(epoch).Select(point => (point.Value.Candidate, point.Time))
                    .ShouldBe([(3, 0), (1, 1), (4, 2)]);
    }

    [Fact]
    public void EpochWork_ReportsTheEvaluationsEachEnvironmentGotAndHowManyRanLate()
    {
        var problem = new IntegerDynamicProblem(epochLength: 2);
        var algorithm = new BatchEvaluationAlgorithm([
            [5, 3, 7],
            [10, 1]
        ]);
        var evaluations = new Counter();
        var epoch = Clock.FromEpoch(problem);
        var work = Analyzer.TraceEpochWork(algorithm.Evaluator, evaluations.Clock, epoch);

        var run = algorithm.CreateRun(problem, RandomNumberGenerator.Create(0), [work, algorithm.Evaluator.Invocations.CountingCandidates(evaluations)], cancellationToken: TestContext.Current.CancellationToken);

        run.Complete();

        // Under a batch policy an epoch ending mid-batch leaves the rest of that batch scored by the old environment:
        // 7 runs after the boundary at 3, and 1 after the boundary at 10.
        EpochWorkTrace.PerEpoch(run.Result(work), evaluations.Clock, epoch, evaluationsPerEpoch: 2)
                      .ShouldBe([new EpochWork(0, 3, 1), new EpochWork(1, 2, 1)]);
    }

    [Fact]
    public void EnvironmentUpdates_NeedNothingInstalledAndNothingAnalyzing()
    {
        var problem = new IntegerDynamicProblem(epochLength: 2);
        var algorithm = new BatchEvaluationAlgorithm([
            [5, 3],
            [10, 1],
            [4]
        ]);

        var run = algorithm.CreateRun(problem, RandomNumberGenerator.Create(0), cancellationToken: TestContext.Current.CancellationToken);

        run.Complete();

        problem.Updates.ShouldBe(2);
        problem.CurrentEpoch.ShouldBe(2);
    }

    [Fact]
    public void AfterEachIterationPolicy_UpdatesAtTheIterationBoundaryOfTheWrappedAlgorithm()
    {
        var problem = new IntegerDynamicProblem(epochLength: 2, UpdatePolicy.AfterEachIteration);
        var algorithm = new BatchEvaluationAlgorithm([
            [5, 3],
            [10, 1],
            [4]
        ]);

        var run = algorithm.ApplyingIterationUpdates().CreateRun(problem, RandomNumberGenerator.Create(0), cancellationToken: TestContext.Current.CancellationToken);

        run.Complete();

        problem.Updates.ShouldBe(2);
        problem.CurrentEpoch.ShouldBe(2);
    }

    // A caller paused on a state has seen the updates of that state's iteration; one requested while it is paused waits
    // for the end of the next iteration, so the next batch is still scored against the old environment.
    [Fact]
    public void IterationUpdates_AreAppliedBeforeTheStateIsYielded()
    {
        var problem = new IntegerDynamicProblem(epochLength: 100, UpdatePolicy.AfterEachIteration);
        var algorithm = new BatchEvaluationAlgorithm([[1], [2]]).ApplyingIterationUpdates();
        using var states = algorithm.RunStreaming(problem, RandomNumberGenerator.Create(0), cancellationToken: TestContext.Current.CancellationToken).GetEnumerator();

        states.MoveNext().ShouldBeTrue();
        problem.RequestUpdate();
        problem.CurrentEpoch.ShouldBe(0);

        states.MoveNext().ShouldBeTrue();
        problem.CurrentEpoch.ShouldBe(1);
        problem.ScoredAgainst.ShouldBe([0, 0]);
    }

    [Fact]
    public void IterationUpdates_AreNotAppliedAfterTheStreamIsDisposed()
    {
        var problem = new IntegerDynamicProblem(epochLength: 100, UpdatePolicy.AfterEachIteration);
        var algorithm = new BatchEvaluationAlgorithm([[1], [2]]).ApplyingIterationUpdates();
        using (var states = algorithm.RunStreaming(problem, RandomNumberGenerator.Create(0), cancellationToken: TestContext.Current.CancellationToken).GetEnumerator())
        {
            states.MoveNext().ShouldBeTrue();
            problem.RequestUpdate();
        }

        problem.CurrentEpoch.ShouldBe(0);
        problem.Updates.ShouldBe(0);
    }

    [Fact]
    public void IterationUpdates_SupportOnlyDynamicProblems()
    {
        var algorithm = new AnyProblemAlgorithm();
        var dynamic = ExecutionSignature.For<IntegerSearchSpace, IntegerDynamicProblem, PopulationState<int>>();
        var general = ExecutionSignature.For<IntegerSearchSpace, IProblem<int, IntegerSearchSpace>, PopulationState<int>>();

        general.Supports(algorithm).ShouldBeTrue();
        dynamic.Supports(algorithm.ApplyingIterationUpdates()).ShouldBeTrue();
        general.Supports(algorithm.ApplyingIterationUpdates()).ShouldBeFalse();
    }

    [Fact]
    public void AfterEachIterationPolicy_DoesNotUpdateAtTheBatchBoundary()
    {
        var problem = new IntegerDynamicProblem(epochLength: 2, UpdatePolicy.AfterEachIteration);
        var algorithm = new BatchEvaluationAlgorithm([[5, 3], [10, 1]]);

        var run = algorithm.CreateRun(problem, RandomNumberGenerator.Create(0), cancellationToken: TestContext.Current.CancellationToken);

        run.Complete();

        problem.Updates.ShouldBe(0);
    }

    [Fact]
    public void AfterEachEvaluationPolicy_LetsOnePopulationSpanEpochs()
    {
        var problem = new IntegerDynamicProblem(epochLength: 2, UpdatePolicy.AfterEachEvaluation);
        var algorithm = new BatchEvaluationAlgorithm([[5, 3, 7]]);

        var run = algorithm.CreateRun(problem, RandomNumberGenerator.Create(0), cancellationToken: TestContext.Current.CancellationToken);

        run.Complete();

        // The update falls due mid-batch and is applied before the candidate that follows it, so the batch is scored
        // by two environments. This is the default policy.
        problem.ScoredAgainst.ShouldBe([0, 0, 1]);
    }

    [Fact]
    public void ScheduleOwingSeveralEpochs_AppliesThemAllBeforeTheNextEvaluation()
    {
        // A schedule that ends an epoch on something other than the work itself, such as elapsed time, has nothing to
        // report progress against, and may owe several at once. The problem asks at the boundary anyway, so both
        // updates land before the batch.
        var problem = new IntegerDynamicProblem(new OwedEpochsSchedule(owed: 2));
        var algorithm = new BatchEvaluationAlgorithm([[5, 3]]);
        var run = algorithm.CreateRun(problem, RandomNumberGenerator.Create(0), cancellationToken: TestContext.Current.CancellationToken);

        run.Complete();

        problem.Updates.ShouldBe(2);
        problem.ScoredAgainst.ShouldBe([2, 2]);
        // Epochs count applied updates, including environments against which nothing was evaluated.
        problem.CurrentEpoch.ShouldBe(2);
    }

    [Fact]
    public void BestBeforeChangeAnalyzer_KeepsEvaluatorReferencesOnce()
    {
        IOperator<Evaluation, int> evaluator = new ProblemEvaluator();
        IOperator<Evaluation, int> equalButDistinct = new ProblemEvaluator();
        equalButDistinct.ShouldBe(evaluator);
        equalButDistinct.ShouldNotBeSameAs(evaluator);
        var recorded = new List<double>();
        var analysis = new BestBeforeChangePerformanceAnalyzer<int, IntegerSearchSpace, IntegerDynamicProblem>(
            [evaluator, evaluator, equalButDistinct], objectiveValueSelector: vector =>
            {
                recorded.Add(vector[0]);
                return vector[0];
            });
        analysis.Expand().Count.ShouldBe(2);
        var problem = new IntegerDynamicProblem(epochLength: 1);
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken);
        var typed = scope.For<int, IntegerSearchSpace, IntegerDynamicProblem>(problem);
        var first = typed.Resolve(evaluator.Substitute(analysis.Expand()[0]));
        var second = typed.Resolve(equalButDistinct.Substitute(analysis.Expand()[1]));

        first.Evaluate([5], RandomNumberGenerator.Create(1));
        second.Evaluate([3], RandomNumberGenerator.Create(1));
        first.Evaluate([1], RandomNumberGenerator.Create(1));

        recorded.ShouldBe([5d, 3d]);
        scope.Results.Result(analysis).BestBeforeChange.Select(entry => (entry.Candidate, entry.Epoch)).ShouldBe([(5, 0), (3, 1)]);
    }

    [Fact]
    public void BestBeforeChangeAnalyzer_RejectsEmptyEvaluators()
    {
        Should.Throw<InvalidOperationException>(() =>
            new BestBeforeChangePerformanceAnalyzer<int, IntegerSearchSpace, IntegerDynamicProblem>([]))
            .Message.ShouldBe("An analyzer needs at least one observation source.");
    }

    [Fact]
    public void BestBeforeChangePerformanceAnalyzer_RecordsTheBestOfEveryCompletedEpoch()
    {
        var problem = new IntegerDynamicProblem(epochLength: 2);
        var algorithm = new BatchEvaluationAlgorithm([
            [5, 3],
            [10, 1],
            [4]
        ]);
        var analysis =
            new BestBeforeChangePerformanceAnalyzer<int, IntegerSearchSpace, IntegerDynamicProblem>(
                [algorithm.Evaluator],
                predictionEpochMultiplier: 2);

        var run = algorithm.CreateRun(problem, RandomNumberGenerator.Create(0), [analysis], cancellationToken: TestContext.Current.CancellationToken);

        run.Complete();

        // The epoch in progress when the run ends never changed, so its best is not a best before a change.
        run.Result(analysis).BestBeforeChange.Select(entry => (entry.Candidate, entry.ObjectiveValue, entry.Epoch))
                .ShouldBe([(3, 3.0, 0), (1, 1.0, 1)]);
        run.Result(analysis).Performance.ShouldBe(2.0);
    }

    [Fact]
    public async Task BestBeforeChangePerformance_CanBeReadWhileTheRunRecords()
    {
        var evaluator = new ProblemEvaluator<int>();
        var problem = new IntegerDynamicProblem(epochLength: 1);
        var comparer = problem.Objective.GetRequiredTotalOrder();
        var performance = new BestBeforeChangePerformance<int>(vector => vector[0], predictionEpochMultiplier: 1);

        await RowSourceChecks.CheckConcurrentReads(performance,
            step => performance.ReadBatch(
                new(evaluator, [step], [new ObjectiveVector(step)], problem.SearchSpace, problem), epoch: step, comparer),
            rows => rows.Select(row => (row.Candidate, row.Epoch))
                .ShouldBe(Enumerable.Range(0, rows.Count).Select(epoch => (epoch, epoch))));

        performance.BestBeforeChange.Count.ShouldBe(19_999);
    }

    [Fact]
    public void BestBeforeChangePerformanceAnalyzer_RecordsTheSameThroughItsSubstitutions()
    {
        var algorithm = new BatchEvaluationAlgorithm([[5, 3], [10, 1], [4]]);
        var analysis = new BestBeforeChangePerformanceAnalyzer<int, IntegerSearchSpace, IntegerDynamicProblem>([algorithm.Evaluator], predictionEpochMultiplier: 2);

        var run = algorithm.Substitute(analysis.Expand()).CreateRun(new IntegerDynamicProblem(epochLength: 2), RandomNumberGenerator.Create(0), cancellationToken: TestContext.Current.CancellationToken);
        run.Complete();

        run.Result(analysis).BestBeforeChange.Select(entry => (entry.Candidate, entry.ObjectiveValue, entry.Epoch)).ShouldBe([(3, 3.0, 0), (1, 1.0, 1)]);
        run.Result(analysis).Performance.ShouldBe(2.0);
    }

    [Fact]
    public async Task ReusingPerformanceDefinitionReadsEachRunsProblemAndCreatesFreshPredictionState()
    {
        var algorithm = new BatchEvaluationAlgorithm([[5, 3], [10, 1], [4]]);
        var analysis = new BestBeforeChangePerformanceAnalyzer<int, IntegerSearchSpace, IntegerDynamicProblem>([algorithm.Evaluator]);
        // Each evaluation waits for the one of the other run, so the runs overlap for certain.
        using var bothEvaluating = new Barrier(2);
        var configured = algorithm.Substitute(analysis, algorithm.Evaluator.Invocations.Observing(_ =>
            bothEvaluating.SignalAndWait(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken).ShouldBeTrue("The runs did not overlap.")));
        var first = configured.CreateRun(new IntegerDynamicProblem(epochLength: 2), RandomNumberGenerator.Create(1), cancellationToken: TestContext.Current.CancellationToken);
        var second = configured.CreateRun(new IntegerDynamicProblem(epochLength: 100), RandomNumberGenerator.Create(2), cancellationToken: TestContext.Current.CancellationToken);

        await Task.WhenAll(
            Task.Run(() => first.CompleteAsync(), TestContext.Current.CancellationToken),
            Task.Run(() => second.CompleteAsync(), TestContext.Current.CancellationToken));

        first.Result(analysis).BestBeforeChange.Select(entry => entry.Epoch).ShouldBe([0, 1]);
        second.Result(analysis).BestBeforeChange.ShouldBeEmpty();
        second.Result(analysis).Performance.ShouldBe(double.NaN);
        second.Result(analysis).Prediction.ShouldBe(double.NaN);
        first.Result(analysis).ShouldNotBeSameAs(second.Result(analysis));
    }

    [Fact]
    public void PerformanceAnalysisRejectsAnObservationFromAnUnsupportedProblemBeforeUpdatingItsResult()
    {
        IOperator<Evaluation, int> evaluator = new ProblemEvaluator<int>();
        var analysis = new BestBeforeChangePerformanceAnalyzer<int, IntegerSearchSpace, IntegerDynamicProblem>([evaluator]);
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken);
        var space = new IntegerSearchSpace();
        var problem = FuncProblem.Create((int candidate) => candidate, space, SingleObjective.Minimize);
        var executor = scope.Resolve<int, IntegerSearchSpace, IProblem<int, IntegerSearchSpace>>(evaluator.Substitute(analysis), problem);

        var error = Should.Throw<InvalidOperationException>(() => executor.Evaluate([1], RandomNumberGenerator.Create(1)));

        error.Message.ShouldContain(nameof(IntegerDynamicProblem));
        scope.Results.Result(analysis).BestBeforeChange.ShouldBeEmpty();
        scope.Results.Result(analysis).Performance.ShouldBe(double.NaN);
    }

    /// <summary>
    /// Owes a fixed number of epochs on the first ask and nothing afterwards, the way a schedule watching something
    /// outside the run behaves when several of its epochs elapsed before anything was evaluated.
    /// </summary>
    private sealed class OwedEpochsSchedule(int owed) : IEpochSchedule
    {
        private int remaining = owed;

        public void RecordProgress()
        {
        }

        public int TakeDueEpochs()
        {
            var due = remaining;
            remaining = 0;
            return due;
        }

        public void Restart() => remaining = 0;
    }

    private sealed class IntegerSearchSpace : ISearchSpace<int>
    {
        public bool Contains(int candidate) => true;
    }

    private sealed class IntegerDynamicProblem : DynamicProblem<IntegerDynamicProblem, int, IntegerSearchSpace>
    {
        public IntegerDynamicProblem(int epochLength, UpdatePolicy updatePolicy = UpdatePolicy.AfterEachBatchEvaluation)
            : this(new EvaluationCountSchedule(epochLength), updatePolicy)
        { }

        public IntegerDynamicProblem(IEpochSchedule schedule, UpdatePolicy updatePolicy = UpdatePolicy.AfterEachBatchEvaluation)
            : base(SingleObjective.Minimize, new IntegerSearchSpace(), RandomNumberGenerator.Create(0),
                schedule, updatePolicy)
        { }

        private readonly List<int> scoredAgainst = [];

        public int Updates { get; private set; }

        /// <summary>The environment version each evaluation was scored against, in evaluation order.</summary>
        public IReadOnlyList<int> ScoredAgainst => scoredAgainst;

        protected override ObjectiveVector Evaluate(int candidate, IRandomNumberGenerator random,
                                                 int epoch)
        {
            scoredAgainst.Add(epoch);
            return candidate;
        }

        protected override void Update() => Updates++;
    }

    private sealed record ProblemEvaluator : StatelessEvaluator<int, IntegerSearchSpace, IntegerDynamicProblem>
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<int> candidates,
                                                                IRandomNumberGenerator random,
                                                                IntegerSearchSpace searchSpace,
                                                                IntegerDynamicProblem problem) =>
            problem.Evaluate(candidates, random);
    }

    // Runs over every problem over integers, so only a wrapper restricts the problems it supports. It is never run.
    private sealed record AnyProblemAlgorithm : Algorithm<AnyProblemAlgorithm, int, PopulationState<int>>
    {
        protected override IAlgorithmExecutor<PopulationState<int>> CreateExecutor<TSearchSpace, TProblem>(
            ResolutionScope<int, TSearchSpace, TProblem, PopulationState<int>> scope) =>
            throw new NotSupportedException();
    }

    private sealed record BatchEvaluationAlgorithm(ValueArray<ValueArray<int>> Batches)
        : Algorithm<BatchEvaluationAlgorithm, int, IntegerSearchSpace, IntegerDynamicProblem, PopulationState<int>>
    {
        public IOperator<Evaluation, int> Evaluator { get; init; } = new ProblemEvaluator();

        public static Parameter<BatchEvaluationAlgorithm, IOperator<Evaluation, int>> EvaluatorParameter { get; } =
            new(nameof(Evaluator), static algorithm => algorithm.Evaluator, static (algorithm, value) => algorithm with { Evaluator = value });

        public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), EvaluatorParameter];

        protected override IAlgorithmExecutor<PopulationState<int>> CreateExecutor(
            ResolutionScope<int, IntegerSearchSpace, IntegerDynamicProblem, PopulationState<int>> scope) =>
            new Executor(scope.Resolve(Evaluator), Batches);

        private sealed class Executor(
            IEvaluationExecutor<int> evaluator,
            ValueArray<ValueArray<int>> batches)
            : AlgorithmExecutor<PopulationState<int>>
        {
            public override async IAsyncEnumerable<PopulationState<int>> RunStreamingAsync(
                IRandomNumberGenerator random, PopulationState<int>? initialState = null, [EnumeratorCancellation] CancellationToken ct = default)
            {
                foreach (var batch in batches)
                {
                    ct.ThrowIfCancellationRequested();
                    var objectiveVectors = evaluator.Evaluate(batch, random);

                    yield return Population.From(batch.ToEvaluated(objectiveVectors)).ToPopulationState();
                    await Task.CompletedTask;
                }
            }
        }
    }
}
