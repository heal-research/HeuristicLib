using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Tests.TestSupport;
using static HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Tests.Configuration;

public class ConfigurationDocumentTests
{
    [Fact]
    public void AuthorNestedSettingsBeforeTheTypeIsInstalled()
    {
        var draft = new ConfigurationDocument(new ConfigurationDefinition("GeneticAlgorithm",
        [
            ("PopulationSize", 100),
            ("Mutator", new ConfigurationDefinition("Vendor.Mutation",
            [
                ("FutureOption", new ConfigurationValue.Data([("type", "custom"), ("enabled", true)])),
                ("MutationStrength", 0.1)
            ]))
        ]));

        var opened = ConfigurationJson.Read(ConfigurationJson.Write(draft));
        var edited = opened.WithParameterValue("Mutator.MutationStrength", 0.05)
            .WithParameterValue("Mutator.Positions", 1);

        edited.GetParameterValue("Mutator.FutureOption").ShouldBe(draft.GetParameterValue("Mutator.FutureOption"));
        edited.GetParameterValue("Mutator.MutationStrength").ShouldBe(new Real(0.05));
        edited.GetParameterValue("Mutator.Positions").ShouldBe(new Integer(1));
        opened.GetParameterValue("Mutator.MutationStrength").ShouldBe(new Real(0.1));
        Should.Throw<KeyNotFoundException>(() => opened.GetParameterValue("Mutator.Positions"));
        edited.ValidateReferences().IsValid.ShouldBeTrue();
    }

    [Fact]
    public void AbsentExplicitNullAndAnExplicitLimitRemainDistinct()
    {
        var draft = new ConfigurationDocument(new ConfigurationDefinition("GeneticAlgorithm"));
        var disabled = draft.WithParameterValue("MaximumGenerations", Null);
        var limited = disabled.WithParameterValue("MaximumGenerations", 5);

        draft.Root.Parameters.ContainsKey("MaximumGenerations").ShouldBeFalse();
        ConfigurationJson.Read(ConfigurationJson.Write(disabled)).GetParameterValue("MaximumGenerations").ShouldBeSameAs(Null);
        limited.GetParameterValue("MaximumGenerations").ShouldBe(new Integer(5));
        limited.WithoutParameterValue("MaximumGenerations").ShouldBe(draft);
    }

    [Fact]
    public void ReplacingPositiveZeroWithNegativeZeroSurvivesAnImmutableUpdate()
    {
        var original = new ConfigurationDocument(new ConfigurationDefinition("T", [("Value", 0.0)]));
        var edited = original.WithParameterValue("Value", -0.0);
        var reopened = ConfigurationJson.Read(ConfigurationJson.Write(edited));

        double.IsNegative(reopened.GetParameterValue("Value").ShouldBeOfType<Real>().Value).ShouldBeTrue();
        double.IsNegative(original.GetParameterValue("Value").ShouldBeOfType<Real>().Value).ShouldBeFalse();
    }

    [Fact]
    public void SharedTargetsAndExplicitExecutorSharingAreIndependent()
    {
        var cycle = Cycle();
        var sharing = new ConfigurationDocument(new ConfigurationDefinition("SharingAlgorithm",
        [
            ("ChildAlgorithm", cycle.Root),
            ("Shared", new Sequence([new Reference("mutation")]))
        ]), cycle.Definitions);
        var edited = sharing.WithParameterValue("ChildAlgorithm.Algorithms[1].Mutator.MutationStrength", 0.3);
        var reopened = ConfigurationJson.Read(ConfigurationJson.Write(edited));

        reopened.GetParameterValue("Shared[0]").ShouldBe(new Reference("mutation"));
        reopened.GetParameterValue("ChildAlgorithm.Algorithms[0].Mutator.MutationStrength").ShouldBe(new Real(0.3));
        cycle.Root.Parameters.ContainsKey("Shared").ShouldBeFalse();
    }

    private static ConfigurationDocument Cycle()
    {
        var mutation = new ConfigurationDefinition("RealVector.GaussianMutator", [("MutationStrength", 0.1)]);
        var algorithm = new ConfigurationDefinition("GeneticAlgorithm", [("Mutator", new Reference("mutation"))]);
        return new ConfigurationDocument(new ConfigurationDefinition("CycleAlgorithm",
        [
            ("Algorithms", new Sequence([algorithm, algorithm, new Reference("other")]))
        ]),
        [
            ("mutation", mutation),
            ("other", new ConfigurationDefinition("GeneticAlgorithm", [("Mutator", mutation)]))
        ]);
    }

    [Fact]
    public void EditingThroughAReferenceChangesTheTargetEvenInsideAList()
    {
        var original = Cycle();
        var edited = original.WithParameterValue("Algorithms[0].Mutator.MutationStrength", 0.25);

        edited.GetParameterValue("Algorithms[1].Mutator.MutationStrength").ShouldBe(new Real(0.25));
        edited.GetParameterValue("Algorithms[2].Mutator.MutationStrength").ShouldBe(new Real(0.1));
        edited.GetParameterValue("Algorithms[0].Mutator").ShouldBe(new Reference("mutation"));
        original.GetParameterValue("Algorithms[0].Mutator.MutationStrength").ShouldBe(new Real(0.1));
        edited.ValidateReferences().IsValid.ShouldBeTrue();
    }

