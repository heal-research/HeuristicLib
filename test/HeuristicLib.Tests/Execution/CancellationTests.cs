using System.Runtime.CompilerServices;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Operators.Creators;
using HEAL.HeuristicLib.Operators.Crossovers;
using HEAL.HeuristicLib.Operators.Evaluators;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Operators.Refiners;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Problems.TestFunctions;
using HEAL.HeuristicLib.SearchSpaces;
using HEAL.HeuristicLib.Tests.Experiments.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.ExecutionInfrastructure;

public class CancellationTests
{
    [Fact]
    public async Task CancelingTheToken_EndsARunningEvaluation()
    {
        var problem = new WaitingProblem { WaitFromEvaluation = 1 };
        var run = CreateAlgorithm().CreateRun(problem, RandomNumberGenerator.Create(42));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

        var completion = RunOnItsOwnThread(() => run.Complete(cancellationToken: cancellation.Token));
        await problem.Waiting.WaitAsync(TestContext.Current.CancellationToken);
        await cancellation.CancelAsync();

        var thrown = await Should.ThrowAsync<OperationCanceledException>(() => completion);
        thrown.CancellationToken.ShouldBe(cancellation.Token);
        problem.Evaluations.ShouldBe(1);
        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
    }

    // Executors keep the run's token, so it has to follow the token of whichever stream is active.
    [Fact]
    public async Task AResumedRun_FollowsTheTokenOfItsNewStream()
    {
        var problem = new WaitingProblem { WaitFromEvaluation = 3 };
        var run = CreateAlgorithm().CreateRun(problem, RandomNumberGenerator.Create(42));
        using var first = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var second = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        await using (var states = run.Stream(cancellationToken: first.Token).GetAsyncEnumerator(TestContext.Current.CancellationToken))
            (await states.MoveNextAsync()).ShouldBeTrue();
        await first.CancelAsync();
        run.LifecycleState.ShouldBe(RunLifecycleState.Paused);

        var completion = RunOnItsOwnThread(() => run.Complete(cancellationToken: second.Token));
        await problem.Waiting.WaitAsync(TestContext.Current.CancellationToken);
        await second.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() => completion);
        problem.Evaluations.ShouldBe(3);
        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
    }

    [Fact]
    public async Task LeavingTheStreamAfterCancelingItsToken_CancelsTheRunInsteadOfPausingIt()
    {
        var run = CreateAlgorithm().CreateRun(new WaitingProblem { WaitFromEvaluation = 3 }, RandomNumberGenerator.Create(42));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

        await foreach (var _ in run.Stream(cancellationToken: cancellation.Token))
        {
            await cancellation.CancelAsync();
            break;
        }

        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
        Should.Throw<InvalidOperationException>(() => run.Stream(cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task LeavingTheStream_DoesNotWaitForACancellationCallbackThatWaitsForTheCleanup()
    {
        using var callbackStarted = new ManualResetEventSlim();
        using var cleanedUp = new ManualResetEventSlim();
        var cleanedUpDuringCallback = false;
        var algorithm = new CallbackAlgorithm(
            Canceled: () =>
            {
                callbackStarted.Set();
                cleanedUpDuringCallback = cleanedUp.Wait(TimeSpan.FromSeconds(10), CancellationToken.None);
            },
            CleanedUp: _ => cleanedUp.Set());
        var run = algorithm.CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        Task canceling;

        await using (var states = run.Stream(cancellationToken: cancellation.Token).GetAsyncEnumerator(TestContext.Current.CancellationToken))
        {
            (await states.MoveNextAsync()).ShouldBeTrue();
            canceling = RunOnItsOwnThread(cancellation.Cancel);
            callbackStarted.Wait(TestContext.Current.CancellationToken);
        }
        await canceling;

        cleanedUpDuringCallback.ShouldBeTrue();
        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
    }

    // Leaving right after the cancellation can come before the run has heard of it. The callback registered last runs
    // first, so it keeps the run from hearing of it until the consumer has left.
    [Fact]
    public async Task LeavingTheStreamAfterCancelingItsToken_CancelsTheTokenOfTheExecutors()
    {
        using var callbackStarted = new ManualResetEventSlim();
        using var left = new ManualResetEventSlim();
        var canceledBeforeCleanup = false;
        var algorithm = new CallbackAlgorithm(
            Canceled: static () => { },
            CleanedUp: executorToken => canceledBeforeCleanup = executorToken.IsCancellationRequested);
        var run = algorithm.CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        Task canceling;

        await using (var states = run.Stream(cancellationToken: cancellation.Token).GetAsyncEnumerator(TestContext.Current.CancellationToken))
        {
            (await states.MoveNextAsync()).ShouldBeTrue();
            cancellation.Token.Register(() =>
            {
                callbackStarted.Set();
                left.Wait(TimeSpan.FromSeconds(10), CancellationToken.None);
            });
            canceling = RunOnItsOwnThread(cancellation.Cancel);
            callbackStarted.Wait(TestContext.Current.CancellationToken);
        }
        left.Set();
        await canceling;

        canceledBeforeCleanup.ShouldBeTrue();
        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
    }

    // The callback registered last holds the canceling thread, so the run has not heard of the cancellation yet.
    [Fact]
    public async Task CancelingTheToken_EndsTheStreamBeforeTheRunHearsOfIt()
    {
        var problem = new WaitingProblem { WaitFromEvaluation = int.MaxValue };
        var run = CreateAlgorithm().CreateRun(problem, RandomNumberGenerator.Create(42));
        using var cancellation = new CancellationTokenSource();
        using var released = new ManualResetEventSlim();
        await using var states = run.Stream(cancellationToken: cancellation.Token).GetAsyncEnumerator(TestContext.Current.CancellationToken);
        (await states.MoveNextAsync()).ShouldBeTrue();
        var evaluations = problem.Evaluations;
        cancellation.Token.Register(() => released.Wait(TimeSpan.FromSeconds(10), CancellationToken.None));
        var canceling = RunOnItsOwnThread(cancellation.Cancel);
        OperationCanceledException thrown;

        try
        {
            SpinWait.SpinUntil(() => cancellation.IsCancellationRequested, TimeSpan.FromSeconds(10)).ShouldBeTrue();
            thrown = await Should.ThrowAsync<OperationCanceledException>(async () => await states.MoveNextAsync());
        }
        finally
        {
            released.Set();
            await canceling;
        }

        thrown.CancellationToken.ShouldBe(cancellation.Token);
        problem.Evaluations.ShouldBe(evaluations);
        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
    }

    // As above, but while the executors are built: the run's link to the token is gone before it could pass it on.
    [Fact]
    public async Task CancelingTheTokenDuringSetup_CancelsTheTokenOfTheExecutors()
    {
        using var cancellation = new CancellationTokenSource();
        using var released = new ManualResetEventSlim();
        var executorToken = CancellationToken.None;
        var canceling = Task.CompletedTask;
        var algorithm = new SetupAlgorithm(token =>
        {
            executorToken = token;
            cancellation.Token.Register(() => released.Wait(TimeSpan.FromSeconds(10), CancellationToken.None));
            canceling = RunOnItsOwnThread(cancellation.Cancel);
            SpinWait.SpinUntil(() => cancellation.IsCancellationRequested, TimeSpan.FromSeconds(10)).ShouldBeTrue();
        });
        var run = algorithm.CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42));

        try
        {
            Should.Throw<OperationCanceledException>(() => run.Stream(cancellationToken: cancellation.Token));
            executorToken.IsCancellationRequested.ShouldBeTrue();
        }
        finally
        {
            released.Set();
            await canceling;
        }

        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
    }

    // An operator's own cancellation, such as a timeout, is a failure. The caller canceling during its cleanup keeps it one.
    [Fact]
    public async Task CancelingTheTokenWhileAFailureIsCleanedUp_LeavesItAFailure()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var failure = new OperationCanceledException("The request timed out.");
        var algorithm = new DisposalTrackingAlgorithm(
            Dispose: () =>
            {
                cancellation.Cancel();
                return ValueTask.CompletedTask;
            },
            MoveAfterFirstYield: _ => ValueTask.FromException<bool>(failure));
        var run = algorithm.CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42));
        await using var states = run.Stream(cancellationToken: cancellation.Token).GetAsyncEnumerator(TestContext.Current.CancellationToken);
        (await states.MoveNextAsync()).ShouldBeTrue();

        var thrown = await Record.ExceptionAsync(async () => _ = await states.MoveNextAsync());

        thrown.ShouldBeSameAs(failure);
        run.LifecycleState.ShouldBe(RunLifecycleState.Failed);
    }

    [Fact]
    public void EveryScopeOfATree_HasTheTokenOfItsRoot()
    {
        using var cancellation = new CancellationTokenSource();
        var root = ResolutionScope.Create(cancellation.Token);

        root.CancellationToken.ShouldBe(cancellation.Token);
        root.CreateChildScope().CancellationToken.ShouldBe(cancellation.Token);
        ResolutionScope.Create().CancellationToken.ShouldBe(CancellationToken.None);
    }

    public static TheoryData<string, Func<Action, ResolutionScope<int, DummySearchSpace<int>, IProblem<int, DummySearchSpace<int>>>, object>> SingleCandidateOperators => new()
    {
        { "creator", (act, scope) => scope.Resolve(new ActingCreator(act)).Create(3, RandomNumberGenerator.Create(42)) },
        { "crossover", (act, scope) => scope.Resolve(new ActingCrossover(act)).Cross([Parents.From(1, 2), Parents.From(3, 4)], RandomNumberGenerator.Create(42)) },
        { "mutator", (act, scope) => scope.Resolve(new ActingMutator(act)).Mutate([1, 2, 3], RandomNumberGenerator.Create(42)) },
        { "mutator with search space", (act, scope) => scope.Resolve(new ActingSpaceMutator(act)).Mutate([1, 2, 3], RandomNumberGenerator.Create(42)) },
        { "mutator with problem", (act, scope) => scope.Resolve(new ActingProblemMutator(act)).Mutate([1, 2, 3], RandomNumberGenerator.Create(42)) },
        { "refiner", (act, scope) => scope.Resolve(new ActingRefiner(act)).Refine([1, 2, 3], RandomNumberGenerator.Create(42)) },
        { "evaluator", (act, scope) => scope.Resolve(new ActingEvaluator(act)).Evaluate([1, 2, 3], RandomNumberGenerator.Create(42)) }
    };

    [Theory]
    [MemberData(nameof(SingleCandidateOperators), DisableDiscoveryEnumeration = true)]
    public void SingleCandidateOperator_StopsBetweenCandidates(string role, Func<Action, ResolutionScope<int, DummySearchSpace<int>, IProblem<int, DummySearchSpace<int>>>, object> execute)
    {
        using var cancellation = new CancellationTokenSource();
        var scope = ResolutionScope.Create(cancellation.Token).For<int, DummySearchSpace<int>, IProblem<int, DummySearchSpace<int>>>(MetaAlgorithmTestHelpers.CreateIntegerProblem());
        var processed = 0;

        Should.Throw<OperationCanceledException>(() => execute(() =>
        {
            processed++;
            cancellation.Cancel();
        }, scope));

        processed.ShouldBe(1, role);
    }

    [Fact]
    public void GaussianMutator_StopsWhenItsRunIsCanceled()
    {
        var problem = new TestFunctionProblem(new SphereFunction(dimension: 2));
        var mutator = ResolutionScope.Create(new CancellationToken(canceled: true))
            .For<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem>(problem)
            .Resolve(new GaussianMutator(1.0, 0.1));

        Should.Throw<OperationCanceledException>(() => mutator.Mutate([new RealVector(0.5, 0.5)], RandomNumberGenerator.Create(42)));
    }

    // For work that blocks until the test continues. A blocked pool thread can hold that continuation back in its own
    // queue while other tests keep the pool busy.
    private static Task RunOnItsOwnThread(Action action) =>
        Task.Factory.StartNew(action, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);

    private static HillClimber<int> CreateAlgorithm() => new()
    {
        Creator = new ActingCreator(static () => { }),
        Mutator = new ActingMutator(static () => { }),
        Direction = LocalSearchDirection.FirstImprovement,
        BatchSize = 1,
        MaxNeighbors = 1
    };

    // Evaluates at once until the given evaluation, which waits until it is canceled.
    private sealed class WaitingProblem() : SingleSolutionProblem<WaitingProblem, int, DummySearchSpace<int>>(SingleObjective.Minimize, DummySearchSpace<int>.Instance)
    {
        private readonly TaskCompletionSource waiting = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public required int WaitFromEvaluation { get; init; }

        public int Evaluations { get; private set; }

        public Task Waiting => waiting.Task;

        public override ObjectiveVector Evaluate(int candidate, IRandomNumberGenerator random) => throw new InvalidOperationException("The run did not pass its token.");

        public override ObjectiveVector Evaluate(int candidate, IRandomNumberGenerator random, CancellationToken cancellationToken)
        {
            if (++Evaluations >= WaitFromEvaluation)
            {
                waiting.TrySetResult();
                cancellationToken.WaitHandle.WaitOne(TimeSpan.FromSeconds(30));
                cancellationToken.ThrowIfCancellationRequested();
            }

            // Every candidate improves on the one before, so the hill climber continues.
            return -Evaluations;
        }
    }

    // Yields one state and reports the cancellation of its token and the cleanup of its iterator.
    private sealed record CallbackAlgorithm(Action Canceled, Action<CancellationToken> CleanedUp) : Algorithm<CallbackAlgorithm, int, PopulationState<int>>
    {
        protected override IAlgorithmExecutor<PopulationState<int>> CreateExecutor<TSearchSpace, TProblem>(ResolutionScope<int, TSearchSpace, TProblem, PopulationState<int>> scope) =>
            new Executor(Canceled, CleanedUp);

        private sealed class Executor(Action canceled, Action<CancellationToken> cleanedUp) : AlgorithmExecutor<PopulationState<int>>
        {
            public override async IAsyncEnumerable<PopulationState<int>> RunStreamingAsync(IRandomNumberGenerator random, PopulationState<int>? initialState = null, [EnumeratorCancellation] CancellationToken ct = default)
            {
                await Task.CompletedTask;
                ct.Register(canceled);
                try
                {
                    yield return ExperimentTestSupport.CreateState(1);
                }
                finally
                {
                    cleanedUp(ct);
                }
            }
        }
    }

    // Hands the run's token to the given action while the executors are built.
    private sealed record SetupAlgorithm(Action<CancellationToken> SettingUp) : Algorithm<SetupAlgorithm, int, PopulationState<int>>
    {
        protected override IAlgorithmExecutor<PopulationState<int>> CreateExecutor<TSearchSpace, TProblem>(ResolutionScope<int, TSearchSpace, TProblem, PopulationState<int>> scope)
        {
            SettingUp(scope.CancellationToken);
            return scope.Resolve(new ProbeAlgorithm(1));
        }
    }

    private sealed record ActingCreator(Action Act) : SingleCandidateCreator<int>
    {
        public override int CreateCandidate(IRandomNumberGenerator random)
        {
            Act();
            return 0;
        }
    }

    private sealed record ActingCrossover(Action Act) : SingleCandidateCrossover<int>
    {
        public override int CrossParents(Parents<int> parents, IRandomNumberGenerator random)
        {
            Act();
            return parents.Parent1;
        }
    }

    private sealed record ActingMutator(Action Act) : SingleCandidateMutator<int>
    {
        public override int MutateCandidate(int parent, IRandomNumberGenerator random)
        {
            Act();
            return parent;
        }
    }

    private sealed record ActingSpaceMutator(Action Act) : SingleCandidateMutator<int, DummySearchSpace<int>>
    {
        public override int MutateCandidate(int parent, IRandomNumberGenerator random, DummySearchSpace<int> searchSpace)
        {
            Act();
            return parent;
        }
    }

    private sealed record ActingProblemMutator(Action Act) : SingleCandidateMutator<int, DummySearchSpace<int>, IProblem<int, DummySearchSpace<int>>>
    {
        public override int MutateCandidate(int parent, IRandomNumberGenerator random, DummySearchSpace<int> searchSpace, IProblem<int, DummySearchSpace<int>> problem)
        {
            Act();
            return parent;
        }
    }

    private sealed record ActingRefiner(Action Act) : SingleCandidateRefiner<int>
    {
        public override int RefineCandidate(int candidate, IRandomNumberGenerator random)
        {
            Act();
            return candidate;
        }
    }

    private sealed record ActingEvaluator(Action Act) : SingleCandidateEvaluator<int>
    {
        public override ObjectiveVector EvaluateCandidate(int candidate, IRandomNumberGenerator random)
        {
            Act();
            return candidate;
        }
    }
}
