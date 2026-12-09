using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Problems.TestFunctions;

namespace HEAL.HeuristicLib.Tests.Algorithms;

// The settings the experimental genetic algorithms reject. Every rejected value stands next to its accepted neighbor.
public class EvolutionaryConfigurationChecksTests
{
    private static readonly TestFunctionProblem SingleObjectiveProblem = new(new SphereFunction(dimension: 3));
    private static readonly MultiObjectiveTestFunctionProblem MultiObjectiveProblem = new(new Zdt1(dimension: 3));

    private static readonly AlpsGeneticAlgorithm<RealVector> Alps = new()
    {
        LayerSize = 1,
        Creator = new UniformDistributedCreator(),
        Crossover = new SinglePointCrossover(),
        Mutator = new GaussianMutator(0.1, 0.1),
        MutationRate = 0.5,
        Selector = new RandomSelector<AgedCandidate<RealVector>>()
    };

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
        Alps.Validate(SingleObjectiveProblem).Diagnostics.ShouldBeEmpty();
        OpenEnded.Validate(SingleObjectiveProblem).Diagnostics.ShouldBeEmpty();

        (Alps with { LayerSize = 0 }).Validate(SingleObjectiveProblem).Diagnostics.ShouldHaveSingleItem().Path.ShouldBe("LayerSize");
        (OpenEnded with { PopulationSize = 0 }).Validate(SingleObjectiveProblem).Diagnostics.ShouldHaveSingleItem().Path.ShouldBe("PopulationSize");
        (OpenEnded with { MaxEffort = -1 }).Validate(SingleObjectiveProblem).Diagnostics.ShouldHaveSingleItem().Path.ShouldBe("MaxEffort");
    }

    [Fact]
    public void Elites_NeedATotalOrder()
    {
        (OpenEnded with { Elites = 0 }).Validate(MultiObjectiveProblem).IsValid.ShouldBeTrue();

        (OpenEnded with { Elites = 1 }).Validate(MultiObjectiveProblem).Diagnostics.ShouldHaveSingleItem().Path.ShouldBe("Elites");
    }

    // Members that move to the next layer compete for its places, also without elites.
    [Fact]
    public void Alps_NeedsATotalOrderForElitesOrSeveralLayers()
    {
        (Alps with { Elites = 0, NumberOfLayers = 1 }).Validate(MultiObjectiveProblem).IsValid.ShouldBeTrue();

        (Alps with { Elites = 1, NumberOfLayers = 1 }).Validate(MultiObjectiveProblem).Diagnostics.ShouldHaveSingleItem().Path.ShouldBe("Elites");
        (Alps with { Elites = 0, NumberOfLayers = 2 }).Validate(MultiObjectiveProblem).Diagnostics.ShouldHaveSingleItem().Path.ShouldBe("NumberOfLayers");
    }
}
