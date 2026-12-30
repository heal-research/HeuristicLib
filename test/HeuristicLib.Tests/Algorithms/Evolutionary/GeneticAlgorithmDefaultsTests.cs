using HEAL.HeuristicLib.RealVectors;

namespace HEAL.HeuristicLib.Tests.Evolutionary;

public class GeneticAlgorithmDefaultsTests
{
    [Fact]
    public void Record_TakesSharedDefaults_WhenOnlyOperatorsAreConfigured()
    {
        var algorithm = CreateMinimallyConfiguredAlgorithm();

        algorithm.PopulationSize.ShouldBe(GeneticAlgorithmDefaults.PopulationSize);
        algorithm.MutationRate.ShouldBe(GeneticAlgorithmDefaults.MutationRate);
        algorithm.Elites.ShouldBe(GeneticAlgorithmDefaults.Elites);
        algorithm.NumberOfOffspring.ShouldBeNull();
        algorithm.Selector.ShouldBeOfType<TournamentSelector<RealVector>>().TournamentSize.ShouldBe(2);
        algorithm.Evaluator.ShouldNotBeNull();
    }

    private static GeneticAlgorithm<RealVector> CreateMinimallyConfiguredAlgorithm() =>
        new()
        {
            Creator = new UniformDistributedCreator { Maximum = 3.0 },
            Crossover = new SinglePointCrossover(),
            Mutator = new GaussianMutator(0.1, 0.1)
        };
}
