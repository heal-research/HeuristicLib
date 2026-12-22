using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Inspection;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Refiners;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Problems.TestFunctions;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Tests.Docs.Execution;

public class RunningAlgorithmsDocumentationSpecs
{
    [Fact]
    public async Task ARunIsCompletedStreamedOrRetained()
    {
        var problem = new TestFunctionProblem(new SphereFunction(dimension: 2));
        var algorithm = CreateAlgorithm();
        var random = RandomNumberGenerator.Create(seed: 1);
        var cancellationToken = TestContext.Current.CancellationToken;
        var progress = new List<double>();
        void RenderProgress(PopulationState<RealVector> state) => progress.Add(Best(state));

        #region run-to-completion
        var finalState = await algorithm.RunToCompletionAsync(
            problem,
            random,
            cancellationToken: cancellationToken);
        #endregion run-to-completion

        #region run-streaming
        await foreach (var state in algorithm.RunStreaming(problem, random, cancellationToken: cancellationToken))
        {
            RenderProgress(state);
        }
        #endregion run-streaming

#pragma warning disable xUnit1051 // a reader of the published example has no test context
        #region explicit-run
        var run = algorithm.CreateRun(problem, random);
        var retainedState = await run.CompleteAsync();
        #endregion explicit-run
#pragma warning restore xUnit1051

        // All three entry points execute the same search.
        progress[^1].ShouldBe(Best(finalState));
        Best(retainedState).ShouldBe(Best(finalState));
    }

    [Fact]
    public async Task ABudgetEndsTheRunAfterEvaluationsTimeOrATarget()
    {
        var problem = new TestFunctionProblem(new SphereFunction(dimension: 2));
        var algorithm = CreateAlgorithm();
        var cancellationToken = TestContext.Current.CancellationToken;

        #region stopping-budgets
        var unlimited = algorithm with { MaximumGenerations = null };

        var byEvaluations = unlimited.LimitedToCandidates(unlimited.Evaluator, 10_000);
        var byTime = unlimited.LimitedToDuration(TimeSpan.FromSeconds(30));
        var byTarget = unlimited.TerminatedBy(TargetTerminator.For(problem, target: 0.01));
        #endregion stopping-budgets

        var evaluations = new Counter();
        var budgeted = byEvaluations.CreateRun(problem, RandomNumberGenerator.Create(seed: 1),
            [unlimited.Evaluator.Invocations.CountingCandidates(evaluations)], cancellationToken: cancellationToken);
        await budgeted.CompleteAsync();
        // The budget is checked after each generation, so the last one may exceed it.
        budgeted.Result(evaluations).CurrentCount.ShouldBeInRange(10_000L, 10_000L + algorithm.PopulationSize);

        var overshootEvaluations = new Counter();
        var overshooting = unlimited.LimitedToCandidates(unlimited.Evaluator, 25).CreateRun(problem, RandomNumberGenerator.Create(seed: 1),
            [unlimited.Evaluator.Invocations.CountingCandidates(overshootEvaluations)], cancellationToken: cancellationToken);
        await overshooting.CompleteAsync();
        // The third batch of ten candidates crosses the budget and is finished.
        overshooting.Result(overshootEvaluations).CurrentCount.ShouldBe(30);

        Best(await byTarget.RunToCompletionAsync(problem, RandomNumberGenerator.Create(seed: 1), cancellationToken: cancellationToken)).ShouldBeLessThanOrEqualTo(0.01);
        byTime.MaximumDuration.ShouldBe(TimeSpan.FromSeconds(30));
        var immediately = unlimited.LimitedToDuration(TimeSpan.Zero);
        (await immediately.RunStreaming(problem, RandomNumberGenerator.Create(seed: 1), cancellationToken: cancellationToken).CountAsync(cancellationToken)).ShouldBe(1);
    }

