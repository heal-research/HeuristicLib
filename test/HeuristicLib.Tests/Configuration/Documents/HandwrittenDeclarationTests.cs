using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Tests.TestSupport;
using Value = HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Tests.Configuration;

// A handwritten consumer declares what the parameter generator leaves to it, such as references to configurations.
public sealed class HandwrittenDeclarationTests
{
    private static readonly ConfigurationCatalog Catalog =
        ConfigurationCatalog.Discover(typeof(HandwrittenDeclarationTests).Assembly)
            .Where((id, _) => id == "Consumer.FixedOffset" || id.StartsWith("Handwritten.", StringComparison.Ordinal));

    // One definition fills the constructor's list, an init list and an init reference list.
    private static readonly ConfigurationDocument Draft = new ConfigurationDocument(new ConfigurationDefinition("Handwritten.Roster",
    [
        ("Leads", new Value.Sequence([new Value.Reference("shared")])),
        ("Members", new Value.Sequence(
            [new Value.Reference("shared"), new ConfigurationDefinition("Consumer.FixedOffset", [("Offset", 1.5)])])),
        ("Watched", new Value.Sequence([new Value.Reference("shared")]))
    ])).WithDefinition("shared", new ConfigurationDefinition("Consumer.FixedOffset", [("Offset", 0.5)]));

    [Fact]
    public void InitListsBuildWithOneInstancePerDefinition()
    {
        Catalog.CheckBuild<Roster>(Draft).Diagnostics.ShouldBeEmpty();

        var roster = Catalog.Build<Roster>(Draft);

        var shared = roster.Leads.ShouldHaveSingleItem().ShouldBeOfType<ConsumerOffset>();
        shared.Offset.ShouldBe(0.5);
        roster.Members.Count.ShouldBe(2);
        roster.Members[0].ShouldBeSameAs(shared);
        roster.Members[1].ShouldBe(new ConsumerOffset(1.5));
        roster.Watched.ShouldHaveSingleItem().ShouldBeSameAs(shared);
    }

    // The catalog reads what the descriptor says, not only the type it is declared with.
    [Fact]
    public void AConfigurationDeclaredAsDataIsDescribedAsASetting()
    {
        var parameters = Catalog.Describe("Handwritten.Target").Parameters;

        (parameters["Single"].Participation, parameters["Single"].IsList).ShouldBe((ParameterParticipation.Setting, false));
        (parameters["Several"].Participation, parameters["Several"].IsList).ShouldBe((ParameterParticipation.Setting, false));
        (parameters["Children"].Participation, parameters["Children"].IsList).ShouldBe((ParameterParticipation.Child, true));
    }

    // A list of structs holds no children, which the open declaration shows as well as the closed one.
    [Fact]
    public void AListOfStructConfigurationsIsASettingOfAnOpenType()
    {
        var pebbles = Catalog.Describe("Handwritten.Pebbles").Parameters["Items"];

        (pebbles.Participation, pebbles.IsList).ShouldBe((ParameterParticipation.Setting, false));
    }

    // Only a property can mark a required input, so a required field is rejected whether or not a parameter declares it.
    [Theory]
    [InlineData("Handwritten.UndeclaredField")]
    [InlineData("Handwritten.DeclaredField")]
    public void ARequiredFieldIsRejectedAsAnUnsupportedDeclaration(string id)
    {
        const string reason = "Label: required field is unsupported; declare a required property.";
        var draft = new ConfigurationDocument(new ConfigurationDefinition(id));
        var type = Catalog.Types[id];

        Catalog.Where((entry, _) => entry == id).Validate().Diagnostics.ShouldHaveSingleItem()
            .ShouldReport(ConfigurationCodes.InvalidDeclaration, $"[\"{id}\"]", reason);
        Catalog.CheckBuild(draft, type).Diagnostics.ShouldHaveSingleItem()
            .ShouldReport(ConfigurationCodes.InvalidDeclaration, "root", reason);
        Should.Throw<InvalidOperationException>(() => Catalog.Build(draft, type)).Message.ShouldContain(reason);
    }

