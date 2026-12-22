using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Tests.Consumer;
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

    // Each row breaks one slot of a draft that checks. The report names the slot that Build rejects.
    [Theory]
    [InlineData(Defect.Missing, "Crossover")] // required member
    [InlineData(Defect.Missing, "Mutator.Positions")] // constructor argument without a default
    [InlineData(Defect.UnknownSetting, "Mutator.Strength")]
    [InlineData(Defect.UnknownType, "Selector")]
    [InlineData(Defect.Null, "PopulationSize")]
    [InlineData(Defect.Mismatch, "MutationRate")]
    [InlineData(Defect.MissingReference, "Terminator.Counter")]
    [InlineData(Defect.MisfitReference, "Mutator")]
    public void CheckBuildReportsTheSlotThatBuildRejects(Defect defect, string path)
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

        Check(invalid).Diagnostics.ShouldContain(d => d.Path == $"root.{path}");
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

    // A key with a dot would read as the path of the mutator's own setting.
    [Fact]
    public void AnUnknownKeyThatCannotBeAParameterNameIsReportedOnItsOwner()
    {
        var invalid = new ConfigurationDocument(new ConfigurationDefinition(Draft.Root.Type, Draft.Root.Parameters.SetItem("Mutator.Positions", 1)));

        Check(invalid).Diagnostics.ShouldHaveSingleItem()
            .ShouldBe(new ValidationDiagnostic("root", "unknown setting 'Mutator.Positions' on 'GeneticAlgorithm'."));
    }

    [Fact]
    public void InvalidCoordinatesIdentifyTheirOwnIndices()
    {
        var draft = Draft.WithParameterValue("Creator.Minimum", new Value.Sequence(["bad", 1, Value.Null]));

        Check(draft).Diagnostics.Select(d => d.Path).ShouldBe<string>(["root.Creator.Minimum[0]", "root.Creator.Minimum[2]"]);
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
            .Message.ShouldBe($"Shared[0].Selector: {typeof(TournamentSelector<RealVector>)} is not exposed by this catalog.");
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
        Check(reopened).Diagnostics.ShouldHaveSingleItem().Path.ShouldBe("version");
        Should.Throw<InvalidOperationException>(() => Build(reopened)).Message.ShouldContain("version");
    }

    [Fact]
    public void AReferenceWithoutATypedUseNamesTheUnresolvedDefinition()
    {
        var draft = new ConfigurationDocument(new ConfigurationDefinition("SharingAlgorithm",
        [
            ("ChildAlgorithm", Draft.Root), ("Shared", new Value.Sequence([new Value.Reference("unused")]))
        ]), [("unused", new ConfigurationDefinition("TournamentSelector", [("TournamentSize", 3)]))]);

        Check(draft).Diagnostics.Single().Path.ShouldBe("definitions[unused]");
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