    [Fact]
    public async Task AStoppedRunCompletesAndANewRunCanStartFromItsLastState()
    {
        var problem = new TestFunctionProblem(new SphereFunction(dimension: 2));
        var click = new ClickInSecondIteration();
        var algorithm = click.Await(CreateAlgorithm());
        using var stopButton = new CancellationTokenSource();

        async Task<PopulationState<RealVector>> StopRun()
        {
#pragma warning disable xUnit1051 // a reader of the published example has no test context
            #region stop-run
            var stoppable = algorithm.TerminatedBy(new CancellationTokenTerminator<RealVector>(stopButton.Token));
            var run = stoppable.CreateRun(problem, RandomNumberGenerator.Create(seed: 1));
            // On the thread pool, so that this thread can handle the button meanwhile.
            var lastState = await Task.Run(() => run.CompleteAsync());
            #endregion stop-run
#pragma warning restore xUnit1051

            run.LifecycleState.ShouldBe(RunLifecycleState.Completed);
            (await run.Stream().CountAsync(TestContext.Current.CancellationToken)).ShouldBe(0);
            return lastState;
        }

        var stopping = StopRun();
        await click.PerformAsync(stopping, stopButton.Cancel);
        var lastState = await stopping;
        Best(lastState).ShouldBe(Best((await StatesWithoutInterruption(problem))[1]));

#pragma warning disable xUnit1051 // a reader of the published example has no test context
        #region start-from-last-state
        var newRun = algorithm.CreateRun(problem, RandomNumberGenerator.Create(seed: 2));
        var finalState = await newRun.CompleteAsync(initialState: lastState);
        #endregion start-from-last-state
#pragma warning restore xUnit1051

        // With one elite, the new run never falls behind the state it started from.
        Best(finalState).ShouldBeLessThanOrEqualTo(Best(lastState));
    }

    [Fact]
    public async Task APausedRunReturnsTheStateInProgressAndResumes()
    {
        var problem = new TestFunctionProblem(new SphereFunction(dimension: 2));
        var pauseButton = new PauseButton();
        var shown = new List<PopulationState<RealVector>>();
        void Show(PopulationState<RealVector> state) => shown.Add(state);
        var click = new ClickInSecondIteration();
        var algorithm = click.Await(CreateAlgorithm());

        async Task<PopulationState<RealVector>> PauseAndResumeRun()
        {
#pragma warning disable xUnit1051 // a reader of the published example has no test context
            #region pause-run
            var run = algorithm.CreateRun(problem, RandomNumberGenerator.Create(seed: 1));
            pauseButton.Clicked += run.RequestPause;

            // On the thread pool, so that this thread can handle the button meanwhile.
            var state = await Task.Run(() => run.CompleteAsync());
            if (run.LifecycleState == RunLifecycleState.Paused)
            {
                Show(state); // The state of the iteration that was in progress.
                state = await Task.Run(() => run.CompleteAsync()); // Continues where the run paused.
            }
            #endregion pause-run
#pragma warning restore xUnit1051

            run.LifecycleState.ShouldBe(RunLifecycleState.Completed);
            return state;
        }

        var pausing = PauseAndResumeRun();
        await click.PerformAsync(pausing, pauseButton.Click);
        var finalState = await pausing;

        // Pausing loses no state and does not change the result.
        var withoutPause = await StatesWithoutInterruption(problem);
        shown.Select(Best).ShouldBe([Best(withoutPause[1])]);
        Best(finalState).ShouldBe(Best(withoutPause[^1]));
    }

