using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.Tests.Consumer;
using HEAL.HeuristicLib.Tests.TestSupport;
using Value = HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Tests.Configuration;

// Check a document against a root slot before building it. The check constructs nothing.
public sealed class BuildReportTests
{
    private static readonly ConfigurationCatalog Catalog =
        ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly, typeof(LoggedAlgorithm<,>).Assembly)
            .Where((_, type) => type.Assembly == typeof(GeneticAlgorithm<>).Assembly || type == typeof(LoggedAlgorithm<,>));

    private static readonly ConfigurationDocument Draft = new(new ConfigurationDefinition("GeneticAlgorithm",
    [
        ("Creator", new ConfigurationDefinition("RealVector.UniformDistributedCreator")),
        ("Crossover", new ConfigurationDefinition("RealVector.DiscreteCrossover")),
        ("Mutator", new ConfigurationDefinition("RealVector.GaussianMutator", [("Positions", 1), ("MutationStrength", 0.1)])),
        ("Terminator", new ConfigurationDefinition("AfterOperatorCountTerminator",
        [
            ("Counter", new ConfigurationDefinition("Counter")), ("MaximumCount", 3)
        ]))
    ]));

    // Each row breaks one slot of a draft that checks. The report names the slot that Build rejects and classifies the defect.
    [Theory]
    [InlineData(Defect.Missing, "Crossover", ConfigurationCodes.MissingInput)] // required member
    [InlineData(Defect.Missing, "Mutator.Positions", ConfigurationCodes.MissingInput)] // constructor argument without a default
    [InlineData(Defect.UnknownSetting, "Mutator.Strength", ConfigurationCodes.UnknownInput)]
    [InlineData(Defect.UnknownType, "Selector", ConfigurationCodes.UnknownConfiguration)]
    [InlineData(Defect.Null, "PopulationSize", ConfigurationCodes.InvalidValue)]
    [InlineData(Defect.Mismatch, "MutationRate", ConfigurationCodes.InvalidValue)]
    [InlineData(Defect.Mismatch, "Crossover", ConfigurationCodes.InvalidValue)] // text in a child slot
    [InlineData(Defect.MissingReference, "Terminator.Counter", ConfigurationCodes.MissingReference)]
    [InlineData(Defect.MisfitReference, "Mutator", ConfigurationCodes.IncompatibleType)]
    public void CheckBuildReportsTheSlotThatBuildRejects(Defect defect, string path, string code)
    {
        Check(Draft).Diagnostics.ShouldBeEmpty();
        var invalid = defect switch
        {
            Defect.Missing => Draft.WithoutParameterValue(path),
            Defect.UnknownSetting => Draft.WithParameterValue(path, 0.1),
            Defect.UnknownType => Draft.WithParameterValue(path, new ConfigurationDefinition("Vendor.Roulette")),
            Defect.Null => Draft.WithParameterValue(path, Value.Null),
            Defect.Mismatch => Draft.WithParameterValue(path, "high"),
            Defect.MissingReference => Draft.WithParameterValue(path, new Value.Reference("missing")),
            _ => Draft.WithDefinition("counter", new ConfigurationDefinition("Counter"))
                .WithParameterValue(path, new Value.Reference("counter"))
        };

        Check(invalid).Diagnostics.ShouldContain(d => d.Path == $"root.{path}" && d.Code == code);
        Should.Throw<InvalidOperationException>(() => Build(invalid)).Message.ShouldContain(path);
    }

    [Fact]
    public void CheckBuildListsEveryDefectAtOnce()
    {
        string[] paths = ["Crossover", "Mutator.Strength", "PopulationSize"];
        var invalid = Draft.WithoutParameterValue(paths[0])
            .WithParameterValue(paths[1], 0.1)
            .WithParameterValue(paths[2], Value.Null);

        var report = Check(invalid);

        report.Diagnostics.Select(d => d.Path).ShouldBe<string>(paths.Select(path => $"root.{path}"), ignoreOrder: true);
    }

    [Fact]
    public void UnknownSettingsAreReportedInOrdinalOrder()
    {
        // Ordinal order puts uppercase letters first.
        string[] names = ["B", "D", "Z", "a", "c", "e"];
        var invalid = names.Aggregate(Draft, (draft, name) => draft.WithParameterValue($"Mutator.{name}", 1));

        Check(invalid).Diagnostics.Select(d => d.Path).ShouldBe<string>(names.Select(name => $"root.Mutator.{name}"));
    }

    // A name without its prefix is not accepted, because another assembly can declare an operator with the same name.
    [Fact]
    public void ANameWithoutItsPrefixIsReportedWithTheIdentifiersThatFitTheSlot()
    {
        var crossover = new ConfigurationDefinition("DiscreteCrossover");
        var inline = Draft.WithParameterValue("Crossover", crossover);
        var referenced = Draft.WithDefinition("x", crossover).WithParameterValue("Crossover", new Value.Reference("x"));

        // IntegerVector.DiscreteCrossover does not fit an algorithm over real vectors.
        Check(inline).Diagnostics.ShouldHaveSingleItem().Message.ShouldBe("Unknown configuration 'DiscreteCrossover'. Use 'RealVector.DiscreteCrossover'.");
        Check(referenced).Diagnostics.ShouldHaveSingleItem().Message.ShouldBe("Unknown configuration 'DiscreteCrossover'. Use 'RealVector.DiscreteCrossover'.");
        Catalog.CheckBuild<IConfigurationNode>(new ConfigurationDocument(crossover)).Diagnostics.ShouldHaveSingleItem().Message
            .ShouldBe("Unknown configuration 'DiscreteCrossover'. Use 'IntegerVector.DiscreteCrossover' or 'RealVector.DiscreteCrossover'.");
        Check(Draft.WithParameterValue("Crossover", new ConfigurationDefinition("Crossover"))).Diagnostics.ShouldHaveSingleItem().Message
            .ShouldBe("Unknown configuration 'Crossover'.");
    }

    // The key stays one name, so it does not read as the path of the mutator's own setting.
    [Fact]
    public void AnUnknownKeyWithADotKeepsItsName()
    {
        var invalid = new ConfigurationDocument(new ConfigurationDefinition(Draft.Root.Type, Draft.Root.Parameters.SetItem("Mutator.Positions", 1)));

        var unknown = Check(invalid).Diagnostics.ShouldHaveSingleItem();

        unknown.Location.Segments.ShouldBe([new ValidationSegment.Name("root"), new ValidationSegment.Name("Mutator.Positions")]);
        unknown.ShouldReport(ConfigurationCodes.UnknownInput, "root.\"Mutator.Positions\"", "unknown setting on 'GeneticAlgorithm'.");
    }

    [Fact]
    public void InvalidCoordinatesIdentifyTheirOwnIndices()
    {
        var draft = Draft.WithParameterValue("Creator.Minimum", new Value.Sequence(["bad", 1, Value.Null]));

        Check(draft).Diagnostics.Select(d => d.Path).ShouldBe<string>(["root.Creator.Minimum[0]", "root.Creator.Minimum[2]"]);
    }

    [Fact]
    public void AChildListNeedsConfigurationsInAList()
    {
        var pipeline = new ConfigurationDefinition("PipelineMutator", [("ChildOperators", Draft.Root)]);

        Check(Draft.WithParameterValue("Mutator", pipeline)).Diagnostics.ShouldHaveSingleItem()
            .ShouldReport(ConfigurationCodes.InvalidValue, "root.Mutator.ChildOperators", "expected a configuration list.");
        Check(Draft.WithParameterValue("Mutator", pipeline).WithParameterValue("Mutator.ChildOperators", new Value.Sequence([3]))).Diagnostics
            .ShouldHaveSingleItem().ShouldReport(ConfigurationCodes.InvalidValue, "root.Mutator.ChildOperators[0]", "expected a configuration.");
    }

    [Fact]
    public void OnlyBuildRunsTheConstructorThatRejectsAnEmptySharedList()
    {
        var document = new ConfigurationDocument(new ConfigurationDefinition("SharingAlgorithm",
        [
            ("ChildAlgorithm", Draft.Root), ("Shared", new Value.Sequence([]))
        ]));

        Check(document).Diagnostics.ShouldBeEmpty();
        Should.Throw<InvalidOperationException>(() => Build(document))
            .Message.ShouldContain("At least one configuration must be shared");
    }

    // The algorithm occurs only in the reference list, so no walk along the children reaches its default selector.
    [Fact]
    public void AnExcludedDefaultChildIsRejectedAlsoBehindAReferenceList()
    {
        var restricted = Catalog.Where((_, type) => type != typeof(TournamentSelector<>));
        var document = new ConfigurationDocument(new ConfigurationDefinition("SharingAlgorithm",
        [
            ("ChildAlgorithm", new ConfigurationDefinition("CycleAlgorithm", [("Algorithms", new Value.Sequence([]))])),
            ("Shared", new Value.Sequence([new Value.Reference("ga")]))
        ]), [("ga", Draft.Root)]);

        restricted.CheckBuild<SharingAlgorithm<RealVector, PopulationState<RealVector>>>(document).Diagnostics.ShouldBeEmpty();
        Should.Throw<InvalidOperationException>(() => restricted.Build<SharingAlgorithm<RealVector, PopulationState<RealVector>>>(document))
            .Message.ShouldBe("Shared[0].Selector: TournamentSelector<RealVector> is not exposed by this catalog.");
        Catalog.Build<SharingAlgorithm<RealVector, PopulationState<RealVector>>>(document).Shared.ShouldHaveSingleItem();
    }

    [Fact]
    public void ADocumentOfAnUnsupportedVersionStaysEditableButDoesNotBuild()
    {
        var edited = new ConfigurationDocument(Draft.Root, version: 2).WithParameterValue("PopulationSize", 12);
        var reopened = ConfigurationJson.Read(ConfigurationJson.Write(edited));

        reopened.ShouldBe(edited);
        reopened.Version.ShouldBe(2);
        // The same content under the current version builds.
        Check(new ConfigurationDocument(reopened.Root)).Diagnostics.ShouldBeEmpty();
        var version = Check(reopened).Diagnostics.ShouldHaveSingleItem();
        (version.Code, version.Path).ShouldBe((ConfigurationCodes.UnsupportedVersion, "version"));
        Should.Throw<InvalidOperationException>(() => Build(reopened)).Message.ShouldContain("version");
    }

    [Fact]
    public void AReferenceWithoutATypedUseNamesTheUnresolvedDefinition()
    {
        var draft = new ConfigurationDocument(new ConfigurationDefinition("SharingAlgorithm",
        [
            ("ChildAlgorithm", Draft.Root), ("Shared", new Value.Sequence([new Value.Reference("unused")]))
        ]), [("unused", new ConfigurationDefinition("TournamentSelector", [("TournamentSize", 3)]))]);

        var unresolved = Check(draft).Diagnostics.Single();
        unresolved.Code.ShouldBe(ConfigurationCodes.UnresolvedType);
        unresolved.Location.Segments.ShouldBe([new ValidationSegment.Name("definitions"), new ValidationSegment.Key("unused")]);
    }

    [Fact]
    public void ACycleKeepsSharingTheGenericSelectorAndEvaluatorOfItsAlgorithms()
    {
        var ga = Algorithm();
        var sharing = CycleAlgorithm.Create(ga, ga with { PopulationSize = 12 }).Sharing(ga.Selector, ga.Evaluator);

        var loaded = RoundTrip(sharing);

        loaded.Shared[0].ShouldBeSameAs(loaded.GetParameterValue("ChildAlgorithm.Algorithms[0].Selector"));
        loaded.Shared[0].ShouldBeSameAs(loaded.GetParameterValue("ChildAlgorithm.Algorithms[1].Selector"));
        loaded.Shared[1].ShouldBeSameAs(loaded.GetParameterValue("ChildAlgorithm.Algorithms[0].Evaluator"));
        loaded.Shared[1].ShouldBeSameAs(loaded.GetParameterValue("ChildAlgorithm.Algorithms[1].Evaluator"));
    }

    [Fact]
    public void ACycleKeepsSharingAWholeAlgorithmAcrossItsTurns()
    {
        var ga = Algorithm();

        var loaded = RoundTrip(CycleAlgorithm.Create(ga, ga).Sharing(ga));

        var shared = loaded.Shared.ShouldHaveSingleItem();
        loaded.GetParameterValue("ChildAlgorithm.Algorithms[0]").ShouldBeSameAs(shared);
        loaded.GetParameterValue("ChildAlgorithm.Algorithms[1]").ShouldBeSameAs(shared);
    }

    [Fact]
    public void AConsumerWrapperTakesTheSearchStateOfItsChildAlsoNestedAndListed()
    {
        var ga = Algorithm();
        // The cycle takes its state from its first entry, which takes it through two wrappers.
        var algorithm = Logged(CycleAlgorithm.Create(Logged(Logged(ga)), ga with { PopulationSize = 12 }));
        var document = Catalog.Export(algorithm);

        Check(document).Diagnostics.ShouldBeEmpty();
        Build(document).ShouldBe(algorithm);
    }

    public enum Defect
    {
        Missing,
        UnknownSetting,
        UnknownType,
        Null,
        Mismatch,
        MissingReference,
        MisfitReference
    }

    private static ValidationReport Check(ConfigurationDocument document) => Catalog.CheckBuild<IAlgorithm<RealVector>>(document);

    private static IAlgorithm<RealVector> Build(ConfigurationDocument document) => Catalog.Build<IAlgorithm<RealVector>>(document);

    private static SharingAlgorithm<RealVector, PopulationState<RealVector>> RoundTrip(
        SharingAlgorithm<RealVector, PopulationState<RealVector>> sharing)
    {
        var document = Catalog.Export(sharing);

        Check(document).Diagnostics.ShouldBeEmpty();
        var loaded = Build(document).ShouldBeOfType<SharingAlgorithm<RealVector, PopulationState<RealVector>>>();
        loaded.ShouldBe(sharing);
        return loaded;
    }

    private static LoggedAlgorithm<RealVector, PopulationState<RealVector>> Logged(
        IAlgorithm<RealVector, PopulationState<RealVector>> child)
    {
        return new(child);
    }

    private static GeneticAlgorithm<RealVector> Algorithm()
    {
        return GeneticAlgorithm.Create(new UniformDistributedCreator(), new DiscreteCrossover(), new GaussianMutator(1, 0.1),
            populationSize: 10, maximumGenerations: 4);
    }
}
