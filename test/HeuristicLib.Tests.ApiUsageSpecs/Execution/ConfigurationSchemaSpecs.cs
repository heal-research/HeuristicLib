using System.Text.Json.Nodes;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.Execution;

public sealed class ConfigurationSchemaSpecs
{
    [Fact]
    public void GiveAnEditorTheSchemaOfTheSearchesThatAHostRuns()
    {
        var catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);
        var execution = ExecutionSignature.For<BoundedRealVectorSearchSpace, TestFunctionProblem, PopulationState<RealVector>>();

        string schema = catalog.ToJsonSchema<IAlgorithm<RealVector>>(execution);

        var settings = JsonNode.Parse(schema)!["$defs"]!["GeneticAlgorithm"]!["properties"]!["parameters"]!;
        settings["required"]!.AsArray().Select(name => name!.GetValue<string>()).ShouldBe(["Creator", "Crossover", "Mutator"]);
        settings["properties"]!.AsObject().ContainsKey("PopulationSize").ShouldBeTrue();
    }

    [Fact]
    public void OfferEveryAlgorithmThatCanSolveAProblem()
    {
        var catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);
        var problem = ProblemSignature.For<BoundedRealVectorSearchSpace, TestFunctionProblem>();

        var algorithms = catalog.FindCompatible(typeof(IAlgorithm<RealVector>), problem)
            .Where(match => match.Compatibility != ConfigurationCompatibility.Incompatible)
            .Select(match => match.Description.Id);
        string schema = catalog.ToJsonSchema<IAlgorithm<RealVector>>(problem);

        new[] { "CMAEvolutionStrategy", "GeneticAlgorithm", "OffspringSelectionGeneticAlgorithm" }.ShouldBeSubsetOf(algorithms);
        JsonNode.Parse(schema)!["$defs"]!.AsObject().ContainsKey("CMAEvolutionStrategy").ShouldBeTrue();
    }
}
