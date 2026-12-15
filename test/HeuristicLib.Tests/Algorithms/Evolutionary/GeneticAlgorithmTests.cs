using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Problems.TestFunctions;
using HEAL.HeuristicLib.Tests.Algorithms;
using HEAL.HeuristicLib.Tests.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;
using SinglePointCrossover = HEAL.HeuristicLib.Encodings.RealVectors.SinglePointCrossover;
using UniformDistributedCreator = HEAL.HeuristicLib.Encodings.RealVectors.UniformDistributedCreator;

namespace HEAL.HeuristicLib.Tests;

public class GeneticAlgorithmTests
{
    [Fact]
    public void GeneticAlgorithm_ConfigurationRetainsConfiguredValues()
    {
        var creator = new UniformDistributedCreator { Maximum = 3.0 };
        var crossover = new SinglePointCrossover();
        var mutator = new GaussianMutator(0.1, 0.1);
        var evaluator = new DummyEvaluator<RealVector, BoundedRealVectorSearchSpace, IProblem<RealVector, BoundedRealVectorSearchSpace>>();
        var selector = new RandomSelector<RealVector>();

        var algorithm = new GeneticAlgorithm<RealVector>
        {
            PopulationSize = 250,
            Creator = creator,
            Crossover = crossover,
            Mutator = mutator,
            MutationRate = 0.15,
            Evaluator = evaluator,
            Selector = selector,
            Elites = 1
        };

        algorithm.PopulationSize.ShouldBe(250);
        algorithm.Creator.ShouldBeSameAs(creator);
        algorithm.Crossover.ShouldBeSameAs(crossover);
        algorithm.Mutator.ShouldBeSameAs(mutator);
        algorithm.MutationRate.ShouldBe(0.15);
        algorithm.Evaluator.ShouldBeSameAs(evaluator);
        algorithm.Selector.ShouldBeSameAs(selector);
        algorithm.Elites.ShouldBe(1);
        algorithm.Terminator.ShouldBeNull();
        algorithm.MaximumGenerations.ShouldBe(GeneticAlgorithmDefaults.MaximumGenerations);
        algorithm.Interceptor.ShouldBeNull();
    }

    // populationSize: rejected for size <= 0; built for size >= 1.
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    public void CreateExecutor_RequiresAPositivePopulationSize(int populationSize, bool builds)
    {
        var algorithm = AlgorithmTrial.Genetic(ExecutorConstruction.RealVectorSpace) with { PopulationSize = populationSize };

        ExecutorConstruction.ShouldBuildOnlyWhen(builds,
            () => ExecutorConstruction.BuildAlgorithm<PopulationState<RealVector>>(algorithm, SingleObjective.Minimize),
            nameof(GeneticAlgorithm<>.PopulationSize));
    }

    // Without elites, neither replacement nor elite selection ranks the population, so a Pareto objective serves.
    [Fact]
    public void Run_WithoutElites_NeedsNoTotalOrder()
    {
        var problem = new MultiObjectiveTestFunctionProblem(new Zdt1(dimension: 3));
        var algorithm = new GeneticAlgorithm<RealVector>
        {
            PopulationSize = 4,
            MaximumGenerations = 2,
            Creator = new UniformDistributedCreator(),
            Crossover = new SinglePointCrossover(),
            Mutator = new GaussianMutator(0.1, 0.1),
            MutationRate = 0.5,
            Selector = new RandomSelector<RealVector>().CombinedWithElites(0),
            Elites = 0
        };

        algorithm.Validate(problem).IsValid.ShouldBeTrue();
        algorithm.RunToCompletion(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken)
            .Population.EvaluatedCandidates.Count.ShouldBe(4);
    }
}
