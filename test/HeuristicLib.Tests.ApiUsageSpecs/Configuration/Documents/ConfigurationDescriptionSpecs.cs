using HEAL.HeuristicLib.Composition;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.Configuration;

public sealed class ConfigurationDescriptionSpecs
{
    [Fact]
    public void InspectAPipelineForTheMutationSlotBeforeCreatingAnAlgorithm()
    {
        var catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);
        var open = catalog.Describe("GeneticAlgorithm");
        var ga = open.Bind<IAlgorithm<RealVector>>();
        var slot = ga.Parameters["Mutator"];
        var pipeline = catalog.Describe("PipelineOperator").Bind(slot.ValueType);
        var children = pipeline.Parameters["ChildOperators"];

        children.IsRequired.ShouldBeTrue();
        children.IsList.ShouldBeTrue();
        children.ValueType.ShouldBe(slot.ValueType);
        pipeline.ConfigurationType.ShouldBe(typeof(PipelineOperator<Mutation, RealVector>));
    }

    // The description marks the child slot. The catalog decides which candidates can fill it.
    [Fact]
    public void DescribeARequiredChildToAnExternalEditor()
    {
        var catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);
        var description = catalog.Describe("GeneticAlgorithm");
        var input = description.Parameters["Mutator"];

        input.Description.ShouldBe("Mutates offspring, each with the probability `MutationRate`.");
        input.IsRequired.ShouldBeTrue();
        input.Participation.ShouldBe(ParameterParticipation.Child);
        input.Shape.ShouldBe(new ParameterShape.Configuration());
        // The editor receives the same facts as JSON.
        description.ToJson().ShouldContain(
            """{"key":"Mutator","description":"Mutates offspring, each with the probability \u0060MutationRate\u0060.","required":true,"nullable":false,"participation":"child","shape":{"kind":"configuration"}}""");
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
        var pipeline = choices.Single(choice => choice.Id == "PipelineOperator");
        pipeline.Compatibility.ShouldBe(ConfigurationCompatibility.Conditional);
        pipeline.Reason.ShouldNotBeNull().Code.ShouldBe(ConfigurationCodes.ChildrenRequired);
    }

    // A service answers a client outside .NET with the findings of a draft and the candidates for one of its slots.
    [Fact]
    public void SendTheFindingsAndCandidatesOfADraftToAnExternalClient()
    {
        var catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);
        var draft = new ConfigurationDocument(new ConfigurationDefinition("GeneticAlgorithm"));

        var report = catalog.CheckBuild<IAlgorithm<RealVector>>(draft).ToJson();
        var candidates = catalog.FindCompatible<IAlgorithm<RealVector>>(draft, "Mutator")
            .Where(match => match.Compatibility != ConfigurationCompatibility.Incompatible)
            .ToJson();

        report.ShouldContain(
            """{"code":"missing-input","location":[{"name":"root"},{"name":"Mutator"}],"path":"root.Mutator","message":"missing required setting."}""");
        candidates.ShouldContain(
            """{"id":"RealVector.GaussianMutator","compatibility":"conditional","reason":{"code":"execution-unknown","message":"Execution requirements remain unchecked."}}""");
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

    // An editor acts on each finding by its code and follows its segments to the input, also inside a shared definition
    // whose identifier contains a dot.
    [Fact]
    public void LocateAndClassifyTheFindingsOfADraftInAnEditor()
    {
        var catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);
        var draft = new ConfigurationDocument(new ConfigurationDefinition("GeneticAlgorithm",
            [("Mutator", new ConfigurationValue.Reference("mutation.v2"))]))
            .WithDefinition("mutation.v2", new ConfigurationDefinition("RealVector.GaussianMutator",
                [("Positions", 1), ("MutationStrength", "strong")]));

        var report = catalog.CheckBuild<IAlgorithm<RealVector>>(draft);

        var missing = report.Diagnostics.Where(diagnostic => diagnostic.Code == ConfigurationCodes.MissingInput)
            .Select(diagnostic => diagnostic.Location.Segments[^1]).ToArray();
        missing.ShouldContain(new ValidationSegment.Name("Creator"));
        missing.ShouldContain(new ValidationSegment.Name("Crossover"));
        var invalid = report.Diagnostics.Single(diagnostic => diagnostic.Code == ConfigurationCodes.InvalidValue);
        invalid.Location.Segments.ShouldBe([
            new ValidationSegment.Name("definitions"), new ValidationSegment.Key("mutation.v2"), new ValidationSegment.Name("MutationStrength")]);
        invalid.Path.ShouldBe("definitions[\"mutation.v2\"].MutationStrength");
        invalid.Message.ShouldBe("expected a real number.");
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
