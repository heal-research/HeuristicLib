using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.Experiments;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;

namespace HEAL.HeuristicLib.Tests.Docs.Execution;

public class RunSessionDocumentationSpecs
{
    [Fact]
    public async Task ARunGoesOnInTheBackgroundUntilItEnds()
    {
        var problem = new TestFunctionProblem(new SphereFunction(dimension: 2));
        var algorithm = CreateAlgorithm();
        var random = RandomNumberGenerator.Create(seed: 1);
        var connectionToken = TestContext.Current.CancellationToken;
        var shown = new List<(RunStatus Status, PopulationState<RealVector>? State)>();
        void Show(RunStatus status, PopulationState<RealVector>? state) => shown.Add((status, state));

        #region run-session
        var best = Analyzer.BestSoFar<RealVector>();
        var session = RunSession.Create(token => algorithm.CreateRun(problem, random, [best], cancellationToken: token));
        session.Start();

        // Any number of callers can follow the run. It goes on when they leave the loop.
        await foreach (var status in session.Follow(connectionToken))
            Show(status, session.Run.LastState);
        #endregion run-session

#pragma warning disable xUnit1051 // a reader of the published example has no test context
        #region run-session-end
        var final = await session.Follow().LastAsync();
        if (final.State == RunLifecycleState.Failed)
            Console.WriteLine($"The run failed: {final.Failure}");

        var lastState = session.Run.LastState;
        var curve = session.Run.Result(best);
        #endregion run-session-end
#pragma warning restore xUnit1051

        final.ShouldBe(new RunStatus(RunLifecycleState.Completed));
        shown[^1].ShouldBe((final, lastState));
        var uninterrupted = await algorithm.RunToCompletionAsync(
            problem, RandomNumberGenerator.Create(seed: 1), cancellationToken: TestContext.Current.CancellationToken);
        Best(lastState.ShouldNotBeNull()).ShouldBe(Best(uninterrupted));
        curve.ShouldNotBeEmpty();
    }

    [Fact]
    public async Task AnExperimentShowsItsTrialsWhileItRuns()
    {
        var problem = new TestFunctionProblem(new SphereFunction(dimension: 2));
        var algorithm = CreateAlgorithm();
        var random = RandomNumberGenerator.Create(seed: 1);
        var connectionToken = TestContext.Current.CancellationToken;
        var shown = new List<(int Repetition, RunLifecycleState State, PopulationState<RealVector>? LastState)>();
        void ShowTrial(int repetition, RunLifecycleState state, PopulationState<RealVector>? lastState)
        {
            shown.Add((repetition, state, lastState));
        }

        #region experiment-session
        var session = RunSession.Create(
            token => algorithm.Repeat(20).CreateRun(problem, random, cancellationToken: token),
            maxDegreeOfParallelism: 4);
        session.Start();

        await foreach (var status in session.Follow(connectionToken))
        {
            foreach (var trial in session.Run.Trials)
                ShowTrial(trial.Repetition, trial.Run.LifecycleState, trial.Run.LastState);
        }
        #endregion experiment-session

        session.Status.State.ShouldBe(RunLifecycleState.Completed);
        shown.TakeLast(20)
            .ShouldBe(session.Run.Trials.Select(trial => (trial.Repetition, RunLifecycleState.Completed, trial.Run.LastState)));
    }

    private static double Best(PopulationState<RealVector> state)
    {
        return state.Population.EvaluatedCandidates.Min(candidate => candidate.ObjectiveVector[0]);
    }

    private static GeneticAlgorithm<RealVector> CreateAlgorithm() => new()
    {
        PopulationSize = 10,
        Creator = new UniformDistributedCreator(),
        Crossover = new SinglePointCrossover(),
        Mutator = new GaussianMutator(positions: 1.0, mutationStrength: 0.1),
        MaximumGenerations = 5
    };
}
