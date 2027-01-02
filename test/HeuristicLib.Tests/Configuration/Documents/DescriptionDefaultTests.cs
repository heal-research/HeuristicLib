using System.Text.Json.Nodes;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.RealVectors;

namespace HEAL.HeuristicLib.Tests.Configuration;

// Defaults of property initializers and constructors, which a description reads from an instance of its own.
public sealed class DescriptionDefaultTests
{
    private static readonly ConfigurationCatalog Core = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);
    private static readonly ConfigurationCatalog Consumer = ConfigurationCatalog
        .Discover(typeof(GeneticAlgorithm<>).Assembly, typeof(DescriptionDefaultTests).Assembly)
        .Where((id, type) => type.Assembly == typeof(GeneticAlgorithm<>).Assembly || id.StartsWith("Defaults.", StringComparison.Ordinal));

    [Fact]
    public void ADefaultChildIsWrittenLikeADocumentValue()
    {
        var algorithm = Core.Describe("GeneticAlgorithm").Bind<IAlgorithm<RealVector>>();

        algorithm.Parameters["Selector"].DefaultValue.ShouldBe(new TournamentSelector<RealVector>(2));
        Default(algorithm, "Selector").ShouldBe("""{"type":"TournamentSelector","parameters":{"TournamentSize":2}}""");
        Default(algorithm, "Elites").ShouldBe("1");
        Default(algorithm, "Terminator").ShouldBe("null");
    }

    // A client could not use the default, because the host rejects a document that names it.
    [Fact]
    public void ADefaultChildOutsideTheCatalogIsOmitted()
    {
        var algorithm = Core.Where((id, _) => id != "TournamentSelector").Describe("GeneticAlgorithm").Bind<IAlgorithm<RealVector>>();

        algorithm.Parameters["Selector"].HasKnownDefault.ShouldBeTrue();
        Default(algorithm, "Selector").ShouldBeNull();
        Default(algorithm, "PopulationSize").ShouldBe("100");
    }

    [Fact]
    public void AConstructorThatRejectsThePlaceholdersLeavesItsDefaultsUnknown()
    {
        var guarded = Consumer.Describe("Defaults.Guarded");

        guarded.Parameters["Size"].HasKnownDefault.ShouldBeFalse();
        guarded.Parameters["Size"].DefaultValue.ShouldBeNull();
        Default(guarded, "Size").ShouldBeNull();
    }

    // The placeholder for the required child is null, which this property does not expect.
    [Fact]
    public void APropertyThatFailsOnThePlaceholdersLeavesOnlyItsDefaultUnknown()
    {
        var following = Consumer.Describe("Defaults.Following");

        following.Parameters["Limit"].HasKnownDefault.ShouldBeFalse();
        Default(following, "Limit").ShouldBeNull();
        Default(following, "Interval").ShouldBe("3");
        Should.NotThrow(() => Consumer.ToJsonSchema<IConfigurationNode>());
    }

    // The placeholder reaches these defaults through the constructor.
    [Fact]
    public void ADefaultChildBuiltFromAPlaceholderIsOmitted()
    {
        var composed = Consumer.Describe("Defaults.Composed");

        composed.Parameters["All"].HasKnownDefault.ShouldBeFalse();
        Default(composed, "All").ShouldBeNull();
        Default(composed, "Inner").ShouldBeNull();
        Should.NotThrow(() => Consumer.ToJsonSchema<IConfigurationNode>());
    }

    [Fact]
    public void ADefaultListOfChildrenIsWrittenUnlessItSharesAConfiguration()
    {
        var family = Consumer.Describe("Defaults.Family");

        Default(family, "Members").ShouldBe("""[{"type":"Counter"},{"type":"Duration"}]""");
        family.Parameters["Pair"].HasKnownDefault.ShouldBeTrue();
        Default(family, "Pair").ShouldBeNull();
    }

    [Fact]
    public void AListThatNamesOneConfigurationTwiceIsOmitted()
    {
        var slots = Consumer.Describe("Defaults.Slots");

        slots.Parameters["Repeated"].HasKnownDefault.ShouldBeTrue();
        Default(slots, "Repeated").ShouldBeNull();
    }

    // The slot does not say which candidates the selector chooses, so a document with this child could not be built.
    [Fact]
    public void ADefaultChildWhoseTypeTheSlotDoesNotDetermineIsOmitted()
    {
        var slots = Consumer.Describe("Defaults.Slots");
        var document = ConfigurationJson.Read("""{"version":1,"root":{"type":"Defaults.Slots","parameters":{"Target":{"type":"TournamentSelector","parameters":{"TournamentSize":2}}}}}""");

        Consumer.CheckBuild(document, typeof(Slots)).IsValid.ShouldBeFalse();
        slots.Parameters["Target"].HasKnownDefault.ShouldBeTrue();
        Default(slots, "Target").ShouldBeNull();
    }

    [Fact]
    public void ADefaultListOfReferencesIsWrittenOnlyWhenEmpty()
    {
        var slots = Consumer.Describe("Defaults.Slots");

        Default(slots, "Watched").ShouldBe("[]");
        slots.Parameters["Fixed"].HasKnownDefault.ShouldBeTrue();
        Default(slots, "Fixed").ShouldBeNull();
    }

    // Null is what a document can state to the same effect. The constructor may derive the value from another input.
    [Fact]
    public void ANullArgumentThatTheConstructorReplacesStaysTheDefault()
    {
        var stepped = Consumer.Describe("Defaults.Derived");
        var omitted = ConfigurationJson.Read("""{"version":1,"root":{"type":"Defaults.Derived","parameters":{"Size":8}}}""");
        var stated = ConfigurationJson.Read("""{"version":1,"root":{"type":"Defaults.Derived","parameters":{"Size":8,"Step":null}}}""");

        Default(stepped, "Step").ShouldBe("null");
        Consumer.Build<Derived>(omitted).Step.ShouldBe(4);
        Consumer.Build<Derived>(stated).ShouldBe(Consumer.Build<Derived>(omitted));
    }

    // The type is open and its constructor rejects the placeholder, so no instance can supply these defaults.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheDefaultOfAnArgumentNeedsNoInstance(bool isBound)
    {
        var open = Consumer.Describe("Defaults.Timed");
        var timed = isBound ? open.Bind<Timed<RealVector>>() : open;

        timed.IsBound.ShouldBe(isBound);
        timed.Parameters["Timeout"].DefaultValue.ShouldBe(TimeSpan.Zero);
        timed.Parameters["Mode"].DefaultValue.ShouldBe(Mode.Exact);
        Default(timed, "Timeout").ShouldBe("""{"Seconds":{"$real":"0"}}""");
        Default(timed, "Mode").ShouldBe("\"Exact\"");
    }

    private static string? Default(ConfigurationDescription description, string key)
    {
        var input = JsonNode.Parse(description.ToJson())!["parameters"]!.AsArray().Single(parameter => parameter!["key"]!.GetValue<string>() == key)!.AsObject();
        return input.TryGetPropertyValue("defaultValue", out var value) ? value?.ToJsonString() ?? "null" : null;
    }

    [Configuration("Defaults.Guarded")]
    public sealed record Guarded : IConfigurationNode
    {
        public Guarded(string label)
        {
            ArgumentNullException.ThrowIfNull(label);
            Label = label;
        }

        public string Label { get; init; }

        public int Size { get; init; } = 5;

        public static IReadOnlyList<IParameter> Parameters { get; } =
        [
            new Parameter<Guarded, string>(nameof(Label), static node => node.Label, static (node, value) => node with { Label = value }),
            new Parameter<Guarded, int>(nameof(Size), static node => node.Size, static (node, value) => node with { Size = value })
        ];

        public IReadOnlyList<IParameter> GetParameters() => Parameters;
    }

    [Configuration("Defaults.Following")]
    public sealed record Following(ITrigger Trigger) : IConfigurationNode
    {
        private readonly int? limit;

        public int Limit { get => limit ?? Trigger.GetParameters().Count; init => limit = value; }

        public int Interval { get; init; } = 3;

        public static IReadOnlyList<IParameter> Parameters { get; } =
        [
            new Parameter<Following, ITrigger>(nameof(Trigger), static node => node.Trigger, static (node, value) => node with { Trigger = value }),
            new Parameter<Following, int>(nameof(Limit), static node => node.Limit, static (node, value) => node with { Limit = value }),
            new Parameter<Following, int>(nameof(Interval), static node => node.Interval, static (node, value) => node with { Interval = value })
        ];

        public IReadOnlyList<IParameter> GetParameters() => Parameters;
    }

    [Configuration("Defaults.Composed")]
    public sealed record Composed : IConfigurationNode
    {
        public Composed(ITrigger trigger)
        {
            Trigger = trigger;
            All = [trigger];
            Inner = new Following(trigger);
        }

        public ITrigger Trigger { get; init; }

        public ValueArray<ITrigger> All { get; init; }

        public Following Inner { get; init; }

        public static IReadOnlyList<IParameter> Parameters { get; } =
        [
            new Parameter<Composed, ITrigger>(nameof(Trigger), static node => node.Trigger, static (node, value) => node with { Trigger = value }),
            new Parameter<Composed, ValueArray<ITrigger>>(nameof(All), static node => node.All, static (node, value) => node with { All = value }),
            new Parameter<Composed, Following>(nameof(Inner), static node => node.Inner, static (node, value) => node with { Inner = value })
        ];

        public IReadOnlyList<IParameter> GetParameters() => Parameters;
    }

    [Configuration("Defaults.Slots")]
    public sealed record Slots : IConfigurationNode
    {
        private static readonly Counter Shared = new();

        public ValueArray<IConfigurationNode> Repeated { get; init; } = [Shared, Shared];

        public IConfigurationNode Target { get; init; } = new TournamentSelector<RealVector>(2);

        public ValueArray<IConfigurationNode> Watched { get; init; } = [];

        public ValueArray<IConfigurationNode> Fixed { get; init; } = [Shared];

        public static IReadOnlyList<IParameter> Parameters { get; } =
        [
            new Parameter<Slots, ValueArray<IConfigurationNode>>(nameof(Repeated), static node => node.Repeated, static (node, value) => node with { Repeated = value }),
            new Parameter<Slots, IConfigurationNode>(nameof(Target), static node => node.Target, static (node, value) => node with { Target = value }),
            new ReferenceParameter<Slots>(nameof(Watched), static node => node.Watched, static (node, value) => node with { Watched = [.. value] }),
            new ReferenceParameter<Slots>(nameof(Fixed), static node => node.Fixed, static (node, value) => node with { Fixed = [.. value] })
        ];

        public IReadOnlyList<IParameter> GetParameters() => Parameters;
    }

    [Configuration("Defaults.Derived")]
    public sealed record Derived : IConfigurationNode
    {
        public Derived(int size, int? step = null)
        {
            Size = size;
            Step = step ?? size / 2;
        }

        public int Size { get; init; }

        public int Step { get; init; }

        public static IReadOnlyList<IParameter> Parameters { get; } =
        [
            new Parameter<Derived, int>(nameof(Size), static node => node.Size, static (node, value) => node with { Size = value }),
            new Parameter<Derived, int>(nameof(Step), static node => node.Step, static (node, value) => node with { Step = value })
        ];

        public IReadOnlyList<IParameter> GetParameters() => Parameters;
    }

    public enum Mode
    {
        Fast,
        Exact
    }

    [Configuration("Defaults.Timed")]
    public sealed record Timed<TCandidate> : IConfigurationNode
    {
        public Timed(string label, TimeSpan timeout = default, Mode? mode = Mode.Exact)
        {
            ArgumentNullException.ThrowIfNull(label);
            Label = label;
            Timeout = timeout;
            Mode = mode ?? Mode.Fast;
        }

        public string Label { get; init; }

        public TimeSpan Timeout { get; init; }

        public Mode Mode { get; init; }

        public static Parameter<Timed<TCandidate>, string> LabelParameter { get; } = new(nameof(Label), static node => node.Label, static (node, value) => node with { Label = value });

        public static Parameter<Timed<TCandidate>, TimeSpan> TimeoutParameter { get; } = new(nameof(Timeout), static node => node.Timeout, static (node, value) => node with { Timeout = value });

        public static Parameter<Timed<TCandidate>, Mode> ModeParameter { get; } = new(nameof(Mode), static node => node.Mode, static (node, value) => node with { Mode = value });

        public static IReadOnlyList<IParameter> Parameters { get; } = [LabelParameter, TimeoutParameter, ModeParameter];

        public IReadOnlyList<IParameter> GetParameters() => Parameters;
    }

    [Configuration("Defaults.Family")]
    public sealed record Family : IConfigurationNode
    {
        private static readonly Counter Shared = new();

        public ValueArray<IConfigurationNode> Members { get; init; } = [new Counter(), new Duration()];

        public IOperator<Mutation, RealVector> Pair { get; init; } =
            new CountedOperator<Mutation, RealVector>(new CountedOperator<Mutation, RealVector>(new NoChangeOperator<Mutation, RealVector>(), Shared), Shared);

        public static IReadOnlyList<IParameter> Parameters { get; } =
        [
            new Parameter<Family, ValueArray<IConfigurationNode>>(nameof(Members), static node => node.Members, static (node, value) => node with { Members = value }),
            new Parameter<Family, IOperator<Mutation, RealVector>>(nameof(Pair), static node => node.Pair, static (node, value) => node with { Pair = value })
        ];

        public IReadOnlyList<IParameter> GetParameters() => Parameters;
    }
}
