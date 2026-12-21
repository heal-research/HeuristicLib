using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Configuration.Declarations;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using Value = HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Tests.Configuration;

/// <summary>A handwritten consumer declares what the parameter generator leaves to it, such as lists of configurations.</summary>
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
            .ShouldBe(new ValidationDiagnostic(id, reason));
        Catalog.CheckBuild(draft, type).Diagnostics.ShouldHaveSingleItem()
            .ShouldBe(new ValidationDiagnostic("root", reason));
        Should.Throw<InvalidOperationException>(() => Catalog.Build(draft, type)).Message.ShouldContain(reason);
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

        public static ListParameter<Roster, IConfigurationNode<IAdaptation>> LeadsParameter { get; } =
            new(nameof(Leads), static roster => roster.Leads, static (roster, value) => roster with { Leads = value.ToValueArray() });

        public static ListParameter<Roster, IConfigurationNode<IAdaptation>> MembersParameter { get; } =
            new(nameof(Members), static roster => roster.Members, static (roster, value) => roster with { Members = value.ToValueArray() });

        public static ReferenceListParameter<Roster> WatchedParameter { get; } =
            new(nameof(Watched), static roster => roster.Watched, static (roster, value) => roster with { Watched = value.ToValueArray() });

        public static IReadOnlyList<IParameter> Parameters { get; } = [LeadsParameter, MembersParameter, WatchedParameter];

        public IReadOnlyList<IParameter> GetParameters() => Parameters;

        public IAdaptation CreateExecutionNode(ResolutionScope scope)
        {
            throw new NotSupportedException("Only its construction is under test.");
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
