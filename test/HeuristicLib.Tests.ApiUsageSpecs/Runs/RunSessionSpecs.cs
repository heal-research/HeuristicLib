using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.Experiments;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.Runs;

// Create infers every type from the run that the lambda returns.
public class RunSessionSpecs
{
    private static readonly GeneticAlgorithm<RealVector> Algorithm = new()
    {
        Creator = new UniformDistributedCreator(),
        Crossover = new SinglePointCrossover(),
        Mutator = new GaussianMutator(positions: 0.2, mutationStrength: 0.15),
        PopulationSize = 10,
        MaximumGenerations = 3
    };

    [Fact]
    public async Task ASessionGivesTypedAccessToItsRun()
    {
        var problem = new TestFunctionProblem(new SphereFunction(dimension: 2));
        var best = Analyzer.BestSoFar<RealVector>();

        var session = RunSession.Create(token =>
            Algorithm.CreateRun(problem, RandomNumberGenerator.Create(1), [best], cancellationToken: token));
        var firstState = await Algorithm.RunToCompletionAsync(
            problem, RandomNumberGenerator.Create(3), cancellationToken: TestContext.Current.CancellationToken);
        var shortened = Algorithm.TerminatedAfterIterations(2);
        var continued = RunSession.Create(token =>
            shortened.CreateRun(problem, RandomNumberGenerator.Create(2), cancellationToken: token), firstState);
        session.Start();
        continued.Start();

        (await WaitForEndAsync(session)).State.ShouldBe(RunLifecycleState.Completed);
        (await WaitForEndAsync(continued)).State.ShouldBe(RunLifecycleState.Completed);
        PopulationState<RealVector>? lastState = session.Run.LastState;
        lastState.ShouldNotBeNull();
        continued.Run.LastState.ShouldNotBeNull();
        session.Run.Result(best).ShouldNotBeEmpty();
    }

    [Fact]
    public async Task AnExperimentGetsASessionTheSameWay()
    {
        IReadOnlyList<TestFunctionProblem> problems = [new(new SphereFunction(dimension: 2)), new(new SphereFunction(dimension: 3))];
        var experiment = Experiment.Create(
            Algorithm.AsParameterGrid().VaryBy(GeneticAlgorithm<RealVector>.PopulationSizeParameter, [10, 20]), repetitions: 2);

        var session = RunSession.Create(token =>
            experiment.CreateRun(problems, RandomNumberGenerator.Create(1), cancellationToken: token), maxDegreeOfParallelism: 2);
        session.Start();

        (await WaitForEndAsync(session)).State.ShouldBe(RunLifecycleState.Completed);
        session.Run.Trials.Length.ShouldBe(8);
        session.Run.Trials.ShouldAllBe(trial => trial.Run.LastState != null);
    }

    private static ValueTask<RunStatus> WaitForEndAsync(RunSession session)
    {
        return session.Follow(TestContext.Current.CancellationToken).LastAsync(TestContext.Current.CancellationToken);
    }
}
