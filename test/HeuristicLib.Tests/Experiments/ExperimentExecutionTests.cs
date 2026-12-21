using System.Runtime.CompilerServices;
using HEAL.HeuristicLib.Experiments;
using HEAL.HeuristicLib.Tests.Experiments.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Experiments;

public class ExperimentExecutionTests
{
    [Fact]
    public async Task SequentialExecution_StreamsTrialsInTrialOrder()
    {
        var experiment = CreateExperiment(new ProbeAlgorithm(10), new ProbeAlgorithm(20), new ProbeAlgorithm(30));
        var run = ExperimentTestSupport.CreateRun(experiment);

        var entries = await run.Stream(maxDegreeOfParallelism: 1)
            .ToListAsync(TestContext.Current.CancellationToken);

        entries.Select(entry => entry.Trial.ParameterCandidateIndex).ShouldBe([0, 1, 2]);
        entries.Select(entry => MetaAlgorithmTestHelpers.StateCandidate(entry.State)).ShouldBe([10, 20, 30]);
    }

    [Fact]
    public async Task BoundedConcurrency_LimitsActiveTrials()
    {
        var probe = new ExecutionProbe();
        var algorithm = new ProbeAlgorithm(1, probe, DelayMilliseconds: 30);
        var experiment = algorithm.Repeat(6);
        var run = experiment.CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);

        _ = await run.CompleteAsync(maxDegreeOfParallelism: 2);