    [Fact]
    public async Task ARunInTheBackgroundLeavesTheCallingThreadFree()
    {
        var problem = new TestFunctionProblem(new SphereFunction(dimension: 2));
        var click = new ClickInSecondIteration();
        var algorithm = click.Await(CreateAlgorithm());
        var random = RandomNumberGenerator.Create(seed: 1);
        var cancellationToken = TestContext.Current.CancellationToken;
        var expectedStates = await StatesWithoutInterruption(problem);
        var rendered = 0;
        var allRendered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void RenderProgress(PopulationState<RealVector> state)
        {
            if (Interlocked.Increment(ref rendered) == expectedStates.Count)
                allRendered.SetResult();
        }

        async Task RunInBackground()
        {
#pragma warning disable xUnit1051 // a reader of the published example has no test context
            #region run-in-background
            IProgress<PopulationState<RealVector>> progress = new Progress<PopulationState<RealVector>>(RenderProgress);
            await Task.Run(async () =>
            {
                await foreach (var state in algorithm.RunStreaming(problem, random, cancellationToken: cancellationToken))
                    progress.Report(state);
            });
            #endregion run-in-background
#pragma warning restore xUnit1051
        }

        var running = RunInBackground();
        await click.PerformAsync(running, static () => { });
        await running;
        await allRendered.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
    }

    [Fact]
    public async Task ACanceledRunKeepsTheStatesItYielded()
    {
        var problem = new TestFunctionProblem(new SphereFunction(dimension: 2));
        var click = new ClickInSecondIteration();
        var algorithm = click.Await(CreateAlgorithm());
        using var cancellation = new CancellationTokenSource();
        var cancellationToken = cancellation.Token;
        var shown = new List<PopulationState<RealVector>>();
        void ShowProgress(PopulationState<RealVector> state) => shown.Add(state);

        async Task CancelRun()
        {
#pragma warning disable xUnit1051 // a reader of the published example has no test context
            #region cancel-run
            var run = algorithm.CreateRun(problem, RandomNumberGenerator.Create(seed: 1), cancellationToken: cancellationToken);
            PopulationState<RealVector>? lastState = null;
            try
            {
                // On the thread pool, so that this thread can cancel the token meanwhile.
                await Task.Run(async () =>
                {
                    await foreach (var state in run.Stream())
                    {
                        lastState = state;
                        ShowProgress(state);
                    }
                });
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // lastState is the last state before the cancellation, or null.
            }
            #endregion cancel-run
#pragma warning restore xUnit1051

            lastState.ShouldBeSameAs(shown[^1]);
            run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
            Should.Throw<InvalidOperationException>(() => run.Stream());
        }

        var canceling = CancelRun();
        await click.PerformAsync(canceling, cancellation.Cancel);
        await canceling;

        var withoutCancellation = await StatesWithoutInterruption(problem);
        shown.Select(Best).ShouldBe(withoutCancellation.Take(shown.Count).Select(Best));
        shown.Count.ShouldBe(2);
    }

    [Fact]
    public void ASlowProblemReceivesTheToken()
    {
        var problem = new WingProblem(new FlowSimulator());

        Should.Throw<OperationCanceledException>(() =>
            problem.Evaluate(new RealVector(0.5, 0.5), RandomNumberGenerator.Create(seed: 1), new CancellationToken(canceled: true)));
        problem.Evaluate(new RealVector(0.5, 0.5), RandomNumberGenerator.Create(seed: 1), TestContext.Current.CancellationToken)[0].ShouldBe(1.0);
    }

    [Fact]
    public void ASlowRefinerReceivesTheToken()
    {
        using var cancellation = new CancellationTokenSource();
        var problem = new TestFunctionProblem(new SphereFunction(dimension: 2));
        var refiner = ResolutionScope.Create(cancellation.Token).For<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem>(problem).Resolve(new SmoothingRefiner { Steps = 2 });

        refiner.Refine([new RealVector(4, 8)], RandomNumberGenerator.Create(seed: 1)).ShouldBe([new RealVector(1, 2)]);
        cancellation.Cancel();
        Should.Throw<OperationCanceledException>(() => refiner.Refine([new RealVector(4, 8)], RandomNumberGenerator.Create(seed: 1)));
    }

    private sealed class PauseButton
    {
        public event Action? Clicked;

        public void Click() => Clicked?.Invoke();
    }

    // Lets a test click a button in the second iteration from the code that started the run. The iteration waits for the
    // click, so a run that keeps the thread of its caller fails.
    private sealed class ClickInSecondIteration
    {
        private readonly TaskCompletionSource waiting = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly ManualResetEventSlim performed = new();
        private int iterations;

