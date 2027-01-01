using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;
using HEAL.HeuristicLib.Tests.TestSupport;

namespace HEAL.HeuristicLib.Tests.Configuration;

// Check whether a live graph can be exported. Each problem is reported at its path from the checked root.
public sealed class ExportReportTests
{
    private static readonly ConfigurationCatalog Catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);

    private static readonly ConfigurationCatalog Consumer =
        ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly, typeof(ExportReportTests).Assembly)
            .Where((id, type) => type.Assembly == typeof(GeneticAlgorithm<>).Assembly
                || id.StartsWith("Export.", StringComparison.Ordinal) || id.StartsWith("Variance.", StringComparison.Ordinal));

    [Fact]
    public void ARuntimeTerminatorReportsItsTokenAndItsUnexposedType()
    {
        var algorithm = Algorithm() with { Terminator = new CancellationTokenTerminator<RealVector>(TestContext.Current.CancellationToken) };

        var report = Catalog.CheckExport(algorithm);

        // The token exists only in this process, and the terminator stays out of the shipped catalog.
        report.Diagnostics.Select(diagnostic => (diagnostic.Code, diagnostic.Path)).ShouldBe(
            [(ConfigurationCodes.RuntimeOnly, "Terminator.CancellationToken"), (ConfigurationCodes.UnknownConfiguration, "Terminator")],
            ignoreOrder: true);
    }

    [Fact]
    public void AFilteredMutatorIsReportedOncePerDefinitionAtItsFirstEntry()
    {
        var restricted = Catalog.Where((_, type) => type != typeof(GaussianMutator));
        var repeated = new GaussianMutator(1, 0.1);
        // The equal but separate third mutator is a definition of its own.
        var pipeline = new PipelineOperator<Mutation, RealVector>([repeated, repeated, new GaussianMutator(1, 0.1)]);

        var report = restricted.CheckExport(pipeline);

        Paths(report).ShouldBe<string>(["ChildOperators[0]", "ChildOperators[2]"]);
        Should.Throw<InvalidOperationException>(() => restricted.Export(pipeline)).Message.ShouldStartWith("root.ChildOperators[0]: ");
        Catalog.CheckExport(pipeline).Diagnostics.ShouldBeEmpty();
    }

    [Fact]
    public void ACounterSharedByTwoOwnersIsNoCycle()
    {
        var calls = new Counter();
        var algorithm = Algorithm() with
        {
            Mutator = new GaussianMutator(1, 0.1).Counted(calls),
            Terminator = new AfterOperatorCountTerminator<RealVector>(calls, 3)
        };

        Catalog.CheckExport(algorithm).Diagnostics.ShouldBeEmpty();
    }

    [Fact]
    public void AConfigurationThatContainsItselfIsACycle()
    {
        var node = new SelfReferringNode();
        node.Child = node;

        Consumer.CheckExport(node).Diagnostics.ShouldHaveSingleItem()
            .ShouldReport(ConfigurationCodes.CyclicReference, "Child", "cyclic configuration dependency.");
    }

    [Fact]
    public void AnAlgorithmThatCannotRunCanStillBeSavedForRepair()
    {
        var algorithm = Algorithm() with { PopulationSize = 0 };

        // Run validation rejects the population. Export only asks whether the catalog can represent the graph.
        Paths(algorithm.Validate(new TestFunctionProblem(new SphereFunction(4)))).ShouldContain("PopulationSize");
        Catalog.CheckExport(algorithm).Diagnostics.ShouldBeEmpty();
        Catalog.Build<GeneticAlgorithm<RealVector>>(Catalog.Export(algorithm)).ShouldBe(algorithm);
    }

    [Fact]
    public void ASettingWithoutAConverterIsReportedEvenBelowAnUnexposedOwner()
    {
        var catalog = ConfigurationCatalog.Discover(typeof(GaussianMutator).Assembly, typeof(CoolingOffset).Assembly);
        var mutator = new GaussianMutator(1, 0.5) { MutationStrengthAdaptation = new CoolingOffset(new Temperature(300)) };

        // The diagnostic holds the path, so the reason does not repeat it.
        catalog.CheckExport(mutator).Diagnostics.ShouldHaveSingleItem().ShouldReport(ConfigurationCodes.UnrepresentableValue,
            "MutationStrengthAdaptation.Start", "no portable representation for Temperature.");
        catalog.Where((_, type) => type != typeof(CoolingOffset)).CheckExport(mutator).Diagnostics
            .Select(diagnostic => (diagnostic.Code, diagnostic.Path))
            .ShouldBe([(ConfigurationCodes.UnknownConfiguration, "MutationStrengthAdaptation"),
                (ConfigurationCodes.UnrepresentableValue, "MutationStrengthAdaptation.Start")], ignoreOrder: true);
        catalog.WithConverter(new KelvinConverter()).CheckExport(mutator).Diagnostics.ShouldBeEmpty();
    }

    // The property accepts null, but construction supplies the value through an argument that does not.
    [Fact]
    public void ANullThatConstructionCannotReceiveIsReported()
    {
        var labeled = new LabeledNode();

        Consumer.CheckExport(labeled with { Label = null }).Diagnostics.ShouldHaveSingleItem()
            .ShouldReport(ConfigurationCodes.InvalidValue, "Label", "null is not permitted.");
        Consumer.CheckExport(labeled).Diagnostics.ShouldBeEmpty();
    }

    // The list hides its configurations from walks. The other owner has a problem of its own.
    [Fact]
    public void AListDeclarationThatWalksCannotEnterIsReportedWithTheOtherProblems()
    {
        var report = Consumer.CheckExport(Algorithm().Sharing(new PlainListOwner([]), new LabeledNode { Label = null }));

        report.Diagnostics.Select(diagnostic => (diagnostic.Code, diagnostic.Path)).ShouldBe(
            [(ConfigurationCodes.InvalidDeclaration, "Shared[0]"), (ConfigurationCodes.InvalidValue, "Shared[1].Label")], ignoreOrder: true);
        report.Diagnostics.ShouldContain(diagnostic => diagnostic.Message.StartsWith("Members holds a list of configurations"));
    }

    // Except for semantic choices, a document stores no type arguments. The slots and children must determine each one again.
    public static TheoryData<string, IConfigurationNode, string, string> UnrestoredTypes()
    {
        var text = new GenericVariant<string>();
        var holder = new VariantHolder<string>(new TextVariant());
        return new()
        {
            { "a covariant slot binds a wider argument", new WidthOwner(Wide: text), "Wide",
                "a document would restore GenericVariant<String> as GenericVariant<Object>." },
            { "one instance fills slots of different widths", new WidthOwner(Wide: text, Exact: text), "Wide",
                "a document cannot restore GenericVariant<String>. Its uses require different types: GenericVariant<Object>, GenericVariant<String>." },
            { "the uses disagree although the child determines the type", new WidthOwner(Wide: holder, Exact: holder), "Wide",
                "a document cannot restore VariantHolder<String>. Its uses require different types: VariantHolder<Object>, VariantHolder<String>." },
            { "the slot names a less specific part", new VarianceOwner(Adaptation: new BoxedScale<int>()), "Adaptation",
                "a document cannot restore BoxedScale<Int32>. 'Export.BoxedScale' does not fit IConfigurationNode<IAdaptation>." },
            { "a reference list accepts any configuration", Algorithm().Sharing(new TournamentSelector<RealVector>(2)), "Shared[0]",
                "a document cannot restore TournamentSelector<RealVector>. Cannot infer TCandidate for 'TournamentSelector'." }
        };
    }

    [Theory]
    [MemberData(nameof(UnrestoredTypes), DisableDiscoveryEnumeration = true)]
    public void ATypeArgumentThatADocumentCannotRestoreIsReported(string reason, IConfigurationNode root, string path, string message)
    {
        var finding = Consumer.CheckExport(root).Diagnostics.ShouldHaveSingleItem(reason);

        finding.ShouldReport(ConfigurationCodes.UnrestorableType, path, message);
        Should.Throw<InvalidOperationException>(() => Consumer.Export(root)).Message.ShouldBe($"root.{path}: {message}");
    }

    public static TheoryData<string, IConfigurationNode> RestoredTypes()
    {
        var text = new GenericVariant<string>();
        var algorithm = Algorithm();
        return new()
        {
            { "the host requests the root type", text },
            { "the slot binds the argument exactly", new WidthOwner(Exact: text) },
            { "the wider argument is the actual one", new WidthOwner(Wide: new GenericVariant<object>()) },
            { "a fixed argument fills a covariant slot", new WidthOwner(Wide: new TextVariant()) },
            { "another use determines the listed instance", algorithm.Sharing(algorithm.Selector) },
            { "no child determines the search state of the root", new CycleAlgorithm<RealVector, PopulationState<RealVector>>([]) }
        };
    }

    [Theory]
    [MemberData(nameof(RestoredTypes), DisableDiscoveryEnumeration = true)]
    public void AGraphWhoseTypeArgumentsAreDeterminedRoundtrips(string reason, IConfigurationNode root)
    {
        Consumer.CheckExport(root).Diagnostics.ShouldBeEmpty(reason);
        Consumer.Build(Consumer.Export(root), root.GetType()).ShouldBe(root, reason);
    }

    [Fact]
    public void EachUnrestoredTypeIsReportedOncePerDefinitionAtItsFirstEntry()
    {
        var owner = new WidthOwner(Wide: new GenericVariant<string>());

        // The equal but separate third owner is a definition of its own.
        var report = Consumer.CheckExport(Algorithm().Sharing(owner, owner, new WidthOwner(Wide: new GenericVariant<string>())));

        Paths(report).ShouldBe<string>(["Shared[0].Wide", "Shared[2].Wide"]);
    }

    [Fact]
    public void AnUnrestoredOwnerExplainsTheChildrenItDetermines()
    {
        // The list leaves the outer argument open, and with it the argument of the child.
        var holder = new VariantHolder<string>(new GenericVariant<string>());

        Paths(Consumer.CheckExport(Algorithm().Sharing(holder))).ShouldBe<string>(["Shared[0]"]);
        Consumer.CheckExport(holder).Diagnostics.ShouldBeEmpty();
    }

    private static GeneticAlgorithm<RealVector> Algorithm()
    {
        return GeneticAlgorithm.Create(new UniformDistributedCreator(), new DiscreteCrossover(), new GaussianMutator(1, 0.1),
            populationSize: 10, maximumGenerations: 4);
    }

    private static IEnumerable<string> Paths(ValidationReport report) => report.Diagnostics.Select(diagnostic => diagnostic.Path);
}

