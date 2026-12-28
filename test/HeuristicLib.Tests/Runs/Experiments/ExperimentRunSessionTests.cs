using HEAL.HeuristicLib.Experiments;
using HEAL.HeuristicLib.Tests.Experiments.TestSupport;
using HEAL.HeuristicLib.Tests.Runs;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;
using static HEAL.HeuristicLib.Tests.Runs.RunSessionTestSupport;
using SteppingExperimentRun = HEAL.HeuristicLib.Experiments.ExperimentRun<
    int, HEAL.HeuristicLib.Tests.TestSupport.Mocks.DummySearchSpace<int>,
    HEAL.HeuristicLib.IProblem<int, HEAL.HeuristicLib.Tests.TestSupport.Mocks.DummySearchSpace<int>>,
    HEAL.HeuristicLib.PopulationState<int>, HEAL.HeuristicLib.Tests.Experiments.TestSupport.SteppingAlgorithm>;

namespace HEAL.HeuristicLib.Tests.Experiments;

public class ExperimentRunSessionTests
{
    [Fact]
    public async Task CancelingWithActiveTrials_KeepsTheResultsOfEveryTrial()
    {
        var gate = new StepGate();
        var session = CreateSession(new SteppingAlgorithm(5, gate.BeforeStep), repetitions: 3, maxDegreeOfParallelism: 2);
        session.Start().ShouldBeTrue();
        // Would never get past the first trial if the setting were lost. The third trial never starts.
        await gate.WaitUntilHoldingAsync(2, TestContext.Current.CancellationToken);

        session.Cancel().ShouldBeTrue();

        (await session.WaitForEndAsync()).ShouldBe(new RunStatus(RunLifecycleState.Canceled, CancelRequested: true));
        Trials(session).ShouldBe([(RunLifecycleState.Canceled, 1), (RunLifecycleState.Canceled, 1), (RunLifecycleState.Ready, 0)]);
    }

    [Fact]
    public async Task APausedExperiment_ContinuesItsTrials()
    {
        var gate = new StepGate();
        var iterations = 0;
        var algorithm = new SteppingAlgorithm(3, gate.BeforeStep, () => Interlocked.Increment(ref iterations));
        var session = CreateSession(algorithm, repetitions: 3, maxDegreeOfParallelism: 2);
        session.Start();
        await gate.WaitUntilHoldingAsync(2, TestContext.Current.CancellationToken);

        session.RequestPause().ShouldBeTrue();
        gate.Release(2);
        (await session.WaitForPauseAsync()).ShouldBe(new RunStatus(RunLifecycleState.Paused));
        Trials(session).ShouldBe([(RunLifecycleState.Paused, 2), (RunLifecycleState.Paused, 2), (RunLifecycleState.Ready, 0)]);

        gate.Open();
        session.Start().ShouldBeTrue();
        (await session.WaitForEndAsync()).ShouldBe(new RunStatus(RunLifecycleState.Completed));
        Trials(session).ShouldAllBe(trial => trial.State == RunLifecycleState.Completed && trial.Step == 3);
        iterations.ShouldBe(9);
    }

    [Fact]
    public async Task EveryNewStateOfATrial_ReachesAWaitingObserver()
    {
        var gate = new StepGate();
        var session = CreateSession(new SteppingAlgorithm(4, gate.BeforeStep), repetitions: 1);
        session.Start();
        await session.WaitUntilAsync(_ => Trials(session).Single().Step == 1);
        await gate.WaitUntilHoldingAsync(1, TestContext.Current.CancellationToken);

        for (var step = 2; step <= 3; step++)
        {
            var reached = session.WaitUntilAsync(_ => Trials(session).Single().Step == step);
            gate.Release(1);
            await reached;
        }

        session.Status.ShouldBe(new RunStatus(RunLifecycleState.Running));
        gate.Open();
        await session.WaitForEndAsync();
    }

    // The trial computes on without waiting for the session, so a request that waits for the next state comes too late.
    [Fact]
    public async Task APauseDuringAnIteration_StopsTheTrialAfterIt()
    {
        for (var repetition = 0; repetition < 50; repetition++)
        {
            RunSession? pausing = null;
            var iterations = 0;
            var session = CreateSession(new SteppingAlgorithm(int.MaxValue, BeforeState: () =>
            {
                if (++iterations == 5)
                    pausing!.RequestPause();
            }), repetitions: 1);
            pausing = session;
            session.Start();

            (await session.WaitForPauseAsync()).ShouldBe(new RunStatus(RunLifecycleState.Paused));

            Trials(session).ShouldBe([(RunLifecycleState.Paused, 5)]);
            session.Cancel();
            await session.WaitForEndAsync();
        }
    }