    // The list initializer runs before the one of the descriptor it holds, so the list holds null.
    [Fact]
    public void AListDeclaredBeforeItsDescriptorIsReported()
    {
        const string id = "Handwritten.EarlyList";
        const string reason = "EarlyList.Parameters contains a null entry. Declare the list after its descriptors";
        var catalog = Catalog.Where((entry, _) => entry == id);

        var invalid = catalog.Validate().Diagnostics.ShouldHaveSingleItem();
        invalid.Path.ShouldBe($"[\"{id}\"]");
        invalid.Message.ShouldStartWith(reason);
        var unsaved = catalog.CheckExport(new EarlyList(1)).Diagnostics.ShouldHaveSingleItem();
        unsaved.Path.ShouldBe("");
        unsaved.Message.ShouldStartWith(reason);
    }

    // The open declaration names its members, so only binding the entry runs the static initializers.
    [Fact]
    public void AGenericListDeclaredBeforeItsDescriptorIsReportedOnceTheEntryIsBound()
    {
        const string id = "Handwritten.EarlyGeneric";
        var catalog = Catalog.Where((entry, _) => entry == id);
        var slot = typeof(EarlyGeneric<int>);

        catalog.Validate().Diagnostics.ShouldBeEmpty();
        var finding = catalog.CheckBuild(new ConfigurationDocument(new ConfigurationDefinition(id, [("Offset", 1)])), slot).Diagnostics.ShouldHaveSingleItem();
        (finding.Code, finding.Path).ShouldBe((ConfigurationCodes.InvalidDeclaration, "root"));
        finding.Message.ShouldStartWith("EarlyGeneric<Int32>.Parameters contains a null entry.");
        catalog.FindCompatible(slot).ShouldHaveSingleItem().Reason
            .ShouldBe(new CompatibilityReason(ConfigurationCodes.InvalidDeclaration, "The bound declaration cannot be described."));
    }

    [Fact]
    public void AnArgumentThatMatchesTwoParametersIsReportedWithTheirNames()
    {
        Catalog.Where((entry, _) => entry == "Handwritten.TwoCases").Validate().Diagnostics.ShouldHaveSingleItem()
            .ShouldReport(ConfigurationCodes.InvalidDeclaration, "[\"Handwritten.TwoCases\"]",
                "Offset: matches 'Offset' and 'OFFSET'. Select one with [ConfigurationArgument].");
    }

    // Export reads GetParameters(), while construction reads the static declarations and the constructor.
    [Fact]
    public void ExportReportsDeclarationsThatConstructionCannotRestore()
    {
        ExportFindings(new Unlisted { Offset = 1 }).ShouldBe(
            [(ConfigurationCodes.InvalidDeclaration, "Leads[0].Offset", "no static Parameters list declares this parameter, so a document cannot restore it.")]);
        ExportFindings(new Omitted { Offset = 1 }).ShouldBe(
            [(ConfigurationCodes.InvalidDeclaration, "Leads[0].Offset", "GetParameters() omits this declared parameter, so its value cannot be saved.")]);
        ExportFindings(new Unmatched(1)).ShouldBe(
            [(ConfigurationCodes.InvalidDeclaration, "Leads[0]", "'Handwritten.Unmatched' needs one unambiguous constructor, found 0.")]);
        ExportFindings(new Throwing()).ShouldBe([(ConfigurationCodes.InvalidDeclaration, "Leads[0]", "no declaration")]);
    }

    [Fact]
    public void AnUndeclaredRuntimeValueIsReportedOnlyAsARuntimeValue()
    {
        ExportFindings(new RuntimeOnly { Callback = () => { } }).ShouldBe(
            [(ConfigurationCodes.RuntimeOnly, "Leads[0].Callback", "runtime-only value. Supply it when starting the run.")]);
    }

    [Fact]
    public void AnUnexposedTypeIsReportedWithoutItsDeclarations()
    {
        Catalog.Where((id, _) => id != "Handwritten.Unmatched").CheckExport(new Unmatched(1)).Diagnostics.ShouldHaveSingleItem()
            .ShouldReport(ConfigurationCodes.UnknownConfiguration, "", "Unmatched is not exposed by this catalog.");
    }

    private static IEnumerable<(string Code, string Path, string Message)> ExportFindings(IConfigurationNode<IAdaptation> node)
    {
        var roster = new Roster([node]);
        var findings = Catalog.CheckExport(roster).Diagnostics
            .Select(finding => (finding.Code, finding.Path, finding.Message)).ToArray();
        Should.Throw<InvalidOperationException>(() => Catalog.Export(roster)).Message.ShouldBe($"root.{findings[0].Path}: {findings[0].Message}");
        return findings;
    }

