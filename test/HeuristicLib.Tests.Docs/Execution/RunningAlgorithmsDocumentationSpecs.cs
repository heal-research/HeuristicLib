using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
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
    public async Task AStoppedRunCompletesAndANewRunCanStartFromItsLastState()
    {
        var problem = new TestFunctionProblem(new SphereFunction(dimension: 2));
        var algorithm = CreateAlgorithm();
        using var stopButton = new CancellationTokenSource();
        await stopButton.CancelAsync();

        #region stop-run
        var stoppable = algorithm.TerminatedBy(new CancellationTokenTerminator<RealVector>(stopButton.Token));
        var run = stoppable.CreateRun(problem, RandomNumberGenerator.Create(seed: 1));
        var lastState = await run.CompleteAsync();
        #endregion stop-run

        run.LifecycleState.ShouldBe(RunLifecycleState.Completed);
        (await run.Stream().CountAsync(TestContext.Current.CancellationToken)).ShouldBe(0);

        #region start-from-last-state
        var newRun = algorithm.CreateRun(problem, RandomNumberGenerator.Create(seed: 2));
        var finalState = await newRun.CompleteAsync(initialState: lastState);
        #endregion start-from-last-state

        // With one elite, the new run never falls behind the state it started from.
        Best(finalState).ShouldBeLessThanOrEqualTo(Best(lastState));
    }

    [Fact]
    public async Task APausedRunResumes()
    {
        var problem = new TestFunctionProblem(new SphereFunction(dimension: 2));
        var algorithm = CreateAlgorithm();
        var states = 0;
        bool PauseRequested() => ++states == 2;

        #region pause-run
        var run = algorithm.CreateRun(problem, RandomNumberGenerator.Create(seed: 1));
        await foreach (var state in run.Stream())
        {
            if (PauseRequested())
            {
                break;
            }
        }

        var finalState = await run.CompleteAsync();
        #endregion pause-run

        // Pausing does not change the result.
        var withoutPause = await algorithm.RunToCompletionAsync(problem, RandomNumberGenerator.Create(seed: 1), ct: TestContext.Current.CancellationToken);
        Best(finalState).ShouldBe(Best(withoutPause));
        states.ShouldBe(2);
    }

    [Fact]
    public async Task ACanceledRunKeepsTheStatesItYielded()
    {
        var problem = new TestFunctionProblem(new SphereFunction(dimension: 2));
        var algorithm = CreateAlgorithm();
        using var cancellation = new CancellationTokenSource();
        var cancellationToken = cancellation.Token;
        void ShowProgress(PopulationState<RealVector> state) => cancellation.Cancel();

        #region cancel-run
        var run = algorithm.CreateRun(problem, RandomNumberGenerator.Create(seed: 1));
        PopulationState<RealVector>? lastState = null;
        try
        {
            await foreach (var state in run.Stream(cancellationToken: cancellationToken))
            {
                lastState = state;
                ShowProgress(state);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // lastState is the last state before the cancellation, or null.
        }
        #endregion cancel-run

        lastState.ShouldNotBeNull();
        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
        Should.Throw<InvalidOperationException>(() => run.Stream());
    }

    [Fact]
    public void ASlowProblemReceivesTheToken()
    {
        var problem = new WingProblem(new FlowSimulator());

        Should.Throw<OperationCanceledException>(() =>
            problem.Evaluate(new RealVector(0.5, 0.5), RandomNumberGenerator.Create(seed: 1), new CancellationToken(canceled: true)));
        problem.Evaluate(new RealVector(0.5, 0.5), RandomNumberGenerator.Create(seed: 1))[0].ShouldBe(1.0);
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
        public double ComputeDrag(RealVector wing, CancellationToken cancellationToken)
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
        public override ObjectiveVector Evaluate(RealVector wing, IRandomNumberGenerator random)
        {
            return Evaluate(wing, random, CancellationToken.None);
        }

        public override ObjectiveVector Evaluate(RealVector wing, IRandomNumberGenerator random, CancellationToken cancellationToken)
        {
            return simulator.ComputeDrag(wing, cancellationToken);
        }
    }
    #endregion slow-problem
}
