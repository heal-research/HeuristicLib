using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Operators.Evaluators;
using HEAL.HeuristicLib.Operators.Interceptors;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Operators.Refiners;
using HEAL.HeuristicLib.Operators.Selectors;
using HEAL.HeuristicLib.Problems.TestFunctions;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Algorithms;

/// <summary>No two operator calls of a run share a random stream.</summary>
public sealed class AlgorithmRandomStreamTests
{
    private readonly StreamRecorder recorder = new();

    [Fact]
    public void AlpsGeneticAlgorithm_GivesEveryOperatorCallItsOwnStream()
    {
        var algorithm = new AlpsGeneticAlgorithm<RealVector>
        {
            Creator = recorder.Record(new UniformDistributedCreator()),
            Selector = recorder.Record(new RandomSelector<AgedCandidate<RealVector>>()),
            Crossover = recorder.Record(new SinglePointCrossover()),
            Mutator = recorder.Record(new GaussianMutator(1.0, 0.1)),
            Refiner = recorder.Record(NoChangeRefiner<RealVector>.Instance),
            Evaluator = recorder.Record(new ProblemEvaluator<RealVector>()),
            Interceptor = recorder.Record(new IdentityInterceptor<RealVector, AlpsState<RealVector>>()),
            LayerSize = 4,
            AgeGap = 1,
            MutationRate = 1,
            MaximumGenerations = 3
        };

        Run(algorithm);

        // Every generation reseeds the bottom layer and opens a layer. Reseeding calls create, refine and evaluate, and each
        // other layer calls select, cross, mutate, refine and evaluate. Each of the three iterations: intercept.
        recorder.ShouldHaveSeparateStreams(expectedCalls: 3 + (3 + 5) + (3 + 5 + 5) + 3);
    }

    [Fact]
    public void OpenEndedRelevantAllelesPreservingGeneticAlgorithm_GivesEveryOperatorCallItsOwnStream()
    {
        var algorithm = new OpenEndedRelevantAllelesPreservingGeneticAlgorithm<RealVector>
        {
            Creator = recorder.Record(new UniformDistributedCreator()),
            Selector = recorder.Record(new RandomSelector<RealVector>()),
            Crossover = recorder.Record(new SinglePointCrossover()),
            Mutator = recorder.Record(new GaussianMutator(1.0, 0.1)),
            Refiner = recorder.Record(NoChangeRefiner<RealVector>.Instance),
            Evaluator = recorder.Record(new ProblemEvaluator<RealVector>()),
            Interceptor = recorder.Record(new IdentityInterceptor<RealVector, PopulationState<RealVector>>()),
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
