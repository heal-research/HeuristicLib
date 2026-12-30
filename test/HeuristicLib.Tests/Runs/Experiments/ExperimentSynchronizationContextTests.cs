using HEAL.HeuristicLib.Experiments;
using HEAL.HeuristicLib.Tests.Experiments.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Experiments;

// A user interface thread runs the continuations posted to its context itself, so none runs while it blocks.
public sealed class ExperimentSynchronizationContextTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Complete_ReturnsOnAThreadWhoseContextCannotRunContinuations(int maxDegreeOfParallelism)
    {
        var run = ExperimentTestSupport.CreateRun(new ProbeAlgorithm(7, DelayMilliseconds: 1).Repeat(3));

        var results = await RunOnBlockedContext(() => run.Complete(maxDegreeOfParallelism));

        results.Select(entry => MetaAlgorithmTestHelpers.StateCandidate(entry.State)).ShouldBe([7, 7, 7]);
        run.LifecycleState.ShouldBe(RunLifecycleState.Completed);
    }

    [Fact]
    public async Task Complete_ThrowsTheCancellationOnAThreadWhoseContextCannotRunContinuations()
    {
        using var cancellation = new CancellationTokenSource();
        var gate = new StepGate();
        var run = ExperimentTestSupport.CreateRun(new SteppingAlgorithm(3, gate.BeforeStep).Repeat(2), cancellationToken: cancellation.Token);

        var completion = RunOnBlockedContext(() => run.Complete());
        await gate.WaitUntilHoldingAsync(1, TestContext.Current.CancellationToken);
        await cancellation.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(completion);
        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
    }

    [Fact]
    public async Task Stream_EnumeratesOnAThreadWhoseContextCannotRunContinuations()
    {
        var run = ExperimentTestSupport.CreateRun(new ProbeAlgorithm(7, DelayMilliseconds: 1).Repeat(3));

        var states = await RunOnBlockedContext(() =>
        {
            var candidates = new List<int>();
            foreach (var (_, state) in run.Stream())
                candidates.Add(MetaAlgorithmTestHelpers.StateCandidate(state));
            return candidates;
        });

        states.ShouldBe([7, 7, 7]);
        run.LifecycleState.ShouldBe(RunLifecycleState.Completed);
    }

    // Leaving the loop waits for the trial in progress, so the loop is left only once the trial holds at the gate.
    // The gate opens only once the thread blocks in that wait.
    [Fact]
    public async Task Stream_CanBeLeftWhileATrialComputesOnAThreadWhoseContextCannotRunContinuations()
    {
        var gate = new StepGate();
        var run = ExperimentTestSupport.CreateRun(new SteppingAlgorithm(3, gate.BeforeStep).Repeat(2));
        var leaving = new TaskCompletionSource<Thread>(TaskCreationOptions.RunContinuationsAsynchronously);
        var holding = gate.WaitUntilHoldingAsync(1, TestContext.Current.CancellationToken);

        var left = RunOnBlockedContext(() =>
        {
            foreach (var _ in run.Stream())
            {
                holding.Wait(Limit).ShouldBeTrue();
                if (leaving.TrySetResult(Thread.CurrentThread))
                    break;
            }

            return true;
        });
        var thread = await leaving.Task.WaitAsync(Limit, TestContext.Current.CancellationToken);
        SpinWait.SpinUntil(() => thread.ThreadState.HasFlag(ThreadState.WaitSleepJoin), Limit).ShouldBeTrue();
        gate.Open();
        await left;

        run.LifecycleState.ShouldBe(RunLifecycleState.Paused);
        run.Trials.Select(trial => trial.Run.LifecycleState).ShouldBe([RunLifecycleState.Paused, RunLifecycleState.Ready]);
    }

    // The canceled stream disposes the paused trial on the thread that enumerates it.
    [Fact]
    public async Task Stream_DisposesAPausedTrialOnAThreadWhoseContextCannotRunContinuations()
    {
        using var cancellation = new CancellationTokenSource();
        var disposals = 0;
        var algorithm = new DisposalTrackingAlgorithm(async () =>
        {
            await Task.Yield();
            disposals++;
        }, _ => ValueTask.FromResult(true));
        var run = ExperimentTestSupport.CreateRun(algorithm.Repeat(1), cancellationToken: cancellation.Token);

        await RunOnBlockedContext(() =>
        {
            foreach (var (trial, _) in run.Stream())
            {
                run.RequestPause();
                SpinWait.SpinUntil(() => trial.Run.LifecycleState == RunLifecycleState.Paused, Limit).ShouldBeTrue();
                cancellation.Cancel();
                break;
            }

            return true;
        });

        disposals.ShouldBe(1);
        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
    }

    private static Task<T> RunOnBlockedContext<T>(Func<T> action)
    {
        var result = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new BlockedContext());
            try
            {
                result.SetResult(action());
            }
            catch (Exception exception)
            {
                result.SetException(exception);
            }
        })
        { IsBackground = true };
        thread.Start();
        return result.Task.WaitAsync(Limit, TestContext.Current.CancellationToken);
    }

    private sealed class BlockedContext : SynchronizationContext
    {
        public override void Post(SendOrPostCallback d, object? state)
        {
            // The thread is blocked, so the callback never runs.
        }

        public override SynchronizationContext CreateCopy() => this;
    }
}