// One slot accepts the arguments that the other one binds exactly.
[Configuration("Export.WidthOwner")]
public sealed record WidthOwner(IVariant<object>? Wide = null, IVariant<string>? Exact = null) : IConfigurationNode
{
    public static Parameter<WidthOwner, IVariant<object>?> WideParameter { get; } =
        new(nameof(Wide), static owner => owner.Wide, static (owner, value) => owner with { Wide = value }) { IsNullable = true };

    public static Parameter<WidthOwner, IVariant<string>?> ExactParameter { get; } =
        new(nameof(Exact), static owner => owner.Exact, static (owner, value) => owner with { Exact = value }) { IsNullable = true };

    public static IReadOnlyList<IParameter> Parameters { get; } = [WideParameter, ExactParameter];

    public IReadOnlyList<IParameter> GetParameters() => Parameters;
}

// Only a mutable configuration can contain itself.
[Configuration("Export.SelfReferringNode")]
public sealed class SelfReferringNode : IConfigurationNode
{
    public IConfigurationNode? Child { get; set; }

    public static Parameter<SelfReferringNode, IConfigurationNode?> ChildParameter { get; } =
        new(nameof(Child), static node => node.Child, static (_, value) => new SelfReferringNode { Child = value }) { IsNullable = true };

    public static IReadOnlyList<IParameter> Parameters { get; } = [ChildParameter];

