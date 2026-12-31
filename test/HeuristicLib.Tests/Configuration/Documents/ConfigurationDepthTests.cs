using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.Tests.TestSupport;
using Value = HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Tests.Configuration;

// A chain of nested configurations is limited before inference, construction or export recurse along it.
// The root is level 1. The cases stay one level around the limit, so a missing check fails a test instead of the process.
public sealed class ConfigurationDepthTests
{
    private const int Maximum = ConfigurationLimits.Depth;

    private static readonly ConfigurationCatalog Catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);

    private static readonly ConfigurationDefinition Leaf = new("RealVector.GaussianMutator", [("Positions", 1), ("MutationStrength", 0.1)]);

    private static readonly string TooDeepPath = "root" + string.Concat(Enumerable.Repeat(".ChildOperators[0]", Maximum));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ADocumentAtTheLimitBuildsAndRoundTrips(bool inline)
    {
        var document = Chain(Maximum, inline);

        Check(document).Diagnostics.ShouldBeEmpty();
        var mutator = Catalog.Build<IOperator<Mutation, RealVector>>(document);

        Catalog.CheckExport(mutator).Diagnostics.ShouldBeEmpty();
        Catalog.Build<IOperator<Mutation, RealVector>>(Catalog.Export(mutator)).ShouldBe(mutator);
    }

    [Fact]
    public void OneLevelMoreIsReportedForInlineAndReferencedChildren()
    {
        Check(Chain(Maximum + 1, inline: true)).Diagnostics.ShouldHaveSingleItem()
            .ShouldReport(ConfigurationCodes.ExcessiveDepth, TooDeepPath, ConfigurationDocument.DepthMessage);

        var referenced = Chain(Maximum + 1, inline: false);
        var finding = Check(referenced).Diagnostics.ShouldHaveSingleItem();
        finding.ShouldReport(ConfigurationCodes.ExcessiveDepth, $"definitions[\"level{Maximum + 1}\"]", ConfigurationDocument.DepthMessage);
        finding.Message.ShouldContain("64");
        Should.Throw<InvalidOperationException>(() => Catalog.Build<IOperator<Mutation, RealVector>>(referenced)).Message.ShouldContain(finding.Path);
    }

    // The root reaches the shared definition first as a direct child. It is the last level or spans the last two.
    [Theory]
    [InlineData(Maximum + 1)]
    [InlineData(Maximum)]
    public void TheLongestChainToASharedDefinitionCounts(int level)
    {
        var child = new Value.Reference($"level{level}");
        var deep = Chain(Maximum + 1, inline: false);
        var shared = new ConfigurationDocument(Pipeline(child, new Value.Reference("level2"), child), deep.Definitions);

        Check(shared).Diagnostics.ShouldHaveSingleItem().Path.ShouldBe($"definitions[\"level{Maximum + 1}\"]");
    }

    [Fact]
    public void RepeatedReferencesOnEveryLevelDoNotMultiplyTheWork()
    {
        // The number of paths doubles per level, while each definition exists once.
        var definitions = Enumerable.Range(2, Maximum - 1).Select(level =>
        {
            var next = new Value.Reference($"level{level + 1}");
            return ($"level{level}", level == Maximum ? Leaf : Pipeline(next, next));
        });
        var document = new ConfigurationDocument(Pipeline(new Value.Reference("level2"), new Value.Reference("level2")), [.. definitions]);

        Check(document).Diagnostics.ShouldHaveSingleItem().Code.ShouldBe(ConfigurationCodes.ExcessiveSize);
    }

    [Fact]
    public void ALongListAtTheEndOfAChainIsSearchedOnce()
    {
        var items = new Value.Sequence([.. Enumerable.Repeat<Value>(0, 10_000)]);
        var chain = Chain(Maximum, inline: false);
        var document = chain.WithDefinition($"level{Maximum}", new ConfigurationDefinition("Unknown", [("Items", items)]));
        var before = GC.GetAllocatedBytesForCurrentThread();

        document.ValidateDepth().Diagnostics.ShouldBeEmpty();

        // One search takes 2 MB, and one for each level of the chain takes 150 MB.
        (GC.GetAllocatedBytesForCurrentThread() - before).ShouldBeLessThan(20_000_000);
    }

    [Fact]
    public void AnUnusedDefinitionIsLimitedLikeABrokenReferenceInOne()
    {
        var unused = new ConfigurationDocument(Leaf).WithDefinition("unused", Chain(Maximum + 1, inline: true).Root);

        Check(unused).Diagnostics.ShouldHaveSingleItem().Path.ShouldStartWith("definitions[\"unused\"].");
    }

    [Fact]
    public void StructuredDataPassesOnTheDepthOfItsOwner()
    {
        // The data adds no level, so a chain in it starts at level 2. Both fields are too deep, and the first key is reported.
        InData(Chain(Maximum - 1, inline: true).Root).ValidateDepth().Diagnostics.ShouldBeEmpty();
        InData(Chain(Maximum, inline: true).Root).ValidateDepth().Diagnostics.ShouldHaveSingleItem().Path
            .ShouldBe("root.Field[\"B\"][0]" + string.Concat(Enumerable.Repeat(".ChildOperators[0]", Maximum - 1)));

        static ConfigurationDocument InData(ConfigurationDefinition child)
        {
            var list = new Value.Sequence([child]);
            return new(new ConfigurationDefinition("Unknown", [("Field", new Value.Data([("a", list), ("B", list)]))]));
        }
    }

    [Fact]
    public void ACycleIsReportedAsACycle()
    {
        var cyclic = new ConfigurationDocument(Pipeline(new Value.Reference("loop"))).WithDefinition("loop", Pipeline(new Value.Reference("loop")));

        Check(cyclic).Diagnostics.ShouldHaveSingleItem().Message.ShouldContain("Cyclic");
    }

    [Fact]
    public void ADraftQueryIsLimitedByWhatRemainsBesideTheReplacedChild()
    {
        var deep = Chain(Maximum + 1, inline: false);
        var beside = new ConfigurationDocument(Pipeline(Leaf, new Value.Reference("level2")), deep.Definitions);

        Should.Throw<InvalidOperationException>(() => Query(beside, "ChildOperators[0]")).Message.ShouldContain(ConfigurationDocument.DepthMessage);
        // The query replaces the inline chain, so its depth does not matter.
        Query(Chain(Maximum + 1, inline: true), "ChildOperators[0]").ShouldNotBeEmpty();
    }

    [Fact]
    public void ADraftQueryWithABrokenReferenceLimitsOnlyInlineNesting()
    {
        var missing = new Value.Reference("missing");
        var referenced = new ConfigurationDocument(Pipeline(Leaf, missing, new Value.Reference("level2")), Chain(Maximum + 1, inline: false).Definitions);
        var nested = new ConfigurationDocument(Pipeline(Leaf, missing, Chain(Maximum, inline: true).Root));

        // Inference does not follow references in such a draft, but it still descends into inline children.
        Query(referenced, "ChildOperators[0]").ShouldNotBeEmpty();
        Should.Throw<InvalidOperationException>(() => Query(nested, "ChildOperators[0]")).Message.ShouldContain(ConfigurationDocument.DepthMessage);
    }

    [Fact]
    public void ExportReportsAGraphThatCouldNotBeBuiltAgain()
    {
        var mutator = Nest(new GaussianMutator(1, 0.1), Maximum);

        var finding = Catalog.CheckExport(mutator).Diagnostics.ShouldHaveSingleItem();

        finding.ShouldReport(ConfigurationCodes.ExcessiveDepth, TooDeepPath["root.".Length..], ConfigurationDocument.DepthMessage);
        Should.Throw<InvalidOperationException>(() => Catalog.Export(mutator)).Message.ShouldStartWith($"{TooDeepPath}: ");
    }

    [Fact]
    public void ExportCountsTheLongestChainToASharedConfiguration()
    {
        // The shared pipeline spans two levels. The first child reaches it at level 2, the second one level too deep.
        var shared = Nest(new GaussianMutator(1, 0.1), 1);
        var mutator = PipelineOperator.Create(shared, Nest(shared, Maximum - 2));

        Catalog.CheckExport(PipelineOperator.Create(shared, Nest(shared, Maximum - 3))).Diagnostics.ShouldBeEmpty();
        Catalog.CheckExport(mutator).Diagnostics.ShouldHaveSingleItem().Path.ShouldStartWith("ChildOperators[1].");
    }

    private static ValidationReport Check(ConfigurationDocument document) => Catalog.CheckBuild<IOperator<Mutation, RealVector>>(document);

    private static ValueArray<ConfigurationMatch> Query(ConfigurationDocument document, string path)
    {
        return Catalog.FindCompatible<IOperator<Mutation, RealVector>>(document, path);
    }

    private static ConfigurationDefinition Pipeline(params ConfigurationValue[] children)
    {
        return new("PipelineOperator", [("ChildOperators", new Value.Sequence([.. children]))]);
    }

    // Pipelines around one leaf, each the only child of the one above. Named definitions are called after their level.
    private static ConfigurationDocument Chain(int depth, bool inline)
    {
        var definitions = new List<(string, ConfigurationDefinition)>();
        var current = Leaf;
        for (var level = depth; level > 1; level--)
        {
            if (!inline)
                definitions.Add(($"level{level}", current));
            current = Pipeline(inline ? current : new Value.Reference($"level{level}"));
        }
        return new ConfigurationDocument(current, [.. definitions]);
    }

    private static IOperator<Mutation, RealVector> Nest(IOperator<Mutation, RealVector> mutator, int pipelines)
    {
        for (var i = 0; i < pipelines; i++)
            mutator = PipelineOperator.Create(mutator);
        return mutator;
    }
}
