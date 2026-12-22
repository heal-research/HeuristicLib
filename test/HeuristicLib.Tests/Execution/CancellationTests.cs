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
    public async Task CancelingTheRunsToken_EndsARunningEvaluation()
    {
        var problem = new WaitingProblem { WaitFromEvaluation = 1 };
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var run = CreateAlgorithm().CreateRun(problem, RandomNumberGenerator.Create(42), cancellationToken: cancellation.Token);

        var completion = RunOnItsOwnThread(() => run.Complete());
        await problem.Waiting.WaitAsync(TestContext.Current.CancellationToken);
        await cancellation.CancelAsync();

        var thrown = await Should.ThrowAsync<OperationCanceledException>(() => completion);
        thrown.CancellationToken.ShouldBe(cancellation.Token);
        problem.Evaluations.ShouldBe(1);
        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
    }

    // A paused run keeps its token, so canceling it ends the run as soon as it resumes.
    [Fact]
    public async Task CancelingThePausedRunsToken_EndsTheRunWhenItResumes()
    {
        var problem = new WaitingProblem { WaitFromEvaluation = int.MaxValue };
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var run = CreateAlgorithm().CreateRun(problem, RandomNumberGenerator.Create(42), cancellationToken: cancellation.Token);
        await using (var states = run.Stream().GetAsyncEnumerator(TestContext.Current.CancellationToken))
            (await states.MoveNextAsync()).ShouldBeTrue();
        var evaluations = problem.Evaluations;
        run.LifecycleState.ShouldBe(RunLifecycleState.Paused);

        await cancellation.CancelAsync();

        var thrown = Should.Throw<OperationCanceledException>(() => run.Complete());
        thrown.CancellationToken.ShouldBe(cancellation.Token);
        problem.Evaluations.ShouldBe(evaluations);
        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
    }

    [Fact]
    public async Task LeavingTheStreamAfterCancelingTheRunsToken_CancelsTheRunInsteadOfPausingIt()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var run = CreateAlgorithm().CreateRun(new WaitingProblem { WaitFromEvaluation = 3 }, RandomNumberGenerator.Create(42), cancellationToken: cancellation.Token);

        await using (var states = run.Stream().GetAsyncEnumerator(TestContext.Current.CancellationToken))
        {
            (await states.MoveNextAsync()).ShouldBeTrue();
            await cancellation.CancelAsync();
        }

        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
        Should.Throw<InvalidOperationException>(() => run.Stream());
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
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var run = algorithm.CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: cancellation.Token);
        Task canceling;

        await using (var states = run.Stream().GetAsyncEnumerator(TestContext.Current.CancellationToken))
        {
            (await states.MoveNextAsync()).ShouldBeTrue();
            canceling = RunOnItsOwnThread(cancellation.Cancel);
            callbackStarted.Wait(TestContext.Current.CancellationToken);
        }
        await canceling;

        cleanedUpDuringCallback.ShouldBeTrue();
        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
    }

    // The executors hold the run's own token from the moment they are built.
    [Fact]
    public void CancelingTheRunsTokenDuringSetup_CancelsTheRun()
    {
        using var cancellation = new CancellationTokenSource();
        var executorToken = CancellationToken.None;
        var algorithm = new SetupAlgorithm(token =>
        {
            executorToken = token;
            cancellation.Cancel();
        });
        var run = algorithm.CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: cancellation.Token);

        var thrown = Should.Throw<OperationCanceledException>(() => run.Stream());

        executorToken.ShouldBe(cancellation.Token);
        thrown.CancellationToken.ShouldBe(cancellation.Token);
        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
    }

    // An operator's own cancellation, such as a timeout, is a failure. The run's token canceled during its cleanup keeps it one.
    [Fact]
    public async Task CancelingTheRunsTokenWhileAFailureIsCleanedUp_LeavesItAFailure()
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
        var run = algorithm.CreateRun(MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: cancellation.Token);
        await using var states = run.Stream().GetAsyncEnumerator(TestContext.Current.CancellationToken);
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
#pragma warning disable xUnit1051 // the omitted token is what this line checks
        ResolutionScope.Create().CancellationToken.ShouldBe(CancellationToken.None);
#pragma warning restore xUnit1051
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

        public override ObjectiveVector Evaluate(int candidate, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
        {
            if (!cancellationToken.CanBeCanceled)
                throw new InvalidOperationException("The run did not pass its token.");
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
