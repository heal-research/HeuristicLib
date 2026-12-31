using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Algorithms;

/// <summary>No two operator calls of a run share a random stream.</summary>
public sealed class AlgorithmRandomStreamTests
{
    private readonly StreamRecorder recorder = new();

    [Fact]
    public void OpenEndedRelevantAllelesPreservingGeneticAlgorithm_GivesEveryOperatorCallItsOwnStream()
    {
        var algorithm = new OpenEndedRelevantAllelesPreservingGeneticAlgorithm<RealVector>
        {
            Creator = recorder.Record(new UniformDistributedCreator()),
            Selector = recorder.Record(new RandomSelector<RealVector>()),
            Crossover = recorder.Record(new SinglePointCrossover()),
            Mutator = recorder.Record(new GaussianMutator(1.0, 0.1)),
            Refiner = recorder.Record(NoChangeOperator<Refinement, RealVector>.Instance),
            Evaluator = recorder.Record(new ProblemEvaluator<RealVector>()),
            Interceptor = recorder.Record(new NoChangeOperator<Interception<PopulationState<RealVector>>, RealVector>()),
            PopulationSize = 4,
            MaxEffort = 4,
            MaximumGenerations = 3
        };

        Run(algorithm);

        // Initialization: create, refine, evaluate. Each of the two generations: select, cross, mutate, refine, evaluate.
        // Each of the three iterations: intercept.
        recorder.ShouldHaveSeparateStreams(expectedCalls: 3 + (2 * 5) + 3);
    }

    private static void Run<TState>(IAlgorithm<RealVector, TState> algorithm) where TState : class, ISearchState =>
        algorithm.RunToCompletion(new TestFunctionProblem(new SphereFunction(3)), RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);
}
