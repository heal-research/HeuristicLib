using System.Runtime.ExceptionServices;
using HEAL.HeuristicLib.Tests.Experiments.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Runs;

public class AlgorithmRunTests
{
    [Fact]
    public async Task Stream_ResolvesOnceBeforeEnumerationAndKeepsTheExecutorsOnResume()
    {
        var evaluator = new CountingResolutionEvaluator();
        var resolutions = 0;
        var algorithm = new CountingExecutionAlgorithm(1, new ResolutionProbe(evaluator, () => resolutions++));
        var run = algorithm.CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);
        var cancellationToken = TestContext.Current.CancellationToken;

        algorithm.ExecutionCount.ShouldBe(0);
        resolutions.ShouldBe(0);
        var stream = run.Stream();

        run.LifecycleState.ShouldBe(RunLifecycleState.Ready);
        algorithm.ExecutionCount.ShouldBe(1);
        evaluator.ExecutionCount.ShouldBe(1);
        resolutions.ShouldBe(1);
        await using (var enumerator = stream.GetAsyncEnumerator(cancellationToken))
            (await enumerator.MoveNextAsync()).ShouldBeTrue();

        run.LifecycleState.ShouldBe(RunLifecycleState.Paused);
        _ = await run.Stream().ToListAsync(cancellationToken);

