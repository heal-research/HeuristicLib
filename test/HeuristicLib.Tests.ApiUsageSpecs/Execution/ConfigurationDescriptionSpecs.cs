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
        children.IsList.ShouldBeTrue();
        children.ValueType.ShouldBe(slot.ValueType);
        pipeline.ConfigurationType.ShouldBe(typeof(PipelineMutator<RealVector>));
    }

    // The description marks the child slot. The catalog decides which candidates can fill it.
    [Fact]
    public void DescribeARequiredChildToAnExternalEditor()
    {
        var catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);
        var description = catalog.Describe("GeneticAlgorithm");
        var input = description.Parameters["Mutator"];

        input.IsRequired.ShouldBeTrue();
        input.Participation.ShouldBe(ParameterParticipation.Child);
        input.Shape.ShouldBe(new ParameterShape.Configuration());
        // The editor receives the same facts as JSON.
        description.ToJson().ShouldContain(
            """{"key":"Mutator","required":true,"nullable":false,"participation":"child","shape":{"kind":"configuration"}}""");
        var draft = new ConfigurationDocument(new ConfigurationDefinition(description.Id));
        var choices = catalog.FindCompatible<IAlgorithm<RealVector>>(draft, input.Name)
            .Select(match => new { match.Description.Id, match.Compatibility, match.Reason }).ToArray();
        choices.ShouldContain(choice => choice.Id == "RealVector.GaussianMutator" && choice.Compatibility != ConfigurationCompatibility.Incompatible);
        choices.Single(choice => choice.Id == "TournamentSelector").Compatibility.ShouldBe(ConfigurationCompatibility.Incompatible);
    }

    [Fact]
    public void OfferMutatorsBeforeTheRequiredChildrenHaveBeenChosen()
    {
        var catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);
        var draft = new ConfigurationDocument(new ConfigurationDefinition("GeneticAlgorithm"));
        var execution = ExecutionSignature.For<BoundedRealVectorSearchSpace, TestFunctionProblem, PopulationState<RealVector>>();

        var choices = catalog.FindCompatible<IAlgorithm<RealVector>>(draft, "Mutator", execution)
            .Where(match => match.Compatibility != ConfigurationCompatibility.Incompatible)
            .Select(match => (match.Description.Id, match.Compatibility, match.Reason)).ToArray();

        choices.ShouldContain(("RealVector.GaussianMutator", ConfigurationCompatibility.Compatible, null));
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
        var candidates = catalog.FindCompatible(rootType);
        candidates.ShouldContain(match => match.Description.Id == "GeneticAlgorithm"
            && match.Compatibility != ConfigurationCompatibility.Incompatible);
        var algorithm = GeneticAlgorithm.Create(new UniformDistributedCreator(), new DiscreteCrossover(), new GaussianMutator(1, 0.1));
        var document = catalog.Export(algorithm);

        catalog.CheckBuild(document, rootType).ThrowIfInvalid();
        catalog.Build(document, rootType).ShouldBe(algorithm);
        var matches = catalog.FindCompatible(document, "Mutator", rootType);
        var typed = catalog.FindCompatible<IAlgorithm<RealVector>>(document, "Mutator");
        matches.Select(match => (match.Description.Id, match.Compatibility, match.Reason))
            .ShouldBe(typed.Select(match => (match.Description.Id, match.Compatibility, match.Reason)));
    }
}
