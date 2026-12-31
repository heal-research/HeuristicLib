using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.Tests.TestSupport;
using Value = HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Tests.Configuration;

// A document can share a configuration on every level, so few definitions can describe very many configurations.
// A report on a long document stays short enough to read and send.
public sealed class ConfigurationSizeTests
{
    private const string TooLarge =
        "describes more than 10000 configurations, counting a shared one at each of its places. Share fewer composed configurations.";

    private static readonly ConfigurationCatalog Catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);

    private static readonly ConfigurationDefinition Leaf = new("RealVector.GaussianMutator", [("Positions", 1), ("MutationStrength", 0.1)]);

    // The root and 99 or 101 places of a pipeline with 100 leaves make 10,000 or 10,202 configurations. A query leaves out one place.
    [Theory]
    [InlineData(99, true)]
    [InlineData(101, false)]
    public void ASharedConfigurationCountsAtEachOfItsPlaces(int places, bool permitted)
    {
        var document = new ConfigurationDocument(Pipeline(Enumerable.Repeat<Value>(new Value.Reference("inner"), places)),
            [("inner", Pipeline(Enumerable.Repeat<Value>(new Value.Reference("leaf"), 100))), ("leaf", Leaf)]);

        var findings = Check(document).Diagnostics;

        if (permitted)
        {
            findings.ShouldBeEmpty();
            return;
        }
        findings.ShouldHaveSingleItem().ShouldReport(ConfigurationCodes.ExcessiveSize, "root", TooLarge);
        Should.Throw<InvalidOperationException>(() => Catalog.Build<IOperator<Mutation, RealVector>>(document)).Message.ShouldContain(TooLarge);
        Should.Throw<InvalidOperationException>(() => Catalog.FindCompatible<IOperator<Mutation, RealVector>>(document, "ChildOperators[0]"))
            .Message.ShouldContain(TooLarge);
    }

    // The root and 99 places of 101 configurations make 10,000. One more mutator exceeds the limit.
    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void TheLimitItselfIsPermitted(int more, bool permitted)
    {
        var document = new ConfigurationDocument(
            Pipeline([.. Enumerable.Repeat<Value>(new Value.Reference("inner"), 99), .. Enumerable.Repeat<Value>(Leaf, more)]),
            [("inner", Pipeline(Enumerable.Repeat<Value>(Leaf, 100)))]);

        Check(document).IsValid.ShouldBe(permitted);
    }

    // The query leaves out the child that it asks for. A missing or cyclic definition does not turn the limit off.
    [Theory]
    [InlineData(null)]
    [InlineData("missing")]
    [InlineData("cyclic")]
    public void AQueryCountsTheRestOfADraft(string? brokenReference)
    {
        Should.NotThrow(() => Query(10_000));
        Should.Throw<InvalidOperationException>(() => Query(10_001)).Message.ShouldContain(TooLarge);

        void Query(int leaves)
        {
            var children = Enumerable.Repeat<Value>(Leaf, leaves);
            if (brokenReference is not null)
                children = children.Append(new Value.Reference(brokenReference));
            var document = new ConfigurationDocument(Pipeline(children));
            if (brokenReference == "cyclic")
                document = document.WithDefinition("cyclic", Pipeline([new Value.Reference("cyclic")]));
            Catalog.FindCompatible<IOperator<Mutation, RealVector>>(document, "ChildOperators[0]");
        }
    }

    [Fact]
    public void ExportReportsAGraphThatCouldNotBeBuiltAgain()
    {
        IOperator<Mutation, RealVector> mutator = new GaussianMutator(1, 0.1);
        for (var level = 0; level < 14; level++)
            mutator = PipelineOperator.Create(mutator, mutator);

        Catalog.CheckExport(mutator).Diagnostics.ShouldHaveSingleItem().ShouldReport(ConfigurationCodes.ExcessiveSize, "", TooLarge);
        Should.Throw<InvalidOperationException>(() => Catalog.Export(mutator)).Message.ShouldBe($"root: {TooLarge}");
    }

    [Fact]
    public void AReportListsAThousandFindingsAndCountsTheOthers()
    {
        var document = new ConfigurationDocument(Pipeline(Enumerable.Repeat<Value>(3, 1_002)));

        var report = Check(document);

        report.Diagnostics.Count.ShouldBe(1_001);
        report.Diagnostics[999].Path.ShouldBe("root.ChildOperators[999]");
        report.Diagnostics[1_000].ShouldReport(ValidationCodes.OmittedFindings, "", "The report is too long. Findings left out: 2.");
        Should.Throw<InvalidOperationException>(() => Catalog.Build<IOperator<Mutation, RealVector>>(document)).Message
            .ShouldEndWith("  - The report is too long. Findings left out: 2.");
        Check(new ConfigurationDocument(Pipeline(Enumerable.Repeat<Value>(3, 1_000)))).Diagnostics.Count.ShouldBe(1_000);
    }

    [Fact]
    public void MissingReferencesAreReportedUpToTheSameNumber()
    {
        var document = new ConfigurationDocument(Pipeline(Enumerable.Repeat<Value>(new Value.Reference("missing"), 1_001)));

        document.ValidateReferences().Diagnostics[^1].ShouldReport(ValidationCodes.OmittedFindings, "", "The report is too long. Findings left out: 1.");
    }

    private static ValidationReport Check(ConfigurationDocument document) => Catalog.CheckBuild<IOperator<Mutation, RealVector>>(document);

    private static ConfigurationDefinition Pipeline(IEnumerable<Value> children) => new("PipelineOperator", [("ChildOperators", new Value.Sequence([.. children]))]);
}
