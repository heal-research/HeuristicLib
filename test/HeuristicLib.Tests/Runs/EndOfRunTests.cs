using HEAL.HeuristicLib.Experiments;
using HEAL.HeuristicLib.Tests.Experiments.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Runs;

// A run in a terminal state has recorded everything, so a thread that sees the state can read the results.
public class EndOfRunTests
{
    [Fact]
    public async Task CancelingBetweenIterations_EndsTheRunAfterItsCallIsRecorded()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        AlgorithmRun? observed = null;
        var algorithm = new SteppingAlgorithm(3);
        var calls = algorithm.Calls.Trace(call => (call.Event, observed!.LifecycleState));
        var run = algorithm.CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), [calls], cancellationToken: cancellation.Token);
        observed = run;

        await Should.ThrowAsync<OperationCanceledException>(async () =>
        {
            await foreach (var _ in run.Stream())
                await cancellation.CancelAsync();
        });

        run.Result(calls).Snapshot().Values.ShouldBe(
        [
            (AlgorithmCallEvent.Started, RunLifecycleState.Running),
            (AlgorithmCallEvent.Stopped, RunLifecycleState.Running),
        ]);
        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
    }

    [Fact]
    public async Task CancelingAPausedRun_EndsItAfterItsCallIsRecorded()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        AlgorithmRun? observed = null;
        var algorithm = new SteppingAlgorithm(3);
        var calls = algorithm.Calls.Trace(call => (call.Event, observed!.LifecycleState));
        var run = algorithm.CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), [calls], cancellationToken: cancellation.Token);
        observed = run;
        _ = await run.Stream().FirstAsync(TestContext.Current.CancellationToken);
        run.LifecycleState.ShouldBe(RunLifecycleState.Paused);

        await cancellation.CancelAsync();
        await Should.ThrowAsync<OperationCanceledException>(() => run.CompleteAsync());

        run.Result(calls).Snapshot().Values[^1].ShouldBe((AlgorithmCallEvent.Stopped, RunLifecycleState.Running));
        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
    }

    // A compiler-generated iterator has cleaned up before its exception arrives. A handwritten one cleans up when disposed.
    [Theory]
    [InlineData(false, RunLifecycleState.Failed)]
    [InlineData(true, RunLifecycleState.Canceled)]
    public async Task ExceptionWithinAnIteration_EndsTheRunAfterTheCleanup(bool cancel, RunLifecycleState expected)
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        AlgorithmRun? observed = null;
        var duringCleanup = new List<(RunLifecycleState State, Exception? Failure)>();
        var algorithm = new DisposalTrackingAlgorithm(
            Dispose: () =>
            {
                duringCleanup.Add((observed!.LifecycleState, observed.Failure));
                return ValueTask.CompletedTask;
            },
            MoveAfterFirstYield: token =>
            {
                if (!cancel)
                    throw new InvalidDataException("Bad data.");
                cancellation.Cancel();
                token.ThrowIfCancellationRequested();
                return ValueTask.FromResult(false);
            });
        var run = algorithm.CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: cancellation.Token);
        observed = run;

        (await Record.ExceptionAsync(() => run.CompleteAsync())).ShouldNotBeNull();

        duringCleanup.ShouldBe([(RunLifecycleState.Running, null)]);
        run.LifecycleState.ShouldBe(expected);
    }

    [Fact]
    public async Task LeavingACanceledStreamWithAFailingCleanup_EndsTheRunAfterTheCleanup()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        AlgorithmRun? observed = null;
        var duringCleanup = new List<RunLifecycleState>();
        var algorithm = new DisposalTrackingAlgorithm(() =>
        {
            duringCleanup.Add(observed!.LifecycleState);
            return ValueTask.FromException(new InvalidOperationException("Disposal failed."));
        });
        var run = algorithm.CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: cancellation.Token);
        observed = run;
        var states = run.Stream().GetAsyncEnumerator(TestContext.Current.CancellationToken);
        (await states.MoveNextAsync()).ShouldBeTrue();

        await cancellation.CancelAsync();
        await states.DisposeAsync();

        duringCleanup.ShouldBe([RunLifecycleState.Running]);
        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
    }

    [Fact]
    public async Task CancelingAPausedExperiment_EndsItsTrialAfterTheCallIsRecorded()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        AlgorithmRun? observed = null;
        var algorithm = new SteppingAlgorithm(int.MaxValue);
        var calls = algorithm.Calls.Trace(call => (call.Event, observed!.LifecycleState));
        var run = algorithm.Repeat(1).CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), [calls], cancellationToken: cancellation.Token);
        var trial = run.Trials.ShouldHaveSingleItem().Run;
        observed = trial;
        await foreach (var _ in run.Stream())
            run.RequestPause();
        run.LifecycleState.ShouldBe(RunLifecycleState.Paused);

        await cancellation.CancelAsync();
        await Should.ThrowAsync<OperationCanceledException>(async () => _ = await run.Stream().CountAsync(TestContext.Current.CancellationToken));

        trial.Result(calls).Snapshot().Values[^1].ShouldBe((AlgorithmCallEvent.Stopped, RunLifecycleState.Running));
        trial.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
    }
}