        probe.SetupCount.ShouldBe(6);
        probe.ExecutionCount.ShouldBe(6);
        probe.MaximumActiveExecutions.ShouldBeLessThanOrEqualTo(2);
    }

    // -1 runs one trial per processor, as Parallel.ForEachAsync does, and a cap of the trial count runs all at once.
    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(-1)]
    public async Task AMaximumDegreeOfParallelism_SetsHowManyTrialsAreActiveAtOnce(int maxDegreeOfParallelism)
    {
        var gate = new StepGate();
        var run = ExperimentTestSupport.CreateRun(new SteppingAlgorithm(2, gate.BeforeStep).Repeat(4));
        var expected = maxDegreeOfParallelism == -1 ? Math.Min(4, Environment.ProcessorCount) : maxDegreeOfParallelism;

        // The gate holds every active trial, so no worker is left to start another one.
        var completion = run.CompleteAsync(maxDegreeOfParallelism);
        await gate.WaitUntilHoldingAsync(expected, TestContext.Current.CancellationToken);

        run.Trials.Count(trial => trial.Run.LifecycleState == RunLifecycleState.Running).ShouldBe(expected);
        gate.Open();
        _ = await completion;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RandomAssignments_DoNotDependOnTheDegreeOfParallelism(bool shareRandomStreams)
    {
        var probe = new ExecutionProbe();
        var algorithm = new ProbeAlgorithm(0, probe, DelayMilliseconds: 30, UseRandomValue: true);
        var grid = algorithm.AsParameterGrid()
            .VaryBy([0, 1], (configuration, value) => configuration with { Value = value });
        var experiment = Experiment.Create(grid, repetitions: 3) with
        { ShareRandomStreamsAcrossParameterCandidates = shareRandomStreams };
        var problems = new[] { MetaAlgorithmTestHelpers.CreateIntegerProblem(), MetaAlgorithmTestHelpers.CreateIntegerProblem(), MetaAlgorithmTestHelpers.CreateIntegerProblem() };
        var sequentialRun = experiment.CreateRun(problems, RandomNumberGenerator.Create(123), cancellationToken: TestContext.Current.CancellationToken);
        var concurrentRun = experiment.CreateRun(problems, RandomNumberGenerator.Create(123), cancellationToken: TestContext.Current.CancellationToken);

        var sequential = await sequentialRun.CompleteAsync(maxDegreeOfParallelism: 1);
        probe.MaximumActiveExecutions.ShouldBe(1);
        var concurrent = await concurrentRun.CompleteAsync(maxDegreeOfParallelism: 2);

        probe.MaximumActiveExecutions.ShouldBe(2);
        sequential.Length.ShouldBe(18);
        sequential.Select(result => (result.Trial.ProblemPosition, result.Trial.ParameterCandidateIndex, result.Trial.Repetition, MetaAlgorithmTestHelpers.StateCandidate(result.State)))
            .ShouldBe(concurrent.Select(result => (result.Trial.ProblemPosition, result.Trial.ParameterCandidateIndex, result.Trial.Repetition, MetaAlgorithmTestHelpers.StateCandidate(result.State))));
    }

    // With a trial on every pool thread, other pool work such as a stream reader or a timer runs only when a trial returns
    // its thread between two states.
    [Fact]
    public async Task Trial_ReturnsItsPoolThreadAfterEveryState()
    {
        // The runtime reports the value whenever a pool work item of the experiment starts on a thread.
        var startedWorkItems = 0;
        var insideExperiment = new AsyncLocal<bool>(change =>
        {
            if (change is { ThreadContextChanged: true, CurrentValue: true })
                Interlocked.Increment(ref startedWorkItems);
        });
        var workItemOfStep = new List<int>();
        var algorithm = new SteppingAlgorithm(4, _ =>
        {
            workItemOfStep.Add(Volatile.Read(ref startedWorkItems));
            return Task.CompletedTask;
        });
        var run = ExperimentTestSupport.CreateRun(algorithm.Repeat(1));

        insideExperiment.Value = true;
        var trials = run.StartTrials();
        insideExperiment.Value = false;
        await Task.WhenAll(trials);

        // The three steps after the first.
        workItemOfStep.Count.ShouldBe(3);
        workItemOfStep.ShouldBeUnique();
    }

    [Fact]
    public async Task Cancellation_StopsAllActiveConcurrentTrials()
    {
        var probe = new ExecutionProbe();
        var experiment = CreateExperiment(
            new ProbeAlgorithm(1, probe, DelayMilliseconds: 1_000),
            new ProbeAlgorithm(2, probe, DelayMilliseconds: 1_000),
            new ProbeAlgorithm(3, probe, DelayMilliseconds: 1_000));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var run = ExperimentTestSupport.CreateRun(experiment, cancellationToken: cancellation.Token);

        // Cancel only once every trial is active, however long the trials take to start.
        var completion = run.CompleteAsync(maxDegreeOfParallelism: 3);
        await probe.WaitForExecutionsAsync(3, TestContext.Current.CancellationToken);
        await cancellation.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() => completion);

        probe.ExecutionCount.ShouldBe(3);
        probe.ActiveExecutions.ShouldBe(0);
        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
        run.Trials.ShouldAllBe(trial => trial.Run.LifecycleState == RunLifecycleState.Canceled);
    }

    [Fact]
    public async Task Cancellation_TakesPrecedenceOverTrialFailures()
    {
        var experiment = CreateExperiment(
            new ProbeAlgorithm(1, FailDuringExecution: true),
            new ProbeAlgorithm(2, DelayMilliseconds: 1_000),
            new ProbeAlgorithm(3, DelayMilliseconds: 1_000));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var run = ExperimentTestSupport.CreateRun(experiment, cancellationToken: cancellation.Token);
        cancellation.CancelAfter(TimeSpan.FromMilliseconds(30));

        await Should.ThrowAsync<OperationCanceledException>(() =>
            run.CompleteAsync(maxDegreeOfParallelism: 2));
        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
    }

    [Fact]
    public async Task CompleteAsync_ReportsTheFailureOfEveryTrialAlsoWhenTheTokenIsCanceledMeanwhile()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var algorithm = new SteppingAlgorithm(2, async _ =>
        {
            await cancellation.CancelAsync();
            throw new InvalidOperationException("The step failed.");
        });
        var run = ExperimentTestSupport.CreateRun(algorithm.Repeat(1), cancellationToken: cancellation.Token);

        var exception = await Should.ThrowAsync<AggregateException>(() => run.CompleteAsync());

        exception.InnerExceptions.Single().ShouldBeOfType<ExperimentTrialException>().InnerException.ShouldBeOfType<InvalidOperationException>();
        run.LifecycleState.ShouldBe(RunLifecycleState.Failed);
    }

    [Fact]
    public async Task DisposingConcurrentStream_PausesActiveTrialsAndLeavesPendingTrialsUnstarted()
    {
        var gate = new StepGate();
        var run = new SteppingAlgorithm(3, gate.BeforeStep).Repeat(4).CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);

        var enumerator = run.Stream(maxDegreeOfParallelism: 2).GetAsyncEnumerator(TestContext.Current.CancellationToken);
        (await enumerator.MoveNextAsync()).ShouldBeTrue();
        await gate.WaitUntilHoldingAsync(2, TestContext.Current.CancellationToken);
        // Leaving waits for the active trials to finish their iterations.
        var disposal = enumerator.DisposeAsync().AsTask();
        gate.Release(2);
        await disposal;

        run.LifecycleState.ShouldBe(RunLifecycleState.Paused);
        run.Trials.Select(trial => trial.Run.LifecycleState).ShouldBe([RunLifecycleState.Paused, RunLifecycleState.Paused, RunLifecycleState.Ready, RunLifecycleState.Ready]);
        gate.Open();
        var results = await run.CompleteAsync(maxDegreeOfParallelism: 2);
        results.Select(result => MetaAlgorithmTestHelpers.StateCandidate(result.State)).ShouldBe([3, 3, 3, 3]);
        run.LifecycleState.ShouldBe(RunLifecycleState.Completed);
    }

    [Fact]
    public async Task DisposingStream_WaitsForTheActiveIterationUntilTheRunTokenEndsIt()
    {
        var enteredWait = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var disposalCount = 0;
        var algorithm = new DisposalTrackingAlgorithm(
            Dispose: () =>
            {
                disposalCount++;
                return ValueTask.CompletedTask;
            },
            MoveAfterFirstYield: async token =>
            {
                enteredWait.SetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
                return false;
            });
        var testToken = TestContext.Current.CancellationToken;
        using var runCancellation = CancellationTokenSource.CreateLinkedTokenSource(testToken);
        var run = ExperimentTestSupport.CreateRun(algorithm.Repeat(2), cancellationToken: runCancellation.Token);
        var stream = run.Stream().GetAsyncEnumerator(testToken);
        (await stream.MoveNextAsync()).ShouldBeTrue();
        await enteredWait.Task.WaitAsync(testToken);

        var disposal = stream.DisposeAsync().AsTask();
        await Task.Delay(100, testToken);
        disposal.IsCompleted.ShouldBeFalse();
        await runCancellation.CancelAsync();
        await disposal.WaitAsync(TimeSpan.FromSeconds(30), testToken);

        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
        run.Trials.Select(trial => trial.Run.LifecycleState).ShouldBe([RunLifecycleState.Canceled, RunLifecycleState.Ready]);
        disposalCount.ShouldBe(1);
    }

    [Fact]
    public async Task StartTrials_ReturnsBeforeTheFirstIterationOfATrialEnds()
    {
        using var released = new ManualResetEventSlim();
        var releasedInTime = false;
        var run = new BlockingAlgorithm(() => releasedInTime = released.Wait(TimeSpan.FromSeconds(10), CancellationToken.None))
            .Repeat(1).CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);

        var tasks = run.StartTrials();
        released.Set();
        await tasks.Single();

        releasedInTime.ShouldBeTrue();
    }

    // Blocks its first iteration, as a slow synchronous evaluation would.
    private sealed record BlockingAlgorithm(Func<bool> Block) : Algorithm<BlockingAlgorithm, int, PopulationState<int>>
    {
        protected override IAlgorithmExecutor<PopulationState<int>> CreateExecutor<TSearchSpace, TProblem>(ResolutionScope<int, TSearchSpace, TProblem, PopulationState<int>> scope) =>
            new Executor(Block);

        private sealed class Executor(Func<bool> block) : AlgorithmExecutor<PopulationState<int>>
        {
            public override async IAsyncEnumerable<PopulationState<int>> RunStreamingAsync(IRandomNumberGenerator random, PopulationState<int>? initialState = null, [EnumeratorCancellation] CancellationToken ct = default)
            {
                await Task.CompletedTask;
                block();
                yield return ExperimentTestSupport.CreateState(1);
            }
        }
    }

    [Fact]
    public async Task StartTrials_CancellationSettlesActiveAndPendingTasks()
    {
        var probe = new ExecutionProbe();
        var algorithm = new ProbeAlgorithm(1, probe, DelayMilliseconds: 1_000);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var run = algorithm.Repeat(4).CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: cancellation.Token);

        var trialTasks = run.StartTrials(maxDegreeOfParallelism: 2);
        while (probe.ExecutionCount < 2)
        {
            await Task.Delay(1, TestContext.Current.CancellationToken);
        }

        await cancellation.CancelAsync();
        await Should.ThrowAsync<OperationCanceledException>(() => Task.WhenAll(trialTasks));

        trialTasks.ShouldAllBe(task => task.IsCanceled);
        foreach (var task in trialTasks)
            (await Should.ThrowAsync<OperationCanceledException>(() => task)).CancellationToken.ShouldBe(cancellation.Token);
        probe.ExecutionCount.ShouldBe(2);
        probe.ActiveExecutions.ShouldBe(0);
    }

    [Fact]
    public async Task StartTrials_CanceledAfterAPause_KeepsTheOutcomesOfTrialsThatEndedBefore()
    {
        var testToken = TestContext.Current.CancellationToken;
        var gate = new StepGate();
        var experiment = Experiment.Create([
            new SteppingAlgorithm(3, gate.BeforeStep).AsParameterGrid(),
            new SteppingAlgorithm(1).AsParameterGrid(),
            new SteppingAlgorithm(2, _ => throw new InvalidOperationException("Step failed.")).AsParameterGrid()]);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(testToken);
        var run = ExperimentTestSupport.CreateRun(experiment, cancellationToken: cancellation.Token);

        // Only the first trial pauses. The others end.
        var states = run.Stream().GetAsyncEnumerator(testToken);
        (await states.MoveNextAsync()).ShouldBeTrue();
        await gate.WaitUntilHoldingAsync(1, testToken);
        run.Trials[0].Run.RequestPause();
        gate.Release(1);
        var remainingStates = 0;
        while (await states.MoveNextAsync())
            remainingStates++;
        remainingStates.ShouldBe(3);
        run.LifecycleState.ShouldBe(RunLifecycleState.Paused);

        var tasks = run.StartTrials();
        await gate.WaitUntilHoldingAsync(1, testToken);
        await cancellation.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() => tasks[0]);
        MetaAlgorithmTestHelpers.StateCandidate((await tasks[1]).State).ShouldBe(1);
        (await Should.ThrowAsync<ExperimentTrialException>(() => tasks[2])).ParameterCandidateIndex.ShouldBe(2);
        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
    }

    [Fact]
    public async Task StartTrials_CancellationSettlesPendingTasksWhenCleanupThrows()
    {
        var enteredWait = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finishMove = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var disposalCount = 0;
        var algorithm = new DisposalTrackingAlgorithm(
            Dispose: () =>
            {
                disposalCount++;
                return ValueTask.FromException(new InvalidOperationException("Disposal failed."));
            },
            MoveAfterFirstYield: async _ =>
            {
                enteredWait.SetResult();
                await finishMove.Task;
                return true;
            });
        var testToken = TestContext.Current.CancellationToken;
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(testToken);
        var run = ExperimentTestSupport.CreateRun(algorithm.Repeat(2), cancellationToken: cancellation.Token);
        var tasks = run.StartTrials();
        await enteredWait.Task.WaitAsync(testToken);

        await cancellation.CancelAsync();
        finishMove.SetResult();
        await Should.ThrowAsync<OperationCanceledException>(() => Task.WhenAll(tasks).WaitAsync(TimeSpan.FromSeconds(30), testToken));

        tasks.ShouldAllBe(task => task.IsCanceled);
        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
        run.Trials.Select(trial => trial.Run.LifecycleState).ShouldBe([RunLifecycleState.Canceled, RunLifecycleState.Ready]);
        disposalCount.ShouldBe(1);
    }

    [Fact]
    public async Task AMaximumDegreeOfParallelismOfOne_RunsOneTrialAtATime()
    {
        var probe = new ExecutionProbe();
        var algorithm = new ProbeAlgorithm(1, probe, DelayMilliseconds: 10);
        var run = algorithm.Repeat(3).CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);

        _ = await run.CompleteAsync(maxDegreeOfParallelism: 1);

        probe.ExecutionCount.ShouldBe(3);
        probe.MaximumActiveExecutions.ShouldBe(1);
    }

    [Fact]
    public async Task CombinedExecution_AggregatesFailuresInTrialOrderAndContinuesUnaffectedTrials()
    {
        var probe = new ExecutionProbe();
        var experiment = CreateExperiment(
            new ProbeAlgorithm(0, probe, FailDuringExecution: true),
            new ProbeAlgorithm(1, probe),
            new ProbeAlgorithm(2, probe, FailDuringSetup: true));
        var run = ExperimentTestSupport.CreateRun(experiment);

        var exception = await Should.ThrowAsync<AggregateException>(() =>
            run.CompleteAsync(maxDegreeOfParallelism: 2));

        exception.InnerExceptions.Cast<ExperimentTrialException>().Select(failure => failure.ParameterCandidateIndex).ShouldBe([0, 2]);
        run.LifecycleState.ShouldBe(RunLifecycleState.Failed);
        probe.Candidates.ShouldBe([1]);
        probe.SetupCount.ShouldBe(3);
        probe.ExecutionCount.ShouldBe(2);
    }

    [Fact]
    public async Task Stream_AggregatesFailuresInTrialOrderAndContinuesUnaffectedTrials()
    {
        var probe = new ExecutionProbe();
        var experiment = CreateExperiment(
            new ProbeAlgorithm(0, probe, FailDuringExecution: true),
            new ProbeAlgorithm(1, probe),
            new ProbeAlgorithm(2, probe, FailDuringSetup: true));
        var run = ExperimentTestSupport.CreateRun(experiment);

        var exception = await Should.ThrowAsync<AggregateException>(async () =>
            _ = await run.Stream(maxDegreeOfParallelism: 2)
                .ToListAsync(TestContext.Current.CancellationToken));

        exception.InnerExceptions.Cast<ExperimentTrialException>().Select(failure => failure.ParameterCandidateIndex).ShouldBe([0, 2]);
        run.LifecycleState.ShouldBe(RunLifecycleState.Failed);
        probe.Candidates.ShouldBe([1]);
    }

    [Fact]
    public async Task StartTrials_ExposesSuccessfulAndFailedTrialTasks()
    {
        var probe = new ExecutionProbe();
        var experiment = CreateExperiment(
            new ProbeAlgorithm(0, probe, FailDuringExecution: true),
            new ProbeAlgorithm(1, probe),
            new ProbeAlgorithm(2, probe, FailDuringSetup: true));
        var run = ExperimentTestSupport.CreateRun(experiment);

        var trialTasks = run.StartTrials(maxDegreeOfParallelism: 2);

        _ = await Should.ThrowAsync<ExperimentTrialException>(() => Task.WhenAll(trialTasks));

        trialTasks.Select(task => task.Status).ShouldBe([TaskStatus.Faulted, TaskStatus.RanToCompletion, TaskStatus.Faulted]);
        var successfulResult = await trialTasks[1];
        successfulResult.Trial.ParameterCandidateIndex.ShouldBe(1);
        MetaAlgorithmTestHelpers.StateCandidate(successfulResult.State).ShouldBe(1);
        var firstFailure = await Should.ThrowAsync<ExperimentTrialException>(() => trialTasks[0]);
        var secondFailure = await Should.ThrowAsync<ExperimentTrialException>(() => trialTasks[2]);
        new[] { firstFailure.ParameterCandidateIndex, secondFailure.ParameterCandidateIndex }.ShouldBe([0, 2]);
        probe.Candidates.ShouldBe([1]);
    }

    [Fact]
    public async Task StartTrials_SequentialExecutionStartsTrialsInTrialOrder()
    {
        var probe = new ExecutionProbe();
        var experiment = CreateExperiment(
            new ProbeAlgorithm(1, probe, DelayMilliseconds: 10),
            new ProbeAlgorithm(2, probe, DelayMilliseconds: 10),
            new ProbeAlgorithm(3, probe, DelayMilliseconds: 10));
        var run = ExperimentTestSupport.CreateRun(experiment);

        var trialTasks = run.StartTrials(maxDegreeOfParallelism: 1);
        _ = await Task.WhenAll(trialTasks);

        probe.MaximumActiveExecutions.ShouldBe(1);
        probe.Candidates.ShouldBe([1, 2, 3]);
    }

    [Fact]
    public async Task Complete_ReportsTrialsThatYieldNoState()
    {
        var experiment = CreateExperiment(new ProbeAlgorithm(0, YieldState: false), new ProbeAlgorithm(1));
        var run = ExperimentTestSupport.CreateRun(experiment);

        var exception = await Should.ThrowAsync<AggregateException>(() =>
            run.CompleteAsync(maxDegreeOfParallelism: 1));

        var trialException = exception.InnerExceptions.Single().ShouldBeOfType<ExperimentTrialException>();
        trialException.ParameterCandidateIndex.ShouldBe(0);
        trialException.InnerException.ShouldBeOfType<InvalidOperationException>();
    }

    [Fact]
    public async Task Stream_AllowsTrialsThatYieldNoState()
    {
        var experiment = CreateExperiment(new ProbeAlgorithm(0, YieldState: false), new ProbeAlgorithm(1));
        var run = ExperimentTestSupport.CreateRun(experiment);

        var entries = await run.Stream(maxDegreeOfParallelism: 1)
            .ToListAsync(TestContext.Current.CancellationToken);

        entries.Select(entry => entry.Trial.ParameterCandidateIndex).ShouldBe([1]);
        entries.Select(entry => MetaAlgorithmTestHelpers.StateCandidate(entry.State)).ShouldBe([1]);
    }

    [Fact]
    public async Task Complete_AggregatesExecutionAndMissingStateFailures()
    {
        var experiment = CreateExperiment(
            new ProbeAlgorithm(0, FailDuringExecution: true),
            new ProbeAlgorithm(1, YieldState: false),
            new ProbeAlgorithm(2));
        var run = ExperimentTestSupport.CreateRun(experiment);

        var exception = await Should.ThrowAsync<AggregateException>(() =>
            run.CompleteAsync(maxDegreeOfParallelism: -1));

        exception.InnerExceptions.Cast<ExperimentTrialException>().Select(failure => failure.ParameterCandidateIndex).ShouldBe([0, 1]);
    }

    private static Experiment<int, ProbeAlgorithm, PopulationState<int>> CreateExperiment(params IReadOnlyList<ProbeAlgorithm> algorithms) =>
        Experiment.Create([.. algorithms.Select(algorithm => algorithm.AsParameterGrid())]);
}