    public IReadOnlyList<IParameter> GetParameters() => Parameters;
}

[Configuration("Export.LabeledNode")]
public sealed record LabeledNode : IConfigurationNode
{
    public LabeledNode(string label = "none")
    {
        Label = label;
    }

    public string? Label { get; init; }

    public static Parameter<LabeledNode, string?> LabelParameter { get; } =
        new(nameof(Label), static node => node.Label, static (node, value) => node with { Label = value }) { IsNullable = true };

    public static IReadOnlyList<IParameter> Parameters { get; } = [LabelParameter];

    public IReadOnlyList<IParameter> GetParameters() => Parameters;
}

public sealed record PlainListOwner(ImmutableList<IConfigurationNode> Members) : IConfigurationNode
{
    public static IReadOnlyList<IParameter> Parameters { get; } =
    [
        new Parameter<PlainListOwner, ImmutableList<IConfigurationNode>>(nameof(Members), static owner => owner.Members, static (owner, value) => owner with { Members = value })
    ];

    public IReadOnlyList<IParameter> GetParameters() => Parameters;
}

[Configuration("Export.VariantHolder")]
public sealed record VariantHolder<T>(IVariant<T> Child) : IVariant<T>
{
    public static Parameter<VariantHolder<T>, IVariant<T>> ChildParameter { get; } =
        new(nameof(Child), static holder => holder.Child, static (holder, value) => holder with { Child = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [ChildParameter];

    public IReadOnlyList<IParameter> GetParameters() => Parameters;
}

// The argument occurs only in the execution part, which an adaptation slot does not name.
[Configuration("Export.BoxedScale")]
public sealed record BoxedScale<T> : IConfigurationNode<BoxedScale<T>.Part>
{
    public Part CreateExecutionNode(ResolutionScope scope) => new();

    public sealed class Part : IAdaptation
    {
        public double Apply(double baseValue) => baseValue;
    }
}