        public IAlgorithm<RealVector, PopulationState<RealVector>> Await(IAlgorithm<RealVector, PopulationState<RealVector>> algorithm)
        {
            return algorithm.Substitute(algorithm.Iterations.Observing(_ =>
            {
                if (Interlocked.Increment(ref iterations) != 2)
                    return;
                waiting.SetResult();
                performed.Wait(TimeSpan.FromSeconds(10)).ShouldBeTrue("The run kept the thread that started it.");
            }));
        }

        public async Task PerformAsync(Task running, Action click)
        {
            await Task.WhenAny(waiting.Task, running).WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
            if (!waiting.Task.IsCompleted)
            {
                // Throws the failure of a run that ended too early.
                await running;
                Assert.Fail("The run ended before its second iteration.");
            }

            click();
            performed.Set();
        }
    }

    private static async Task<IReadOnlyList<PopulationState<RealVector>>> StatesWithoutInterruption(TestFunctionProblem problem)
    {
        return await CreateAlgorithm().RunStreaming(problem, RandomNumberGenerator.Create(seed: 1), cancellationToken: TestContext.Current.CancellationToken).ToListAsync(TestContext.Current.CancellationToken);
    }

    private static double Best(PopulationState<RealVector> state) => state.Population.EvaluatedCandidates.Min(candidate => candidate.ObjectiveVector[0]);

    private static GeneticAlgorithm<RealVector> CreateAlgorithm() => new()
    {
        PopulationSize = 10,
        Creator = new UniformDistributedCreator(),
        Crossover = new SinglePointCrossover(),
        Mutator = new GaussianMutator(positions: 1.0, mutationStrength: 0.1),
        Selector = new TournamentSelector<RealVector>(2),
        Elites = 1,
        MaximumGenerations = 5
    };

    private sealed class FlowSimulator
    {
#pragma warning disable S2325 // the published problem calls it on the simulator it holds
        public double ComputeDrag(RealVector wing, CancellationToken cancellationToken)
#pragma warning restore S2325
        {
            cancellationToken.ThrowIfCancellationRequested();
            return wing.Sum();
        }
    }

    private sealed partial record SmoothingRefiner
    {
        public static Parameter<SmoothingRefiner, int> StepsParameter { get; } =
            new(nameof(Steps), static refiner => refiner.Steps, static (refiner, value) => refiner with { Steps = value });

        public static IReadOnlyList<IParameter> Parameters { get; } = [StepsParameter];

        public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];
    }

    #region cancelable-refiner
    private sealed partial record SmoothingRefiner : Refiner<RealVector>
    {
        public int Steps { get; init; } = 1000;

        protected override IRefinementExecutor<RealVector> CreateExecutor<TSearchState>(
            ResolutionScope<RealVector, ISearchSpace<RealVector>, IProblem<RealVector, ISearchSpace<RealVector>>, TSearchState> scope)
        {
            return new Executor(Steps, scope.CancellationToken);
        }

        private sealed class Executor(int steps, CancellationToken cancellationToken) : RefinementExecutor<RealVector>
        {
            public override IReadOnlyList<RealVector> Refine(IReadOnlyList<RealVector> candidates, IRandomNumberGenerator random)
            {
                return [.. candidates.Select(Smooth)];
            }

            private RealVector Smooth(RealVector candidate)
            {
                for (var step = 0; step < steps; step++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    candidate *= 0.5;
                }

                return candidate;
            }
        }
    }
    #endregion cancelable-refiner

    #region slow-problem
    private sealed class WingProblem(FlowSimulator simulator)
        : RealVectorProblem<WingProblem>(SingleObjective.Minimize, new BoundedRealVectorSearchSpace(2, 0, 1))
    {
        public override ObjectiveVector Evaluate(RealVector wing, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
        {
            return simulator.ComputeDrag(wing, cancellationToken);
        }
    }
    #endregion slow-problem
}
