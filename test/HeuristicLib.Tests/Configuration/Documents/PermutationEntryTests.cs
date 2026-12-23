using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Permutations;
using HEAL.HeuristicLib.TravelingSalesman;

namespace HEAL.HeuristicLib.Tests.Configuration;

// Saved documents refer to the permutation operators by identifier, so the identifiers are spelled out here.
public sealed class PermutationEntryTests
{
    private static readonly ConfigurationCatalog Catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);

    private static readonly ExecutionSignature Tours =
        ExecutionSignature.For<PermutationSearchSpace, TravelingSalesmanProblem, PopulationState<Permutation>>();

    public static TheoryData<string, string[]> OperatorsBySlot => new()
    {
        { "Creator", ["Permutation.RandomPermutationCreator"] },
        {
            "Crossover",
            [
                "Permutation.CosaCrossover", "Permutation.CyclicCrossover", "Permutation.CyclicCrossover2",
                "Permutation.EdgeRecombinationCrossover", "Permutation.MaximalPreservativeCrossover",
                "Permutation.OrderBasedCrossover", "Permutation.OrderCrossover", "Permutation.OrderCrossover2",
                "Permutation.PartiallyMatchedCrossover", "Permutation.PositionBasedCrossover", "Permutation.UniformLikeCrossover"
            ]
        },
        {
            "Mutator",
            [
                "Permutation.InsertionMutator", "Permutation.InversionMutator", "Permutation.ScrambleMutator",
                "Permutation.Swap3Mutator", "Permutation.SwapMutator", "Permutation.TranslocationInversionMutator",
                "Permutation.TranslocationMutator"
            ]
        }
    };

    [Theory]
    [MemberData(nameof(OperatorsBySlot))]
    public void ATourSearchOffersThePermutationOperatorsOfEachSlot(string slot, string[] expected)
    {
        var draft = new ConfigurationDocument(new ConfigurationDefinition("GeneticAlgorithm"));

        var compatible = Catalog.FindCompatible(draft, slot, typeof(IAlgorithm<Permutation>), Tours)
            .Where(match => match.Compatibility == ConfigurationCompatibility.Compatible)
            .Select(match => match.Description.Id);

        compatible.ShouldBe(expected, ignoreOrder: true);
    }

    [Theory]
    [MemberData(nameof(OperatorsBySlot))]
    public void EachPermutationOperatorSurvivesSavingAndLoading(string slot, string[] identifiers)
    {
        foreach (var identifier in identifiers)
        {
            var search = Catalog.Build<IAlgorithm<Permutation>>(TourSearch.WithParameterValue(slot, new ConfigurationDefinition(identifier)));
            var saved = Catalog.Export(search);

            saved.GetParameterValue(slot).ShouldBeOfType<ConfigurationDefinition>().Type.ShouldBe(identifier);
            Catalog.Export(Catalog.Build<IAlgorithm<Permutation>>(ConfigurationJson.Read(ConfigurationJson.Write(saved)))).ShouldBe(saved);
        }
    }

    [Fact]
    public void AGeneticAlgorithmFromJsonFindsAShortestTour()
    {
        var problem = new TravelingSalesmanProblem();
        var search = Catalog.Build<GeneticAlgorithm<Permutation>>(TourSearch);

        var result = search.RunToCompletion(problem, RandomNumberGenerator.Create(seed: 1), cancellationToken: TestContext.Current.CancellationToken);

        // The 16 cities form a 4 x 4 grid with a spacing of 100, so no tour is shorter than 16 steps of 100.
        result.Population.EvaluatedCandidates.Min(tour => tour.ObjectiveVector[0]).ShouldBe(1600);
    }

    private static ConfigurationDocument TourSearch => ConfigurationJson.Read(
        """
        {
          "version": 1,
          "root": {
            "type": "GeneticAlgorithm",
            "parameters": {
              "Creator": { "type": "Permutation.RandomPermutationCreator" },
              "Crossover": { "type": "Permutation.OrderCrossover" },
              "Mutator": { "type": "Permutation.InversionMutator" },
              "MaximumGenerations": 200
            }
          }
        }
        """);
}
