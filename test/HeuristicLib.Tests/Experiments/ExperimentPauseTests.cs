using HEAL.HeuristicLib.Experiments;
using HEAL.HeuristicLib.Tests.Experiments.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Experiments;

public class ExperimentPauseTests
{
    [Fact]
    public async Task RequestPause_EndsTheStreamOnceTheActiveTrialDeliversItsState_AndANewStreamResumes()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var gate = new StepGate();
        var run = ExperimentTestSupport.CreateRun(new SteppingAlgorithm(3, gate.BeforeStep).Repeat(2));
        var entries = new List<(int Repetition, int Candidate)>();

        await foreach (var (trial, state) in run.Stream())
        {
            entries.Add((trial.Repetition, MetaAlgorithmTestHelpers.StateCandidate(state)));
            if (entries.Count == 1)
            {
                await gate.WaitUntilHoldingAsync(1, cancellationToken);
                run.RequestPause();
                gate.Release(1);
            }
        }

        entries.ShouldBe([(0, 1), (0, 2)]);
        run.LifecycleState.ShouldBe(RunLifecycleState.Paused);
        run.Trials.Select(trial => trial.Run.LifecycleState).ShouldBe([RunLifecycleState.Paused, RunLifecycleState.Ready]);

        gate.Open();
        var resumed = (await run.Stream().ToListAsync(cancellationToken)).Select(entry => (entry.Trial.Repetition, MetaAlgorithmTestHelpers.StateCandidate(entry.State)));

