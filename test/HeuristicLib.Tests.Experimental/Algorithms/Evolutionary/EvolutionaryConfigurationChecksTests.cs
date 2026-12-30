using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;

namespace HEAL.HeuristicLib.Tests.Evolutionary;

// The settings the open-ended genetic algorithm rejects. Every rejected value stands next to its accepted neighbor.
public class EvolutionaryConfigurationChecksTests
{
    private static readonly TestFunctionProblem SingleObjectiveProblem = new(new SphereFunction(dimension: 3));
    private static readonly MultiObjectiveTestFunctionProblem MultiObjectiveProblem = new(new Zdt1(dimension: 3));

    private static readonly OpenEndedRelevantAllelesPreservingGeneticAlgorithm<RealVector> OpenEnded = new()
    {
        PopulationSize = 1,
        Creator = new UniformDistributedCreator(),
        Crossover = new SinglePointCrossover(),
        Mutator = new GaussianMutator(0.1, 0.1),
        Selector = new RandomSelector<RealVector>(),
        MaxEffort = 0
    };

    [Fact]
    public void ASettingThatCannotRun_IsReported()
    {
        OpenEnded.Validate(SingleObjectiveProblem).Diagnostics.ShouldBeEmpty();

        (OpenEnded with { PopulationSize = 0 }).Validate(SingleObjectiveProblem).Diagnostics.ShouldHaveSingleItem().Path.ShouldBe("PopulationSize");
        (OpenEnded with { MaxEffort = -1 }).Validate(SingleObjectiveProblem).Diagnostics.ShouldHaveSingleItem().Path.ShouldBe("MaxEffort");
    }

    [Fact]
    public void Elites_NeedATotalOrder()
    {
        (OpenEnded with { Elites = 0 }).Validate(MultiObjectiveProblem).IsValid.ShouldBeTrue();

        (OpenEnded with { Elites = 0.0 }).Validate(MultiObjectiveProblem).IsValid.ShouldBeTrue();
        (OpenEnded with { Elites = double.Epsilon }).Validate(MultiObjectiveProblem).Diagnostics.ShouldHaveSingleItem().Path.ShouldBe("Elites");
        (OpenEnded with { Elites = 1 }).Validate(MultiObjectiveProblem).Diagnostics.ShouldHaveSingleItem().Path.ShouldBe("Elites");
    }
}
