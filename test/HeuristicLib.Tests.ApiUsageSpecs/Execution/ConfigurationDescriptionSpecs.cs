using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.Execution;

public sealed class ConfigurationDescriptionSpecs
{
    [Fact]
    public void InspectAPipelineForTheMutationSlotBeforeCreatingAnAlgorithm()
    {
        var catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);
        var open = catalog.Describe("GeneticAlgorithm");
        var ga = open.Bind<IAlgorithm<RealVector>>();
        var slot = ga.Parameters["Mutator"];
        var pipeline = catalog.Describe("PipelineMutator").Bind(slot.ValueType);
        var children = pipeline.Parameters["ChildOperators"];

        children.IsRequired.ShouldBeTrue();
        children.ValueType.ShouldBe(slot.ValueType);
        pipeline.ConfigurationType.ShouldBe(typeof(PipelineMutator<RealVector>));
    }
}