    [Configuration("Handwritten.Target")]
    public sealed record Target : IConfigurationNode
    {
        public IConfigurationNode? Single { get; init; }

        public ValueArray<IConfigurationNode> Several { get; init; }

        public ValueArray<IConfigurationNode> Children { get; init; }

        public static Parameter<Target, IConfigurationNode?> SingleParameter { get; } =
            new(nameof(Single), static target => target.Single, static (target, value) => target with { Single = value }) { StopsWalk = true, IsNullable = true };

        public static Parameter<Target, ValueArray<IConfigurationNode>> SeveralParameter { get; } =
            new(nameof(Several), static target => target.Several, static (target, value) => target with { Several = value }) { StopsWalk = true };

        public static Parameter<Target, ValueArray<IConfigurationNode>> ChildrenParameter { get; } =
            new(nameof(Children), static target => target.Children, static (target, value) => target with { Children = value });

        public static IReadOnlyList<IParameter> Parameters { get; } = [SingleParameter, SeveralParameter, ChildrenParameter];

        public IReadOnlyList<IParameter> GetParameters() => Parameters;
    }

    public readonly record struct Pebble : IConfigurationNode;

    [Configuration("Handwritten.Pebbles")]
    public sealed record Pebbles<T> : IConfigurationNode<T>
        where T : class, IExecutionNode
    {
        public ValueArray<Pebble> Items { get; init; }

        public static Parameter<Pebbles<T>, ValueArray<Pebble>> ItemsParameter { get; } =
            new(nameof(Items), static pebbles => pebbles.Items, static (pebbles, value) => pebbles with { Items = value }) { StopsWalk = true };

        public static IReadOnlyList<IParameter> Parameters { get; } = [ItemsParameter];

        public IReadOnlyList<IParameter> GetParameters() => Parameters;

        public T CreateExecutionNode(ResolutionScope scope)
        {
            throw new NotSupportedException("Only its description is under test.");
        }
    }

    [Configuration("Handwritten.Roster")]
    public sealed record Roster : IConfigurationNode<IAdaptation>
    {
        public Roster(IReadOnlyList<IConfigurationNode<IAdaptation>> leads)
        {
            Leads = leads.ToValueArray();
        }

        public ValueArray<IConfigurationNode<IAdaptation>> Leads { get; init; }

        public ValueArray<IConfigurationNode<IAdaptation>> Members { get; init; }

        public ValueArray<IConfigurationNode> Watched { get; init; }

        public static Parameter<Roster, ValueArray<IConfigurationNode<IAdaptation>>> LeadsParameter { get; } =
            new(nameof(Leads), static roster => roster.Leads, static (roster, value) => roster with { Leads = value });

        public static Parameter<Roster, ValueArray<IConfigurationNode<IAdaptation>>> MembersParameter { get; } =
            new(nameof(Members), static roster => roster.Members, static (roster, value) => roster with { Members = value });

        public static ReferenceParameter<Roster> WatchedParameter { get; } =
            new(nameof(Watched), static roster => roster.Watched, static (roster, value) => roster with { Watched = value.ToValueArray() });

        public static IReadOnlyList<IParameter> Parameters { get; } = [LeadsParameter, MembersParameter, WatchedParameter];

        public IReadOnlyList<IParameter> GetParameters() => Parameters;

        public IAdaptation CreateExecutionNode(ResolutionScope scope)
        {
            throw new NotSupportedException("Only its construction is under test.");
        }
    }

    [Configuration("Handwritten.EarlyList")]
    public sealed record EarlyList(double Offset) : Adapting
    {
        // The list is deliberately initialized before its descriptor.
        public static IReadOnlyList<IParameter> Parameters { get; } = CreateParameters();

        private static IReadOnlyList<IParameter> CreateParameters() => [OffsetParameter];

        public static Parameter<EarlyList, double> OffsetParameter { get; } =
            new(nameof(Offset), static node => node.Offset, static (node, value) => node with { Offset = value });

        public override IReadOnlyList<IParameter> GetParameters() => Parameters;
    }

    [Configuration("Handwritten.EarlyGeneric")]
    public sealed record EarlyGeneric<T>(T Offset) : Adapting
    {
        // The list is deliberately initialized before its descriptor.
        public static IReadOnlyList<IParameter> Parameters { get; } = CreateParameters();

