using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems.TestFunctions;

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

    [Fact]
    public void DescribeARequiredChildToAnExternalEditor()
    {
        var catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);
        var description = catalog.Describe("GeneticAlgorithm").ToPortable();
        var input = description.Parameters.Single(parameter => parameter.Key == "Mutator");

        input.Required.ShouldBeTrue();
        input.Participation.ShouldBe(ParameterParticipation.Child);
        input.Shape.ShouldBe(new ParameterShape.Configuration("Mutation"));
        description.ToJson().ShouldContain("\"role\":\"Mutation\"");
    }

    [Fact]
    public void OfferMutatorsBeforeTheRequiredChildrenHaveBeenChosen()
    {
        var catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);
        var draft = new ConfigurationDocument(new ConfigurationDefinition("GeneticAlgorithm"));
        var execution = ExecutionSignature.For<BoundedRealVectorSearchSpace, TestFunctionProblem, PopulationState<RealVector>>();

        var choices = catalog.FindCompatible<IAlgorithm<RealVector>>(draft, "Mutator", execution)
            .Where(match => match.Compatibility != ConfigurationCompatibility.Incompatible)
            .Select(match => match.ToPortable()).ToArray();

        choices.ShouldContain(new PortableConfigurationMatch("RealVector.GaussianMutator", ConfigurationCompatibility.Compatible, null));
        choices.Single(choice => choice.Id == "PipelineMutator").Compatibility.ShouldBe(ConfigurationCompatibility.Conditional);
    }

    [Fact]
    public void CheckAnIncompleteDraftBeforeCallingItsConstructors()
    {
        var catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);
        catalog.Validate().ThrowIfInvalid();
        var draft = new ConfigurationDocument(new ConfigurationDefinition("GeneticAlgorithm"));

        var report = catalog.CheckBuild<IAlgorithm<RealVector>>(draft);

        report.Diagnostics.Select(d => d.Path).ShouldContain("root.Mutator");
    }

    [Fact]
    public void UseAHostSelectedRootContract()
    {
        var catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);
        var rootType = typeof(IAlgorithm<RealVector>);
        var algorithm = GeneticAlgorithm.Create(new UniformDistributedCreator(), new DiscreteCrossover(), new GaussianMutator(1, 0.1));
        var document = catalog.Export(algorithm);

        catalog.CheckBuild(document, rootType).ThrowIfInvalid();
        catalog.Build(document, rootType).ShouldBe(algorithm);
        var matches = catalog.FindCompatible(document, "Mutator", rootType);
        matches.Select(m => m.ToPortable()).ShouldBe(catalog.FindCompatible<IAlgorithm<RealVector>>(document, "Mutator").Select(m => m.ToPortable()));
    }
}
