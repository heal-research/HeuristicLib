using System.Text.Json.Nodes;
using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Problems.TestFunctions;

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
}