    [Fact]
    public async Task APauseRightAfterTheStart_IsNotLost()
    {
        for (var repetition = 0; repetition < 100; repetition++)
        {
            var session = CreateSession(new SteppingAlgorithm(int.MaxValue), repetitions: 4, maxDegreeOfParallelism: 2);
            session.Start();
            session.RequestPause();

            (await session.WaitForPauseAsync()).ShouldBe(new RunStatus(RunLifecycleState.Paused));

            session.Cancel();
            (await session.WaitForEndAsync()).State.ShouldBe(RunLifecycleState.Canceled);
        }
    }

    // The trial has yielded its last state and can no longer pause. The session often has states left to read then.
    [Fact]
    public async Task APauseThatComesTooLate_LeavesTheExperimentCompleted()
    {
        for (var repetition = 0; repetition < 100; repetition++)
        {
            RunSession? pausing = null;
            var session = CreateSession(new SteppingAlgorithm(5, AfterEnd: () => pausing!.RequestPause()), repetitions: 1);
            pausing = session;
            session.Start();

            var status = await session.WaitUntilAsync(static status => status.State != RunLifecycleState.Running);

            status.State.ShouldBe(RunLifecycleState.Completed);
        }
    }

    // The experiment checks its token before every state that the session reads, so it does not count as completed.
    [Fact]
    public async Task ACancellationThatComesTooLateForTheTrials_StillCancelsTheExperiment()
    {
        RunSession? canceling = null;
        var session = CreateSession(new SteppingAlgorithm(3, AfterEnd: () => canceling!.Cancel()), repetitions: 1);
        canceling = session;
        session.Start();

        (await session.WaitForEndAsync()).State.ShouldBe(RunLifecycleState.Canceled);

        Trials(session).ShouldBe([(RunLifecycleState.Completed, 3)]);
    }

    // A token linked to the one of the session cancels the trials only once the callbacks execute.
    [Fact]
    public async Task CancelingAPausedExperiment_ComputesNothingMoreAndEndsItsTrials()
    {
        for (var repetition = 0; repetition < 50; repetition++)
        {
            var iterations = 0;
            CancellationTokenSource? linked = null;
            var algorithm = new SteppingAlgorithm(int.MaxValue, BeforeState: () => Interlocked.Increment(ref iterations));
            var session = RunSession.Create(token =>
            {
                linked = CancellationTokenSource.CreateLinkedTokenSource(token);
                return CreateRun(algorithm, 2, linked.Token);
            }, maxDegreeOfParallelism: 2);
            using var disposal = linked;
            session.Start();
            await session.WaitUntilAsync(_ => Trials(session).All(static trial => trial.Step > 0));
            session.RequestPause();
            await session.WaitForPauseAsync();
            var before = Volatile.Read(ref iterations);

            await Task.Run(() =>
            {
                session.Cancel();
                Thread.SpinWait(2_000);
            }, TestContext.Current.CancellationToken);

            (await session.WaitForEndAsync()).State.ShouldBe(RunLifecycleState.Canceled);
            iterations.ShouldBe(before);
            Trials(session).ShouldAllBe(trial => trial.State == RunLifecycleState.Canceled);
        }
    }

    [Fact]
    public async Task CancelingAnExperimentThatNeverStarted_LeavesItsTrialsReady()
    {
        var session = CreateSession(new SteppingAlgorithm(3), repetitions: 2);

        session.Cancel();

        (await session.WaitForEndAsync()).State.ShouldBe(RunLifecycleState.Canceled);
        Trials(session).ShouldBe([(RunLifecycleState.Ready, 0), (RunLifecycleState.Ready, 0)]);
    }

