using HEAL.HeuristicLib.Inspection;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.SearchSpaces;
using HEAL.HeuristicLib.Tests.Experiments.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.ExecutionInfrastructure;

public class AlgorithmRunTests
{
    [Fact]
    public async Task Stream_ResolvesOnceBeforeEnumerationAndKeepsTheExecutorsOnResume()
    {
        var evaluator = new CountingResolutionEvaluator();
        var resolutions = 0;
        var algorithm = new CountingExecutionAlgorithm(1, new ResolutionProbe(evaluator, () => resolutions++));
        var run = algorithm.CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42));
        var cancellationToken = TestContext.Current.CancellationToken;

        algorithm.ExecutionCount.ShouldBe(0);
        resolutions.ShouldBe(0);
        var stream = run.Stream(cancellationToken: cancellationToken);

        run.LifecycleState.ShouldBe(RunLifecycleState.Ready);
        algorithm.ExecutionCount.ShouldBe(1);
        evaluator.ExecutionCount.ShouldBe(1);
        resolutions.ShouldBe(1);
        await using (var enumerator = stream.GetAsyncEnumerator(cancellationToken))
            (await enumerator.MoveNextAsync()).ShouldBeTrue();

        run.LifecycleState.ShouldBe(RunLifecycleState.Paused);
        _ = await run.Stream(cancellationToken: cancellationToken).ToListAsync(cancellationToken);

        run.LifecycleState.ShouldBe(RunLifecycleState.Completed);
        algorithm.ExecutionCount.ShouldBe(1);
        evaluator.ExecutionCount.ShouldBe(1);
        resolutions.ShouldBe(1);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Cancellation_EndsTheRun(bool cancelStreamToken)
    {
        var run = new SequenceAlgorithm().CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42));
        var testToken = TestContext.Current.CancellationToken;
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(testToken);
        var stream = run.Stream(cancellationToken: cancelStreamToken ? cancellation.Token : testToken);

        await using (var enumerator = stream.GetAsyncEnumerator(cancelStreamToken ? testToken : cancellation.Token))
        {
            (await enumerator.MoveNextAsync()).ShouldBeTrue();
            StateValue(enumerator.Current).ShouldBe(1);
            await cancellation.CancelAsync();
            var thrown = await Should.ThrowAsync<OperationCanceledException>(async () => await enumerator.MoveNextAsync());
            thrown.CancellationToken.ShouldBe(cancellation.Token);
        }

        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
        Should.Throw<InvalidOperationException>(() => run.Stream(cancellationToken: testToken));
        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AlgorithmFailure_IsTerminal(bool failDuringSetup)
    {
        var algorithm = new ProbeAlgorithm(1, FailDuringSetup: failDuringSetup, FailDuringExecution: !failDuringSetup);
        var run = algorithm.CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42));
        var cancellationToken = TestContext.Current.CancellationToken;

        await Should.ThrowAsync<InvalidOperationException>(async () =>
            _ = await run.Stream(cancellationToken: cancellationToken).ToListAsync(cancellationToken));

        run.LifecycleState.ShouldBe(RunLifecycleState.Failed);
        Should.Throw<InvalidOperationException>(() => run.Stream(cancellationToken: cancellationToken));
        run.LifecycleState.ShouldBe(RunLifecycleState.Failed);
    }

    // Only a cancellation exception while the token is canceled cancels the run.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ResolutionFailure_IsTerminal(bool throwsCancellation)
    {
        Exception failure = throwsCancellation ? new OperationCanceledException() : new InvalidOperationException();
        var run = new FailingResolution(new SequenceAlgorithm(), failure).CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42));

        var thrown = Record.Exception(() => run.Stream(cancellationToken: new CancellationToken(canceled: !throwsCancellation)));

        thrown.ShouldBeSameAs(failure);
        run.LifecycleState.ShouldBe(RunLifecycleState.Failed);
        Should.Throw<InvalidOperationException>(() => run.Stream(cancellationToken: TestContext.Current.CancellationToken));
        run.LifecycleState.ShouldBe(RunLifecycleState.Failed);
    }

    [Fact]
    public void CanceledResolution_CancelsTheRunWithTheCallersToken()
    {
        var failure = new OperationCanceledException();
        var run = new FailingResolution(new SequenceAlgorithm(), failure).CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        var thrown = Should.Throw<OperationCanceledException>(() => run.Stream(cancellationToken: cancellation.Token));

        thrown.CancellationToken.ShouldBe(cancellation.Token);
        thrown.InnerException.ShouldBeSameAs(failure);
        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
        Should.Throw<InvalidOperationException>(() => run.Stream(cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public void CompletedRun_ReturnsAnEmptyStream()
    {
        var problem = MetaAlgorithmTestHelpers.CreateIntegerProblem();
        var run = new AdditiveStepAlgorithm(1).CreateRun(problem, RandomNumberGenerator.Create(42));

        run.LifecycleState.ShouldBe(RunLifecycleState.Ready);
        _ = run.Complete(cancellationToken: TestContext.Current.CancellationToken);
        run.LifecycleState.ShouldBe(RunLifecycleState.Completed);

        run.Stream(cancellationToken: TestContext.Current.CancellationToken).ShouldBeEmpty();
    }

    [Fact]
    public async Task PausedRun_ContinuesTheSameExecution()
    {
        var problem = MetaAlgorithmTestHelpers.CreateIntegerProblem();
        var run = new SequenceAlgorithm().CreateRun(problem, RandomNumberGenerator.Create(42));

        await using (var first = run.Stream().GetAsyncEnumerator())
        {
            (await first.MoveNextAsync()).ShouldBeTrue();
            first.Current.Population.EvaluatedCandidates.Single().Candidate.ShouldBe(1);
        }

        run.LifecycleState.ShouldBe(RunLifecycleState.Paused);

        var remaining = await run.Stream().ToListAsync();

        remaining.Select(StateValue).ShouldBe([2, 3]);
        run.LifecycleState.ShouldBe(RunLifecycleState.Completed);
    }

    [Fact]
    public async Task CompetingStream_IsRejectedWithoutFailingTheActiveExecution()
    {
        var run = new SequenceAlgorithm().CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42));
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var enumerator = run.Stream(cancellationToken: cancellationToken).GetAsyncEnumerator(cancellationToken);
        (await enumerator.MoveNextAsync()).ShouldBeTrue();
        var values = new List<int> { StateValue(enumerator.Current) };

        Should.Throw<InvalidOperationException>(() => run.Stream(cancellationToken: cancellationToken))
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
        var run = new SequenceAlgorithm().CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42));
        var cancellationToken = TestContext.Current.CancellationToken;
        var first = run.Stream(cancellationToken: cancellationToken);
        var second = run.Stream(cancellationToken: cancellationToken);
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
        var run = new SequenceAlgorithm().CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42));
        var cancellationToken = TestContext.Current.CancellationToken;

        _ = run.Stream(cancellationToken: cancellationToken);
        run.LifecycleState.ShouldBe(RunLifecycleState.Ready);
        await using (var states = run.Stream(cancellationToken: cancellationToken).GetAsyncEnumerator(cancellationToken))
            (await states.MoveNextAsync()).ShouldBeTrue();
        await run.Stream(cancellationToken: cancellationToken).GetAsyncEnumerator(cancellationToken).DisposeAsync();

        run.LifecycleState.ShouldBe(RunLifecycleState.Paused);
        (await run.Stream(cancellationToken: cancellationToken).ToListAsync(cancellationToken)).Select(StateValue).ShouldBe([2, 3]);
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
        var run = algorithm.CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42));
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var enumerator = run.Stream(cancellationToken: cancellationToken).GetAsyncEnumerator(cancellationToken);
        (await enumerator.MoveNextAsync()).ShouldBeTrue();

        var thrown = await Record.ExceptionAsync(async () => _ = await enumerator.MoveNextAsync());

        thrown.ShouldBeSameAs(failure);
        run.LifecycleState.ShouldBe(RunLifecycleState.Failed);
        disposalCount.ShouldBe(1);
        Should.Throw<InvalidOperationException>(() => run.Stream(cancellationToken: cancellationToken));
        await run.CancelAsync();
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
        var run = algorithm.CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42));
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var enumerator = run.Stream(cancellationToken: cancellationToken).GetAsyncEnumerator(cancellationToken);
        (await enumerator.MoveNextAsync()).ShouldBeTrue();
        StateValue(enumerator.Current).ShouldBe(1);

        var thrown = await Record.ExceptionAsync(async () => _ = await enumerator.MoveNextAsync());

        thrown.ShouldBeSameAs(failure);
        disposalCount.ShouldBe(1);
        run.LifecycleState.ShouldBe(RunLifecycleState.Failed);
        Should.Throw<InvalidOperationException>(() => run.Stream(cancellationToken: cancellationToken));
        await run.CancelAsync();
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
        var run = algorithm.CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42));

        await Should.ThrowAsync<OperationCanceledException>(() => run.CompleteAsync(cancellationToken: cancellation.Token));

        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CancelingAPausedRun_DisposesOnceAndRemainsCanceled(bool failDuringDisposal)
    {
        var failure = new InvalidOperationException("Disposal failed.");
        var disposalCount = 0;
        var algorithm = new DisposalTrackingAlgorithm(() =>
        {
            disposalCount++;
            return failDuringDisposal ? ValueTask.FromException(failure) : ValueTask.CompletedTask;
        });
        var run = algorithm.CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42));
        var cancellationToken = TestContext.Current.CancellationToken;
        await using (var enumerator = run.Stream(cancellationToken: cancellationToken).GetAsyncEnumerator(cancellationToken))
            (await enumerator.MoveNextAsync()).ShouldBeTrue();
        run.LifecycleState.ShouldBe(RunLifecycleState.Paused);
        disposalCount.ShouldBe(0);

        var thrown = await Record.ExceptionAsync(async () => await run.CancelAsync());

        if (failDuringDisposal)
            thrown.ShouldBeSameAs(failure);
        else
            thrown.ShouldBeNull();
        disposalCount.ShouldBe(1);
        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
        Should.Throw<InvalidOperationException>(() => run.Stream(cancellationToken: cancellationToken));
        await run.CancelAsync();
        disposalCount.ShouldBe(1);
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

    private sealed record SequenceAlgorithm
        : Algorithm<SequenceAlgorithm, int, DummySearchSpace<int>, IProblem<int, DummySearchSpace<int>>, PopulationState<int>>
    {
        protected override IAlgorithmExecutor<PopulationState<int>> CreateExecutor(
            ResolutionScope<int, DummySearchSpace<int>, IProblem<int, DummySearchSpace<int>>, PopulationState<int>> scope) =>
            new Executor();

        private sealed class Executor
            : AlgorithmExecutor<PopulationState<int>>
        {

            public override async IAsyncEnumerable<PopulationState<int>> RunStreamingAsync(
                IRandomNumberGenerator random, PopulationState<int>? initialState = null, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
            {
                foreach (var value in Enumerable.Range(1, 3))
                {
                    ct.ThrowIfCancellationRequested();
                    yield return Population.From([value.ToEvaluated(value)]).ToPopulationState();
                    await Task.Yield();
                }
            }
        }
    }
}