        resumed.ShouldBe([(0, 3), (1, 1), (1, 2), (1, 3)]);
        run.LifecycleState.ShouldBe(RunLifecycleState.Completed);
    }

    // The yield after a state posts the rest of the trial to the context of the thread that delivered the state. This one
    // requests the pause before it runs the rest. A step that ends before the trial awaits it continues the trial on another
    // thread, without the context, and the next step tries again.
    [Fact]
    public async Task RequestPause_WhileTheTrialYieldsItsThread_StartsNoFurtherIteration()
    {
        var startedSteps = 0;
        int? startedStepsAtPause = null;
        var context = new PostInterceptingContext();
        var algorithm = new SteppingAlgorithm(1_000, async ct =>
        {
            startedSteps++;
            await Task.Delay(1, ct);
        }, () => SynchronizationContext.SetSynchronizationContext(context));
        var run = ExperimentTestSupport.CreateRun(algorithm.Repeat(1));
        context.BeforePost = () =>
        {
            startedStepsAtPause ??= startedSteps;
            run.RequestPause();
        };

        await run.Stream().ToListAsync(TestContext.Current.CancellationToken);

        run.LifecycleState.ShouldBe(RunLifecycleState.Paused);
        startedStepsAtPause.ShouldNotBeNull();
        startedSteps.ShouldBe(startedStepsAtPause.Value);
    }

    [Fact]
    public async Task RequestPause_WhileNoStreamIsActive_HasNoEffect()
    {
        var run = ExperimentTestSupport.CreateRun(new SteppingAlgorithm(2).Repeat(2));

        run.RequestPause();
        var entries = await run.Stream().ToListAsync(TestContext.Current.CancellationToken);

        entries.Count.ShouldBe(4);
        run.LifecycleState.ShouldBe(RunLifecycleState.Completed);
    }

    // The canceled token ends the stream before the next state, and it takes precedence over the pause request, which
    // makes the trial stop after its current iteration. The state the trial finishes meanwhile is not streamed, and the
    // trial continues from it.
    [Fact]
    public async Task WithCancellation_PausesTheExperimentAndThrowsWithItsTokenAlsoAfterAPauseRequest()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var gate = new StepGate();
        var run = ExperimentTestSupport.CreateRun(new SteppingAlgorithm(3, gate.BeforeStep).Repeat(2));
        using var reading = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var candidates = new List<int>();

        var thrown = await Should.ThrowAsync<OperationCanceledException>(async () =>
        {
            await foreach (var (_, state) in run.Stream().WithCancellation(reading.Token))
            {
                candidates.Add(MetaAlgorithmTestHelpers.StateCandidate(state));
                await gate.WaitUntilHoldingAsync(1, cancellationToken);
                await reading.CancelAsync();
                run.RequestPause();
                gate.Release(1);
            }
        });

        thrown.CancellationToken.ShouldBe(reading.Token);
        candidates.ShouldBe([1]);
        run.LifecycleState.ShouldBe(RunLifecycleState.Paused);
        run.Trials.Select(trial => trial.Run.LifecycleState).ShouldBe([RunLifecycleState.Paused, RunLifecycleState.Ready]);
        gate.Open();
        (await run.CompleteAsync()).Select(result => MetaAlgorithmTestHelpers.StateCandidate(result.State)).ShouldBe([3, 3]);
    }

    // Trials run ahead of the consumer, so the token has to pause them without waiting for the next state to be requested.
    [Fact]
    public async Task WithCancellation_PausesTheTrialsWhileTheConsumerStillHandlesAState()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var gate = new StepGate();
        var run = ExperimentTestSupport.CreateRun(new SteppingAlgorithm(3, gate.BeforeStep).Repeat(2));
        using var reading = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        await Should.ThrowAsync<OperationCanceledException>(async () =>
        {
            await foreach (var _ in run.Stream().WithCancellation(reading.Token))
            {
                await gate.WaitUntilHoldingAsync(1, cancellationToken);
                await reading.CancelAsync();
                gate.Open();
                while (run.Trials[0].Run.LifecycleState == RunLifecycleState.Running)
                    await Task.Delay(1, cancellationToken);
            }
        });

        run.Trials.Select(trial => trial.Run.LifecycleState).ShouldBe([RunLifecycleState.Paused, RunLifecycleState.Ready]);
    }

    [Fact]
    public async Task TheRunToken_CanceledWhileWithCancellationPausesTheTrials_IsTheOneThrown()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var runCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        using var reading = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var gate = new StepGate();
        var run = ExperimentTestSupport.CreateRun(new SteppingAlgorithm(3, gate.BeforeStep).Repeat(2), cancellationToken: runCancellation.Token);
        await using var states = run.Stream().GetAsyncEnumerator(reading.Token);
        (await states.MoveNextAsync()).ShouldBeTrue();
        await gate.WaitUntilHoldingAsync(1, cancellationToken);

        // The canceled reading token waits for the held iteration, which only the run's token can end.
        await reading.CancelAsync();
        var next = states.MoveNextAsync().AsTask();
        await runCancellation.CancelAsync();

        var thrown = await Should.ThrowAsync<OperationCanceledException>(() => next);
        thrown.CancellationToken.ShouldBe(runCancellation.Token);
        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
    }

    [Fact]
    public async Task TheRunToken_TakesPrecedenceOverTheWithCancellationToken()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var runCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        using var reading = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var gate = new StepGate();
        var run = ExperimentTestSupport.CreateRun(new SteppingAlgorithm(3, gate.BeforeStep).Repeat(2), cancellationToken: runCancellation.Token);

        var thrown = await Should.ThrowAsync<OperationCanceledException>(async () =>
        {
            await foreach (var _ in run.Stream().WithCancellation(reading.Token))
            {
                await reading.CancelAsync();
                await runCancellation.CancelAsync();
            }
        });

        thrown.CancellationToken.ShouldBe(runCancellation.Token);
        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
        run.Trials.Select(trial => trial.Run.LifecycleState).ShouldBe([RunLifecycleState.Canceled, RunLifecycleState.Ready]);
    }

    [Fact]
    public async Task ATrialPausedThroughItsRun_LeavesTheStreamedExperimentPausedOnceTheOthersEnd()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var gate = new StepGate();
        var run = ExperimentTestSupport.CreateRun(new SteppingAlgorithm(3, gate.BeforeStep).Repeat(2));
        var entries = new List<(int Repetition, int Candidate)>();

        await foreach (var (trial, state) in run.Stream())
        {
            entries.Add((trial.Repetition, MetaAlgorithmTestHelpers.StateCandidate(state)));
            if (entries.Count == 1)
            {
                await gate.WaitUntilHoldingAsync(1, cancellationToken);
                run.Trials[0].Run.RequestPause();
                gate.Open();
            }
        }

        entries.ShouldBe([(0, 1), (0, 2), (1, 1), (1, 2), (1, 3)]);
        run.LifecycleState.ShouldBe(RunLifecycleState.Paused);
        run.Trials.Select(trial => trial.Run.LifecycleState).ShouldBe([RunLifecycleState.Paused, RunLifecycleState.Completed]);
        var resumed = (await run.Stream().ToListAsync(cancellationToken)).Select(entry => (entry.Trial.Repetition, MetaAlgorithmTestHelpers.StateCandidate(entry.State)));
        resumed.ShouldBe([(0, 3)]);
        run.LifecycleState.ShouldBe(RunLifecycleState.Completed);
    }

    [Fact]
    public async Task ATrialPausedThroughItsRun_ContinuesWhileCompleteAsyncRunsIt()
    {
        var gate = new StepGate();
        var run = ExperimentTestSupport.CreateRun(new SteppingAlgorithm(3, gate.BeforeStep).Repeat(1));

        var completion = run.CompleteAsync();
        await gate.WaitUntilHoldingAsync(1, TestContext.Current.CancellationToken);
        run.Trials[0].Run.RequestPause();
        gate.Open();
        var results = await completion;

        results.Select(result => MetaAlgorithmTestHelpers.StateCandidate(result.State)).ShouldBe([3]);
        run.LifecycleState.ShouldBe(RunLifecycleState.Completed);
        run.Trials[0].Run.LifecycleState.ShouldBe(RunLifecycleState.Completed);
    }

    [Fact]
    public async Task RequestPause_HasNoEffectWhileCompleteAsyncRunsTheTrials()
    {
        var gate = new StepGate();
        var run = ExperimentTestSupport.CreateRun(new SteppingAlgorithm(3, gate.BeforeStep).Repeat(2));

        var completion = run.CompleteAsync();
        await gate.WaitUntilHoldingAsync(1, TestContext.Current.CancellationToken);
        run.RequestPause();
        gate.Open();
        var results = await completion;

        results.Select(result => MetaAlgorithmTestHelpers.StateCandidate(result.State)).ShouldBe([3, 3]);
        run.LifecycleState.ShouldBe(RunLifecycleState.Completed);
    }

    [Fact]
    public async Task AResumedExperiment_RejectsAnInitialStateAndStartsItsRemainingTrialsFromTheFirstOne()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var gate = new StepGate();
        var run = ExperimentTestSupport.CreateRun(new SteppingAlgorithm(2, gate.BeforeStep).Repeat(2));

        var stream = run.Stream(initialState: ExperimentTestSupport.CreateState(10)).GetAsyncEnumerator(cancellationToken);
        (await stream.MoveNextAsync()).ShouldBeTrue();
        MetaAlgorithmTestHelpers.StateCandidate(stream.Current.State).ShouldBe(11);
        await gate.WaitUntilHoldingAsync(1, cancellationToken);
        var disposal = stream.DisposeAsync().AsTask();
        gate.Release(1);
        await disposal;

        run.LifecycleState.ShouldBe(RunLifecycleState.Paused);
        Should.Throw<InvalidOperationException>(() => run.Stream(initialState: ExperimentTestSupport.CreateState(20)));
        run.LifecycleState.ShouldBe(RunLifecycleState.Paused);
        gate.Open();
        var results = await run.CompleteAsync();

        results.Select(result => MetaAlgorithmTestHelpers.StateCandidate(result.State)).ShouldBe([12, 12]);
        run.LifecycleState.ShouldBe(RunLifecycleState.Completed);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CancelingThePausedExperimentsToken_EndsItsPausedTrialsWhenItResumes(bool streamed)
    {
        var disposalCount = 0;
        var algorithm = new DisposalTrackingAlgorithm(Dispose: () =>
        {
            disposalCount++;
            return ValueTask.CompletedTask;
        }, MoveAfterFirstYield: _ => ValueTask.FromResult(true));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var run = ExperimentTestSupport.CreateRun(algorithm.Repeat(2), cancellationToken: cancellation.Token);
        _ = await run.Stream().FirstAsync(TestContext.Current.CancellationToken);
        run.Trials.Select(trial => trial.Run.LifecycleState).ShouldBe([RunLifecycleState.Paused, RunLifecycleState.Ready]);
        disposalCount.ShouldBe(0);

        await cancellation.CancelAsync();
        var thrown = await Should.ThrowAsync<OperationCanceledException>(async () =>
        {
            if (streamed)
                await run.Stream().ToListAsync(TestContext.Current.CancellationToken);
            else
                await run.CompleteAsync();
        });

        thrown.CancellationToken.ShouldBe(cancellation.Token);
        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
        run.Trials.Select(trial => trial.Run.LifecycleState).ShouldBe([RunLifecycleState.Canceled, RunLifecycleState.Ready]);
        disposalCount.ShouldBe(1);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CancelingTheToken_AlsoEndsAPausedTrialThatHasNotContinuedYet(bool streamed)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var gate = new StepGate();
        var run = ExperimentTestSupport.CreateRun(new SteppingAlgorithm(4, gate.BeforeStep).Repeat(2), cancellationToken: cancellation.Token);
        var pausing = run.Stream(maxDegreeOfParallelism: 2).ToListAsync(cancellationToken).AsTask();
        await gate.WaitUntilHoldingAsync(2, cancellationToken);
        run.RequestPause();
        gate.Release(2);
        await pausing;
        run.Trials.ShouldAllBe(trial => trial.Run.LifecycleState == RunLifecycleState.Paused);

        // The first trial holds the only worker, so the second one has not continued when the token is canceled.
        var resumed = streamed ? run.Stream().ToListAsync(cancellationToken).AsTask() : (Task)run.CompleteAsync();
        await gate.WaitUntilHoldingAsync(1, cancellationToken);
        await cancellation.CancelAsync();
        await Should.ThrowAsync<OperationCanceledException>(() => resumed);

        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
        run.Trials.ShouldAllBe(trial => trial.Run.LifecycleState == RunLifecycleState.Canceled);
    }

    // A trial started directly did not get the experiment's initial state.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ATrialStartedDirectlyWhileTheExperimentIsPaused_FailsInsteadOfResuming(bool completed)
    {
        var gate = new StepGate();
        var run = ExperimentTestSupport.CreateRun(new SteppingAlgorithm(3, gate.BeforeStep).Repeat(2));
        var pausing = run.Stream(initialState: ExperimentTestSupport.CreateState(10)).ToListAsync(TestContext.Current.CancellationToken).AsTask();
        await gate.WaitUntilHoldingAsync(1, TestContext.Current.CancellationToken);
        run.RequestPause();
        gate.Open();
        await pausing;
        run.Trials.Select(trial => trial.Run.LifecycleState).ShouldBe([RunLifecycleState.Paused, RunLifecycleState.Ready]);
        await foreach (var _ in run.Trials[1].Run.Stream())
        {
            if (!completed)
                break;
        }

        var exception = await Should.ThrowAsync<AggregateException>(() => run.CompleteAsync());

        exception.InnerExceptions.Cast<ExperimentTrialException>().Select(failure => failure.Repetition).ShouldBe([1]);
        run.LifecycleState.ShouldBe(RunLifecycleState.Failed);
        run.Trials[0].Run.LifecycleState.ShouldBe(RunLifecycleState.Completed);
    }

    [Fact]
    public async Task ATrialFailure_IsReportedWhenTheResumedExperimentEnds()
    {
        var experiment = Experiment.Create([
            new ProbeAlgorithm(0, FailDuringExecution: true).AsParameterGrid(),
            new ProbeAlgorithm(1).AsParameterGrid(),
            new ProbeAlgorithm(2).AsParameterGrid()]);
        var run = ExperimentTestSupport.CreateRun(experiment);

        _ = await run.Stream().FirstAsync(TestContext.Current.CancellationToken);

        run.LifecycleState.ShouldBe(RunLifecycleState.Paused);
        var exception = await Should.ThrowAsync<AggregateException>(() => run.CompleteAsync());
        exception.InnerExceptions.Cast<ExperimentTrialException>().Select(failure => failure.ParameterCandidateIndex).ShouldBe([0]);
        run.LifecycleState.ShouldBe(RunLifecycleState.Failed);
    }

    private sealed class PostInterceptingContext : SynchronizationContext
    {
        public Action? BeforePost { get; set; }

        public override void Post(SendOrPostCallback d, object? state)
        {
            BeforePost?.Invoke();
            base.Post(d, state);
        }
    }
}