    [Fact]
    public void ReplacingALinkEditsOnlyItsSlotEvenWhenInlineValuesWereReused()
    {
        var changed = Cycle().WithParameterValue("Algorithms[0].Mutator", new ConfigurationDefinition("OtherMutator"))
            .WithParameterValue("Algorithms[2].Mutator.MutationStrength", 0.2);

        changed.GetParameterValue("Algorithms[0].Mutator").ShouldBe(new ConfigurationDefinition("OtherMutator"));
        changed.GetParameterValue("Algorithms[1].Mutator").ShouldBe(new Reference("mutation"));
        changed.Definitions["other"].Parameters["Mutator"].ShouldBe(
            new ConfigurationDefinition("RealVector.GaussianMutator", [("MutationStrength", 0.2)]));
        changed.WithoutParameterValue("Algorithms[1]").GetParameterValue("Algorithms[1]").ShouldBe(new Reference("other"));
    }

    [Fact]
    public void EditingAcrossTwoReferencesKeepsBothLinksAndUpdatesOnlyTheLastDefinition()
    {
        var draft = Cycle().WithParameterValue("Algorithms[2].Mutator", new Reference("mutation"));
        var changed = draft.WithoutParameterValue("Algorithms[2].Mutator.MutationStrength");

        changed.GetParameterValue("Algorithms[2]").ShouldBe(new Reference("other"));
        changed.Definitions["other"].Parameters["Mutator"].ShouldBe(new Reference("mutation"));
        changed.Definitions["mutation"].Parameters.Count.ShouldBe(0);
    }

    [Fact]
    public void MissingLinksSurviveReadingAndCanBeRepairedWithoutRewritingTheRoot()
    {
        var broken = Cycle().WithoutDefinition("mutation");
        var reopened = ConfigurationJson.Read(ConfigurationJson.Write(broken));

        var errors = reopened.ValidateReferences().Diagnostics;
        errors.Select(d => d.Path).Order().ShouldBe(["root.Algorithms[0].Mutator", "root.Algorithms[1].Mutator"]);
        Should.Throw<KeyNotFoundException>(() => reopened.GetParameterValue("Algorithms[0].Mutator.Positions"))
            .Message.ShouldContain("mutation");
        reopened.WithDefinition("mutation", new ConfigurationDefinition("NewMutator")).ValidateReferences().IsValid.ShouldBeTrue();
    }

    [Fact]
    public void UnusedDefinitionsAreCheckedForCyclesAndDanglingLinksInStructuredValues()
    {
        var document = Cycle()
            .WithDefinition("a", new ConfigurationDefinition("A", [("Next", new Reference("b"))]))
            .WithDefinition("b", new ConfigurationDefinition("B", [("Next", new Reference("a"))]))
            .WithDefinition("unused", new ConfigurationDefinition("Unknown", [("Field", new ConfigurationValue.Data([("nested", new Reference("missing"))]))]));

        var errors = document.ValidateReferences().Diagnostics;
        errors.Count.ShouldBe(2);
        errors.ShouldContain(e => e.Code == ConfigurationCodes.CyclicReference && e.Message.Contains("Cyclic") && e.Path.EndsWith(".Next"));
        errors.ShouldContain(e => e.Code == ConfigurationCodes.MissingReference && e.Path == "definitions[\"unused\"].Field[\"nested\"]" &&
            e.Message.Contains("missing"));
    }

    [Fact]
    public void ACycleIsReportedAtTheReferenceThatClosesIt()
    {
        var unused = new ConfigurationDocument(new ConfigurationDefinition("Root"),
        [
            ("b", new ConfigurationDefinition("B", [("Next", new Reference("a"))])),
            ("a", new ConfigurationDefinition("A", [("Next", new Reference("b"))]))
        ]);
        var used = unused.WithParameterValue("Child", new Reference("b"));

        // Unused definitions are visited by key. The root comes before them and enters the cycle at the other end.
        unused.ValidateReferences().Diagnostics.ShouldHaveSingleItem()
            .ShouldReport(ConfigurationCodes.CyclicReference, "definitions[\"b\"].Next", "Cyclic reference to 'a'.");
        used.ValidateReferences().Diagnostics.ShouldHaveSingleItem()
            .ShouldReport(ConfigurationCodes.CyclicReference, "definitions[\"a\"].Next", "Cyclic reference to 'b'.");
    }

    [Fact]
    public void MissingReferencesAreReportedFromTheRootByOrdinalKeyAndAscendingIndex()
    {
        var missing = new Reference("missing");
        var holder = new ConfigurationDefinition("Holder", [("Next", missing)]);
        var document = new ConfigurationDocument(new ConfigurationDefinition("Root",
        [
            ("b", missing),
            ("a", holder),
            ("B", new Sequence([missing, 1, new ConfigurationValue.Data([("y", missing), ("Z", missing)]), missing]))
        ]),
        [
            ("first", holder),
            ("Second", holder)
        ]);

        var errors = document.ValidateReferences().Diagnostics;

        errors.Select(e => e.Path).ShouldBe(
        [
            "root.B[0]",
            "root.B[2][\"Z\"]",
            "root.B[2][\"y\"]",
            "root.B[3]",
            "root.a.Next",
            "root.b",
            "definitions[\"Second\"].Next",
            "definitions[\"first\"].Next"
        ]);
        errors.ShouldAllBe(e => e.Message == "Missing definition 'missing'.");
    }

    [Theory]
    [InlineData("Algorithms[3]")]
    [InlineData("Algorithms[-1]")]
    [InlineData("Algorithms[0].Mutator.MutationStrength.X")]
    [InlineData("Algorithms[0].Mutator[0]")]
    public void InvalidPathsCannotIntroduceImplicitParentsOrListItems(string path)
    {
        Should.Throw<ArgumentException>(() => Cycle().WithParameterValue(path, 1));
    }
}