        private static IReadOnlyList<IParameter> CreateParameters() => [OffsetParameter];

        public static Parameter<EarlyGeneric<T>, T> OffsetParameter { get; } =
            new(nameof(Offset), static node => node.Offset, static (node, value) => node with { Offset = value });

        public override IReadOnlyList<IParameter> GetParameters() => Parameters;
    }

    [Configuration("Handwritten.TwoCases")]
    public sealed record TwoCases(double Offset) : Adapting
    {
        public static IReadOnlyList<IParameter> Parameters { get; } =
        [
            new Parameter<TwoCases, double>("Offset", static node => node.Offset, static (node, value) => node with { Offset = value }),
            new Parameter<TwoCases, double>("OFFSET", static node => node.Offset, static (node, value) => node with { Offset = value })
        ];

        public override IReadOnlyList<IParameter> GetParameters() => Parameters;
    }

    [Configuration("Handwritten.Unlisted")]
    public sealed record Unlisted : Adapting
    {
        public double Offset { get; init; }

        public static Parameter<Unlisted, double> OffsetParameter { get; } =
            new(nameof(Offset), static node => node.Offset, static (node, value) => node with { Offset = value });

        public override IReadOnlyList<IParameter> GetParameters() => [OffsetParameter];
    }

    [Configuration("Handwritten.Omitted")]
    public sealed record Omitted : Adapting
    {
        public double Offset { get; init; }

        public static Parameter<Omitted, double> OffsetParameter { get; } =
            new(nameof(Offset), static node => node.Offset, static (node, value) => node with { Offset = value });

        public static IReadOnlyList<IParameter> Parameters { get; } = [OffsetParameter];

        public override IReadOnlyList<IParameter> GetParameters() => [];
    }

    [Configuration("Handwritten.Unmatched")]
    public sealed record Unmatched : Adapting
    {
        public Unmatched(double distance)
        {
            Offset = distance;
        }

        public double Offset { get; init; }

        public static Parameter<Unmatched, double> OffsetParameter { get; } =
            new(nameof(Offset), static node => node.Offset, static (node, value) => node with { Offset = value });

        public static IReadOnlyList<IParameter> Parameters { get; } = [OffsetParameter];

        public override IReadOnlyList<IParameter> GetParameters() => Parameters;
    }

    [Configuration("Handwritten.Throwing")]
    public sealed record Throwing : Adapting
    {
        public static IReadOnlyList<IParameter> Parameters => throw new InvalidOperationException("no declaration");

        public override IReadOnlyList<IParameter> GetParameters() => Parameters;
    }

    [Configuration("Handwritten.RuntimeOnly")]
    public sealed record RuntimeOnly : Adapting
    {
        public Action? Callback { get; init; }

        public static Parameter<RuntimeOnly, Action?> CallbackParameter { get; } =
            new(nameof(Callback), static node => node.Callback, static (node, value) => node with { Callback = value }) { IsNullable = true };

        public override IReadOnlyList<IParameter> GetParameters() => [CallbackParameter];
    }

    public abstract record Adapting : IConfigurationNode<IAdaptation>
    {
        public abstract IReadOnlyList<IParameter> GetParameters();

        public IAdaptation CreateExecutionNode(ResolutionScope scope)
        {
            throw new NotSupportedException("Only its declarations are under test.");
        }
    }

#pragma warning disable S1104 // The public required fields are the declarations under test.
    [Configuration("Handwritten.UndeclaredField")]
    public sealed record UndeclaredField : IConfigurationNode
    {
        public required string Label;

        public static IReadOnlyList<IParameter> Parameters { get; } = [];

        public IReadOnlyList<IParameter> GetParameters() => Parameters;
    }

    [Configuration("Handwritten.DeclaredField")]
    public sealed record DeclaredField : IConfigurationNode
    {
        public required string Label;

        public static Parameter<DeclaredField, string> LabelParameter { get; } =
            new(nameof(Label), static node => node.Label, static (node, value) => node with { Label = value });

        public static IReadOnlyList<IParameter> Parameters { get; } = [LabelParameter];

        public IReadOnlyList<IParameter> GetParameters() => Parameters;
    }
#pragma warning restore S1104
}