        run.LifecycleState.ShouldBe(RunLifecycleState.Completed);
        algorithm.ExecutionCount.ShouldBe(1);
        evaluator.ExecutionCount.ShouldBe(1);
        resolutions.ShouldBe(1);
    }

    [Fact]
    public async Task CancelingTheRunsToken_EndsTheRun()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var run = new SequenceAlgorithm().CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: cancellation.Token);

        await using (var enumerator = run.Stream().GetAsyncEnumerator(TestContext.Current.CancellationToken))
        {
            (await enumerator.MoveNextAsync()).ShouldBeTrue();
            StateValue(enumerator.Current).ShouldBe(1);
            await cancellation.CancelAsync();
            var thrown = await Should.ThrowAsync<OperationCanceledException>(async () => await enumerator.MoveNextAsync());
            thrown.CancellationToken.ShouldBe(cancellation.Token);
        }

        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
        Should.Throw<InvalidOperationException>(() => run.Stream());
        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
    }

    // The enumeration's token never reaches the operators, so it only ends this stream.
    [Fact]
    public async Task CancelingTheEnumerationsToken_EndsTheStreamAndPausesTheRun()
    {
        var run = new SequenceAlgorithm().CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

        await using (var enumerator = run.Stream().GetAsyncEnumerator(cancellation.Token))
        {
            (await enumerator.MoveNextAsync()).ShouldBeTrue();
            await cancellation.CancelAsync();
            var thrown = await Should.ThrowAsync<OperationCanceledException>(async () => await enumerator.MoveNextAsync());
            thrown.CancellationToken.ShouldBe(cancellation.Token);
        }

        run.LifecycleState.ShouldBe(RunLifecycleState.Paused);
        (await run.Stream().ToListAsync(TestContext.Current.CancellationToken)).Select(StateValue).ShouldBe([2, 3]);
        run.LifecycleState.ShouldBe(RunLifecycleState.Completed);
    }

    [Fact]
    public async Task RequestPause_EndsTheStreamAfterTheNextStateAndANewStreamResumes()
    {
        var run = new SequenceAlgorithm().CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);
        var values = new List<int>();

        await foreach (var state in run.Stream())
        {
            values.Add(StateValue(state));
            run.RequestPause();
        }

        values.ShouldBe([1]);
        run.LifecycleState.ShouldBe(RunLifecycleState.Paused);
        (await run.Stream().ToListAsync(TestContext.Current.CancellationToken)).Select(StateValue).ShouldBe([2, 3]);
        run.LifecycleState.ShouldBe(RunLifecycleState.Completed);
    }

    // The request arrives while the second state is produced, so that iteration finishes and its state is returned.
    [Fact]
    public void RequestPause_LetsCompleteReturnTheStateOfTheIterationInProgress()
    {
        AlgorithmRun? running = null;
        var algorithm = new SequenceAlgorithm(Producing: value =>
        {
            if (value == 2)
                running!.RequestPause();
        });
        var run = algorithm.CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);
        running = run;

        StateValue(run.Complete()).ShouldBe(2);
        run.LifecycleState.ShouldBe(RunLifecycleState.Paused);

        StateValue(run.Complete()).ShouldBe(3);
        run.LifecycleState.ShouldBe(RunLifecycleState.Completed);
    }

    // A request kept from Ready would end the first stream after one state, and one kept from Paused would pause the run
    // again after its last state.
    [Fact]
    public async Task RequestPause_WithoutAnActiveStream_HasNoEffect()
    {
        var run = new SequenceAlgorithm().CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);

        run.RequestPause();
        await using (var enumerator = run.Stream().GetAsyncEnumerator(TestContext.Current.CancellationToken))
        {
            (await enumerator.MoveNextAsync()).ShouldBeTrue();
            (await enumerator.MoveNextAsync()).ShouldBeTrue();
        }
        run.RequestPause();

        run.LifecycleState.ShouldBe(RunLifecycleState.Paused);
        StateValue(await run.CompleteAsync()).ShouldBe(3);
        run.LifecycleState.ShouldBe(RunLifecycleState.Completed);
    }

    [Fact]
    public async Task RequestPause_FromAnotherThread_EndsTheStreamAfterTheIterationInProgress()
    {
        using var producing = new SemaphoreSlim(0);
        using var proceed = new SemaphoreSlim(0);
        var algorithm = new SequenceAlgorithm(Producing: value =>
        {
            if (value == 2)
            {
                producing.Release();
                proceed.Wait(TestContext.Current.CancellationToken);
            }
        });
        var run = algorithm.CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);

        var completion = Task.Run(() => run.CompleteAsync(), TestContext.Current.CancellationToken);
        await producing.WaitAsync(TestContext.Current.CancellationToken);
        run.RequestPause();
        proceed.Release();

        StateValue(await completion).ShouldBe(2);
        run.LifecycleState.ShouldBe(RunLifecycleState.Paused);
    }

    // The algorithm ends only when it is asked for the state after its last one, so this pause leaves nothing to compute.
    [Fact]
    public void RequestPause_DuringTheLastIteration_LetsCompleteReturnTheLastStateAgain()
    {
        AlgorithmRun? running = null;
        var algorithm = new SequenceAlgorithm(Producing: value =>
        {
            if (value == 3)
                running!.RequestPause();
        });
        var run = algorithm.CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);
        running = run;

        StateValue(run.Complete()).ShouldBe(3);
        run.LifecycleState.ShouldBe(RunLifecycleState.Paused);

        StateValue(run.Complete()).ShouldBe(3);
        run.LifecycleState.ShouldBe(RunLifecycleState.Completed);
    }

    [Fact]
    public async Task CompleteAsync_OnACompletedRun_ReturnsItsLastState()
    {
        var run = new SequenceAlgorithm().CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);

        StateValue(await run.CompleteAsync()).ShouldBe(3);

        StateValue(await run.CompleteAsync()).ShouldBe(3);
        run.LifecycleState.ShouldBe(RunLifecycleState.Completed);
    }

    // The context never runs posted work, as a blocked UI thread cannot. A continuation posted between iterations would
    // therefore keep Complete waiting forever.
    [Fact]
    public void Complete_OnASingleThreadedSynchronizationContext_Returns()
    {
        var context = new BlockedSynchronizationContext();
        var run = new IterationCountAlgorithm(Iterations: 3).CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);
        PopulationState<int>? finalState = null;
        var thread = new Thread(() =>
        {
            SynchronizationContext.SetSynchronizationContext(context);
            finalState = run.Complete();
        })
        { IsBackground = true };

        thread.Start();

        thread.Join(TimeSpan.FromSeconds(10)).ShouldBeTrue("Complete did not return.");
        StateValue(finalState.ShouldNotBeNull()).ShouldBe(3);
        context.PostCount.ShouldBe(0);
    }

    [Fact]
    public void Complete_WithoutAnyState_Throws()
    {
        var run = new SequenceAlgorithm(Count: 0).CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);

        Should.Throw<InvalidOperationException>(() => run.Complete());
        run.LifecycleState.ShouldBe(RunLifecycleState.Completed);
    }

    // The strongest request decides: the run's token, then the enumeration's token, then a pause request.
    [Fact]
    public void CancelingTheRunsTokenWithAPauseRequested_CancelsTheRun()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        AlgorithmRun? running = null;
        var algorithm = new SequenceAlgorithm(Producing: value =>
        {
            if (value == 2)
            {
                running!.RequestPause();
                cancellation.Cancel();
            }
        });
        var run = algorithm.CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: cancellation.Token);
        running = run;

        var thrown = Should.Throw<OperationCanceledException>(() => run.Complete());

        thrown.CancellationToken.ShouldBe(cancellation.Token);
        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
    }

    [Fact]
    public async Task CancelingTheEnumerationsTokenWithAPauseRequested_ThrowsAndPausesTheRun()
    {
        var run = new SequenceAlgorithm().CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

        await using (var enumerator = run.Stream().GetAsyncEnumerator(cancellation.Token))
        {
            (await enumerator.MoveNextAsync()).ShouldBeTrue();
            run.RequestPause();
            await cancellation.CancelAsync();
            var thrown = await Should.ThrowAsync<OperationCanceledException>(async () => await enumerator.MoveNextAsync());
            thrown.CancellationToken.ShouldBe(cancellation.Token);
        }

        run.LifecycleState.ShouldBe(RunLifecycleState.Paused);
    }

    [Fact]
    public async Task CancelingTheEnumerationsTokenBeforeTheFirstState_KeepsTheInitialStateForTheNextStream()
    {
        var run = new SteppingAlgorithm(1).CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);
        var canceled = new CancellationToken(canceled: true);

        await using (var enumerator = run.Stream(ExperimentTestSupport.CreateState(40)).GetAsyncEnumerator(canceled))
            await Should.ThrowAsync<OperationCanceledException>(async () => await enumerator.MoveNextAsync());

        run.LifecycleState.ShouldBe(RunLifecycleState.Paused);
        MetaAlgorithmTestHelpers.StateCandidate(await run.CompleteAsync()).ShouldBe(41);
    }

    [Fact]
    public async Task CancelingBothTokens_ThrowsTheRunsTokenAndCancelsTheRun()
    {
        using var runCancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var enumerationCancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var run = new SequenceAlgorithm().CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: runCancellation.Token);

        await using (var enumerator = run.Stream().GetAsyncEnumerator(enumerationCancellation.Token))
        {
            (await enumerator.MoveNextAsync()).ShouldBeTrue();
            await enumerationCancellation.CancelAsync();
            await runCancellation.CancelAsync();
            var thrown = await Should.ThrowAsync<OperationCanceledException>(async () => await enumerator.MoveNextAsync());
            thrown.CancellationToken.ShouldBe(runCancellation.Token);
        }

        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
    }

    // The run's token is canceled at the moment the enumeration's cancellation is thrown, which is too late for this stream.
    [Fact]
    public async Task CancelingTheRunsTokenWhileTheEnumerationsTokenEndsTheStream_LeavesTheRunPaused()
    {
        using var runCancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var enumerationCancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var run = new SequenceAlgorithm().CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: runCancellation.Token);
        // Read before subscribing: the handler also sees other tests' exceptions, even after this test has ended.
        var enumerationToken = enumerationCancellation.Token;

        AppDomain.CurrentDomain.FirstChanceException += CancelTheRun;
        try
        {
            await using var enumerator = run.Stream().GetAsyncEnumerator(enumerationToken);
            (await enumerator.MoveNextAsync()).ShouldBeTrue();
            await enumerationCancellation.CancelAsync();
            var thrown = await Should.ThrowAsync<OperationCanceledException>(async () => await enumerator.MoveNextAsync());
            thrown.CancellationToken.ShouldBe(enumerationToken);
        }
        finally
        {
            AppDomain.CurrentDomain.FirstChanceException -= CancelTheRun;
        }

        runCancellation.IsCancellationRequested.ShouldBeTrue();
        run.LifecycleState.ShouldBe(RunLifecycleState.Paused);

        void CancelTheRun(object? sender, FirstChanceExceptionEventArgs thrown)
        {
            if (thrown.Exception is OperationCanceledException canceled && canceled.CancellationToken == enumerationToken)
                runCancellation.Cancel();
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AlgorithmFailure_IsTerminal(bool failDuringSetup)
    {
        var algorithm = new ProbeAlgorithm(1, FailDuringSetup: failDuringSetup, FailDuringExecution: !failDuringSetup);
        var run = algorithm.CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);
        var cancellationToken = TestContext.Current.CancellationToken;

        await Should.ThrowAsync<InvalidOperationException>(async () =>
            _ = await run.Stream().ToListAsync(cancellationToken));

        run.LifecycleState.ShouldBe(RunLifecycleState.Failed);
        Should.Throw<InvalidOperationException>(() => run.Stream());
        run.LifecycleState.ShouldBe(RunLifecycleState.Failed);
    }

    // Only a cancellation exception while the token is canceled cancels the run.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ResolutionFailure_IsTerminal(bool throwsCancellation)
    {
        Exception failure = throwsCancellation ? new OperationCanceledException() : new InvalidOperationException();
        var run = new FailingResolution(new SequenceAlgorithm(), failure).CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);

        var thrown = Record.Exception(() => run.Stream());

        thrown.ShouldBeSameAs(failure);
        run.LifecycleState.ShouldBe(RunLifecycleState.Failed);
        run.Failure.ShouldBeSameAs(failure);
        Should.Throw<InvalidOperationException>(() => run.Stream());
        run.LifecycleState.ShouldBe(RunLifecycleState.Failed);
    }

    [Fact]
    public void CanceledResolution_CancelsTheRunWithItsToken()
    {
        var failure = new OperationCanceledException();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var run = new FailingResolution(new SequenceAlgorithm(), failure).CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: cancellation.Token);

        var thrown = Should.Throw<OperationCanceledException>(() => run.Stream());

        thrown.CancellationToken.ShouldBe(cancellation.Token);
        thrown.InnerException.ShouldBeSameAs(failure);
        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
        run.Failure.ShouldBeNull();
        Should.Throw<InvalidOperationException>(() => run.Stream());
    }

    [Fact]
    public void CompletedRun_ReturnsAnEmptyStream()
    {
        var problem = MetaAlgorithmTestHelpers.CreateIntegerProblem();
        var run = new AdditiveStepAlgorithm(1).CreateRun(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);

        run.LifecycleState.ShouldBe(RunLifecycleState.Ready);
        _ = run.Complete();
        run.LifecycleState.ShouldBe(RunLifecycleState.Completed);

        run.Stream().ShouldBeEmpty();
    }

    [Fact]
    public async Task PausedRun_ContinuesTheSameExecution()
    {
        var problem = MetaAlgorithmTestHelpers.CreateIntegerProblem();
        var run = new SequenceAlgorithm().CreateRun(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);

        await using (var first = run.Stream().GetAsyncEnumerator(TestContext.Current.CancellationToken))
        {
            (await first.MoveNextAsync()).ShouldBeTrue();
            first.Current.Population.EvaluatedCandidates.Single().Candidate.ShouldBe(1);
        }

        run.LifecycleState.ShouldBe(RunLifecycleState.Paused);

        var remaining = await run.Stream().ToListAsync(TestContext.Current.CancellationToken);

        remaining.Select(StateValue).ShouldBe([2, 3]);
        run.LifecycleState.ShouldBe(RunLifecycleState.Completed);
    }

    [Fact]
    public async Task CompetingStream_IsRejectedWithoutFailingTheActiveExecution()
    {
        var run = new SequenceAlgorithm().CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var enumerator = run.Stream().GetAsyncEnumerator(cancellationToken);
        (await enumerator.MoveNextAsync()).ShouldBeTrue();
        var values = new List<int> { StateValue(enumerator.Current) };

        Should.Throw<InvalidOperationException>(() => run.Stream())
              .Message.ShouldContain("active execution stream");
        run.LifecycleState.ShouldBe(RunLifecycleState.Running);

        while (await enumerator.MoveNextAsync())
            values.Add(StateValue(enumerator.Current));

        values.ShouldBe([1, 2, 3]);
        run.LifecycleState.ShouldBe(RunLifecycleState.Completed);
    }

    // A stream reserves the run when it is first read.
    [Fact]
    public async Task OfTwoUnreadStreams_TheFirstOneReadRunsAndReadingTheOtherThrowsMeanwhile()
    {
        var run = new SequenceAlgorithm().CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);
        var cancellationToken = TestContext.Current.CancellationToken;
        var first = run.Stream();
        var second = run.Stream();
        await using var enumerator = second.GetAsyncEnumerator(cancellationToken);
        (await enumerator.MoveNextAsync()).ShouldBeTrue();
        var values = new List<int> { StateValue(enumerator.Current) };

        (await Should.ThrowAsync<InvalidOperationException>(async () => await first.ToListAsync(cancellationToken)))
            .Message.ShouldContain("active execution stream");
        run.LifecycleState.ShouldBe(RunLifecycleState.Running);

        while (await enumerator.MoveNextAsync())
            values.Add(StateValue(enumerator.Current));

        values.ShouldBe([1, 2, 3]);
        run.LifecycleState.ShouldBe(RunLifecycleState.Completed);
    }

    [Fact]
    public async Task AStreamThatIsNeverRead_LeavesTheRunAsItWas()
    {
        var run = new SequenceAlgorithm().CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);
        var cancellationToken = TestContext.Current.CancellationToken;

        _ = run.Stream();
        run.LifecycleState.ShouldBe(RunLifecycleState.Ready);
        await using (var states = run.Stream().GetAsyncEnumerator(cancellationToken))
            (await states.MoveNextAsync()).ShouldBeTrue();
        await run.Stream().GetAsyncEnumerator(cancellationToken).DisposeAsync();

        run.LifecycleState.ShouldBe(RunLifecycleState.Paused);
        (await run.Stream().ToListAsync(cancellationToken)).Select(StateValue).ShouldBe([2, 3]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task IteratorFailure_IsTerminalAndDisposesOnce(bool executorCanceled)
    {
        Exception failure = executorCanceled ? new OperationCanceledException() : new InvalidOperationException("Execution failed.");
        var disposalCount = 0;
        var algorithm = new DisposalTrackingAlgorithm(
            Dispose: () =>
            {
                disposalCount++;
                return ValueTask.FromException(new InvalidOperationException("Disposal failed."));
            },
            MoveAfterFirstYield: _ => ValueTask.FromException<bool>(failure));
        var run = algorithm.CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var enumerator = run.Stream().GetAsyncEnumerator(cancellationToken);
        (await enumerator.MoveNextAsync()).ShouldBeTrue();

        var thrown = await Record.ExceptionAsync(async () => _ = await enumerator.MoveNextAsync());

        thrown.ShouldBeSameAs(failure);
        run.LifecycleState.ShouldBe(RunLifecycleState.Failed);
        run.Failure.ShouldBeSameAs(failure);
        disposalCount.ShouldBe(1);
        Should.Throw<InvalidOperationException>(() => run.Stream());
        disposalCount.ShouldBe(1);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CompletionDisposalFailure_IsTerminalAndPreservesTheException(bool canceled)
    {
        Exception failure = canceled ? new OperationCanceledException() : new InvalidOperationException("Disposal failed.");
        var disposalCount = 0;
        var algorithm = new DisposalTrackingAlgorithm(() =>
        {
            disposalCount++;
            return ValueTask.FromException(failure);
        });
        var run = algorithm.CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var enumerator = run.Stream().GetAsyncEnumerator(cancellationToken);
        (await enumerator.MoveNextAsync()).ShouldBeTrue();
        StateValue(enumerator.Current).ShouldBe(1);

        var thrown = await Record.ExceptionAsync(async () => _ = await enumerator.MoveNextAsync());

        thrown.ShouldBeSameAs(failure);
        disposalCount.ShouldBe(1);
        run.LifecycleState.ShouldBe(RunLifecycleState.Failed);
        run.Failure.ShouldBeSameAs(failure);
        Should.Throw<InvalidOperationException>(() => run.Stream());
        disposalCount.ShouldBe(1);
        run.LifecycleState.ShouldBe(RunLifecycleState.Failed);
    }

    [Fact]
    public async Task CompletionDisposalCanceledByTheToken_CancelsTheRun()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var algorithm = new DisposalTrackingAlgorithm(() =>
        {
            cancellation.Cancel();
            return ValueTask.FromCanceled(cancellation.Token);
        });
        var run = algorithm.CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: cancellation.Token);

        await Should.ThrowAsync<OperationCanceledException>(() => run.CompleteAsync());

        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
    }

    // Throws the given failure when it is resolved, after its child resolved.
    private sealed record FailingResolution(IAlgorithm<int, PopulationState<int>> ChildAlgorithm, Exception Failure)
        : WrappingAlgorithm<int, PopulationState<int>>(ChildAlgorithm)
    {
        protected override IAlgorithmExecutor<PopulationState<int>> CreateExecutor<TSearchSpace, TProblem>(
            ResolutionScope<int, TSearchSpace, TProblem, PopulationState<int>> scope)
        {
            _ = scope.Resolve(ChildAlgorithm);
            throw Failure;
        }
    }

    // Reports each resolution of the evaluator it wraps and returns that evaluator's executor.
    private sealed record ResolutionProbe(IOperator<Evaluation, int> ChildOperator, Action Resolved) : WrappingOperator<Evaluation, int>(ChildOperator)
    {
        protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(ResolutionScope<int, TSearchSpace, TProblem, TSearchState> scope)
        {
            Resolved();
            return scope.Resolve(ChildOperator);
        }
    }

    private static int StateValue(PopulationState<int> state) =>
        state.Population.EvaluatedCandidates.Single().Candidate;

    // Counts posted work without running it.
    private sealed class BlockedSynchronizationContext : SynchronizationContext
    {
        private int postCount;

        public int PostCount => Volatile.Read(ref postCount);

        public override void Post(SendOrPostCallback d, object? state)
        {
            Interlocked.Increment(ref postCount);
        }
    }

    // Yields the number of each iteration through the shared iteration loop.
    private sealed record IterationCountAlgorithm(int Iterations) : IterativeAlgorithm<IterationCountAlgorithm, int, PopulationState<int>>
    {
        protected override IterativeAlgorithmExecutor<PopulationState<int>> CreateExecutor<TSearchSpace, TProblem>(
            ResolutionScope<int, TSearchSpace, TProblem, PopulationState<int>> scope) =>
            new Executor(scope.ResolveOptional(Interceptor), Iterations);

        private sealed class Executor(IInterceptionExecutor<PopulationState<int>>? interceptor, int iterations)
            : IterativeAlgorithmExecutor<PopulationState<int>>(interceptor)
        {
            protected override bool HasCompleted(int yieldedStateCount, PopulationState<int>? previousState) => yieldedStateCount == iterations;

            protected override PopulationState<int> ExecuteStep(PopulationState<int>? previousState, IRandomNumberGenerator random)
            {
                var value = previousState is null ? 1 : StateValue(previousState) + 1;
                return Population.From([value.ToEvaluated(value)]).ToPopulationState();
            }
        }
    }

    // Yields the states 1, 2 and 3, reporting each value while its state is produced.
    private sealed record SequenceAlgorithm(Action<int>? Producing = null, int Count = 3)
        : Algorithm<SequenceAlgorithm, int, DummySearchSpace<int>, IProblem<int, DummySearchSpace<int>>, PopulationState<int>>
    {
        protected override IAlgorithmExecutor<PopulationState<int>> CreateExecutor(
            ResolutionScope<int, DummySearchSpace<int>, IProblem<int, DummySearchSpace<int>>, PopulationState<int>> scope) =>
            new Executor(Producing, Count);

        private sealed class Executor(Action<int>? producing, int count)
            : AlgorithmExecutor<PopulationState<int>>
        {

            public override async IAsyncEnumerable<PopulationState<int>> RunStreamingAsync(
                IRandomNumberGenerator random, PopulationState<int>? initialState = null, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
            {
                foreach (var value in Enumerable.Range(1, count))
                {
                    ct.ThrowIfCancellationRequested();
                    producing?.Invoke(value);
                    yield return Population.From([value.ToEvaluated(value)]).ToPopulationState();
                    await Task.Yield();
                }
            }
        }
    }
}