    [Fact]
    public async Task CancelingAnExperimentCreatedWithoutTheToken_StartsNoFurtherIteration()
    {
        var gate = new StepGate();
        var session = RunSession.Create(_ =>
            CreateRun(new SteppingAlgorithm(int.MaxValue, gate.BeforeStep), 2, TestContext.Current.CancellationToken));
        session.Start();
        await gate.WaitUntilHoldingAsync(1, TestContext.Current.CancellationToken);

        session.Cancel();
        gate.Open();

        (await session.WaitForEndAsync()).ShouldBe(new RunStatus(RunLifecycleState.Canceled, CancelRequested: true));
        Trials(session).Select(trial => trial.Step).ShouldBe([2, 0]);
    }

    [Fact]
    public async Task AFailedTrial_FailsTheExperimentAndLeavesTheOthersTheirResults()
    {
        var failure = new InvalidDataException("Bad data.");
        var held = 0;
        var session = CreateSession(new SteppingAlgorithm(2, _ => ++held == 1 ? throw failure : Task.CompletedTask), repetitions: 2);
        session.Start();

        var status = await session.WaitForEndAsync();

        status.State.ShouldBe(RunLifecycleState.Failed);
        status.Failure.ShouldBeOfType<AggregateException>().InnerExceptions.ShouldHaveSingleItem()
            .ShouldBeOfType<ExperimentTrialException>().InnerException.ShouldBeSameAs(failure);
        Trials(session).ShouldBe([(RunLifecycleState.Failed, 1), (RunLifecycleState.Completed, 2)]);
    }

    // The stream of an experiment yields only states. The trial itself shows its failure at once.
    [Fact]
    public async Task TheFailureOfATrial_ReachesObserversWithTheNextChange()
    {
        var gate = new StepGate();
        var held = 0;
        var algorithm = new SteppingAlgorithm(2, token => ++held == 1
            ? throw new InvalidDataException("Bad data.")
            : gate.BeforeStep(token));
        var session = CreateSession(algorithm, repetitions: 2);
        session.Start();
        await gate.WaitUntilHoldingAsync(1, TestContext.Current.CancellationToken);

        session.Status.ShouldBe(new RunStatus(RunLifecycleState.Running));
        var reached = session.WaitUntilAsync(_ => Trials(session) is [(RunLifecycleState.Failed, 1), (_, 2)]);

        gate.Open();
        await reached;
        (await session.WaitForEndAsync()).State.ShouldBe(RunLifecycleState.Failed);
    }

    [Fact]
    public async Task EveryTrial_StartsFromTheInitialStateAlsoAfterAPause()
    {
        var gate = new StepGate();
        var session = RunSession.Create(token =>
            CreateRun(new SteppingAlgorithm(2, gate.BeforeStep), 3, token), initialState: ExperimentTestSupport.CreateState(10));
        session.Start();
        await gate.WaitUntilHoldingAsync(1, TestContext.Current.CancellationToken);
        session.RequestPause();
        gate.Open();
        await session.WaitForPauseAsync();

        session.Start();

        (await session.WaitForEndAsync()).State.ShouldBe(RunLifecycleState.Completed);

        Trials(session).Select(trial => trial.Step).ShouldBe([12, 12, 12]);
    }

    // maxDegreeOfParallelism: -1 or a positive number. The run would report another value only once the session reads it.
    [Theory]
    [InlineData(-2)]
    [InlineData(0)]
    public void AnInvalidDegreeOfParallelism_ThrowsWhereTheSessionIsCreated(int maxDegreeOfParallelism)
    {
        Should.Throw<ArgumentOutOfRangeException>(() => CreateSession(new SteppingAlgorithm(1), 1, maxDegreeOfParallelism))
            .ParamName.ShouldBe("maxDegreeOfParallelism");
    }

    private static RunSession<SteppingExperimentRun> CreateSession(
        SteppingAlgorithm algorithm, int repetitions, int maxDegreeOfParallelism = 1)
    {
        return RunSession.Create(token => CreateRun(algorithm, repetitions, token), maxDegreeOfParallelism);
    }

    private static SteppingExperimentRun CreateRun(SteppingAlgorithm algorithm, int repetitions, CancellationToken cancellationToken)
    {
        return algorithm.Repeat(repetitions).CreateRun(
            MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: cancellationToken);
    }

    private static List<(RunLifecycleState State, int Step)> Trials(RunSession<SteppingExperimentRun> session)
    {
        return session.Run.Trials.Select(trial => (trial.Run.LifecycleState, Step(trial.Run.LastState))).ToList();
    }
}
