using HEAL.HeuristicLib.Experiments;
using HEAL.HeuristicLib.Tests.Experiments.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Runs;

// What a run tells a caller who did not read its stream.
public class RunOutcomeTests
{
    [Fact]
    public async Task LastState_IsTheNewestStateOfTheStreamAlsoAfterAPauseAndTheEnd()
    {
        var run = new SteppingAlgorithm(3).CreateRun(
            MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42),
            cancellationToken: TestContext.Current.CancellationToken);
        run.LastState.ShouldBeNull();

        await foreach (var state in run.Stream())
        {
            run.LastState.ShouldBeSameAs(state);
            if (MetaAlgorithmTestHelpers.StateCandidate(state) == 2)
                break;
        }

        run.LifecycleState.ShouldBe(RunLifecycleState.Paused);
        MetaAlgorithmTestHelpers.StateCandidate(run.LastState.ShouldNotBeNull()).ShouldBe(2);
        run.Failure.ShouldBeNull();

        await run.CompleteAsync();

        run.LifecycleState.ShouldBe(RunLifecycleState.Completed);
        MetaAlgorithmTestHelpers.StateCandidate(run.LastState.ShouldNotBeNull()).ShouldBe(3);
        run.Failure.ShouldBeNull();
    }

    [Fact]
    public async Task ACanceledRun_KeepsItsLastStateAndHasNoFailure()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var algorithm = new SteppingAlgorithm(3, _ => cancellation.CancelAsync());
        var run = algorithm.CreateRun(
            MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: cancellation.Token);

        await Should.ThrowAsync<OperationCanceledException>(() => run.CompleteAsync());

        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
        MetaAlgorithmTestHelpers.StateCandidate(run.LastState.ShouldNotBeNull()).ShouldBe(1);
        run.Failure.ShouldBeNull();
    }

    [Fact]
    public async Task AFailedRun_KeepsItsLastStateAndTheExceptionOfItsReader()
    {
        var failure = new InvalidDataException("Bad data.");
        var algorithm = new SteppingAlgorithm(3, _ => throw failure);
        var run = algorithm.CreateRun(
            MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42),
            cancellationToken: TestContext.Current.CancellationToken);

        var thrown = await Record.ExceptionAsync(() => run.CompleteAsync());

        thrown.ShouldBeSameAs(failure);
        run.LifecycleState.ShouldBe(RunLifecycleState.Failed);
        run.Failure.ShouldBeSameAs(failure);
        MetaAlgorithmTestHelpers.StateCandidate(run.LastState.ShouldNotBeNull()).ShouldBe(1);
    }

    [Fact]
    public async Task ACanceledExperiment_StillShowsWhyAnEarlierTrialFailed()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var failure = new InvalidDataException("Bad data.");
        var trials = 0;
        var algorithm = new SteppingAlgorithm(3, _ => ++trials == 1 ? throw failure : cancellation.CancelAsync());
        var run = algorithm.Repeat(2).CreateRun(
            MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: cancellation.Token);

        await Should.ThrowAsync<OperationCanceledException>(() => run.CompleteAsync());

        run.Trials.Select(trial => trial.Run.Failure).ShouldBe([failure, null]);
        run.Trials.Select(trial => MetaAlgorithmTestHelpers.StateCandidate(trial.Run.LastState.ShouldNotBeNull())).ShouldBe([1, 1]);
    }
}
