using System.Text.Json;
using System.Text.Json.Nodes;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.Tests.Consumer;
using HEAL.HeuristicLib.Tests.TestSupport;
using State = HEAL.HeuristicLib.PopulationState<HEAL.HeuristicLib.RealVectors.RealVector>;

namespace HEAL.HeuristicLib.Tests.Configuration;

// The value shapes of a description's inputs and the JSON that a client reads without the configuration types.
public sealed class ConfigurationDescriptionJsonTests
{
    private static readonly ConfigurationCatalog Catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);

    [Fact]
    public void ExportDoesNotSubstituteCharactersInACatalogIdentifier()
    {
        var description = new ConfigurationDescription("consumer.\ud800", typeof(GaussianMutator), new ConfigurationSettings(), new Dictionary<string, Type>());

        Should.Throw<JsonException>(() => description.ToJson());
    }

    [Fact]
    public void AnOpenAndABoundAlgorithmDescribeTheSameInputs()
    {
        var open = Catalog.Describe("GeneticAlgorithm");
        var bound = open.Bind<IAlgorithm<RealVector>>();

        (open.Id, open.IsBound, bound.IsBound).ShouldBe(("GeneticAlgorithm", false, true));
        // A child slot names no contract. The catalog's slot queries decide which candidates fit it.
        Inputs(bound.ToJson(), withoutDefaults: true).ShouldBe<string>(Inputs(open.ToJson()), ignoreOrder: true);
        Input(bound, "Mutator").ShouldBe(new Facts(true, false, false, ParameterParticipation.Child, new ParameterShape.Configuration()));
        // An open algorithm cannot be constructed, so only the bound one knows the defaults of its property initializers.
        Input(open, "MaximumGenerations").HasKnownDefault.ShouldBeFalse();
        Input(bound, "MaximumGenerations").ShouldBe(new Facts(false, true, true, ParameterParticipation.Setting, new ParameterShape.Integer()));
    }

    [Fact]
    public void ASettingDescribesTheValuesItsEncodingAccepts()
    {
        var mutator = Catalog.Describe("RealVector.GaussianMutator");
        var counted = Catalog.Describe("CountedOperator").Bind<IOperator<Mutation, RealVector>>();

        // An integer counts positions and a real is a fraction of them.
        Input(mutator, "Positions").ShouldBe(new Facts(true, false, false, ParameterParticipation.Setting,
            new ParameterShape.Choice([("Count", new ParameterShape.Integer()), ("Fraction", new ParameterShape.Real())])));
        Input(counted, "Metric").ShouldBe(new Facts(false, false, true, ParameterParticipation.Setting,
            new ParameterShape.Enumeration([.. Enum.GetNames<OperatorCountMetric>()])));
        Parameter(counted.ToJson(), "Metric")["defaultValue"]!.GetValue<string>().ShouldBe("Invocations");
        Input(counted, "ChildOperator").Shape.ShouldBe(new ParameterShape.Configuration());
    }

    [Fact]
    public void AnUnboundObservationIsOfferedAsAnEnumeration()
    {
        var counted = Catalog.Describe("CountedAlgorithm").Bind<IAlgorithm<RealVector, State>>();

        counted.IsBound.ShouldBeFalse();
        Input(counted, "Observation").ShouldBe(new Facts(true, false, false, ParameterParticipation.Setting,
            new ParameterShape.Enumeration(["Calls", "Iterations"])));
    }

    // A cycle owns its algorithms. Sharing only refers to configurations that are defined elsewhere in the graph.
    [Theory]
    [InlineData("CycleAlgorithm", "Algorithms", ParameterParticipation.Child)]
    [InlineData("SharingAlgorithm", "Shared", ParameterParticipation.Reference)]
    public void AListInputIsASequenceOfConfigurations(string id, string key, ParameterParticipation participation)
    {
        var description = Catalog.Describe(id).Bind<IAlgorithm<RealVector, State>>();

        Input(description, key).ShouldBe(new Facts(true, false, false, participation, new ParameterShape.Sequence(new ParameterShape.Configuration())));
        Parameter(description.ToJson(), key)["participation"]!.GetValue<string>().ShouldBe(participation == ParameterParticipation.Child ? "child" : "reference");
    }

    [Fact]
    public void JsonNamesKeysAndShapesWithoutClrTypes()
    {
        var json = Catalog.Describe("GeneticAlgorithm").Bind<IAlgorithm<RealVector>>().ToJson();
        var root = JsonNode.Parse(json)!.AsObject();

        root.Select(property => property.Key).ShouldBe<string>(["version", "id", "description", "isBound", "parameters"]);
        root.Remove("parameters");
        root["description"]!.GetValue<string>().ShouldBe(Catalog.Describe("GeneticAlgorithm").Description);
        root.Remove("description");
        root.ToJsonString().ShouldBe("""{"version":1,"id":"GeneticAlgorithm","isBound":true}""");
        Parameter(json, "Mutator").ToJsonString().ShouldBe(
            """{"key":"Mutator","description":"Mutates offspring, each with the probability \u0060MutationRate\u0060.","required":true,"nullable":false,"participation":"child","shape":{"kind":"configuration"}}""");
        foreach (var clr in new[] { "RealVector", "IOperator", "HEAL.", "System.", "`" })
            json.ShouldNotContain(clr);
    }

    // Clients read these forms. Shape maps are written in ordinal order, and text uses the default JSON escaping.
    public static TheoryData<ParameterShape, string> ShapeForms => new()
    {
        { new ParameterShape.Boolean(), """{"kind":"boolean"}""" },
        { new ParameterShape.Integer(), """{"kind":"integer"}""" },
        { new ParameterShape.Real(), """{"kind":"real"}""" },
        { new ParameterShape.Decimal(), """{"kind":"decimal"}""" },
        { new ParameterShape.Text(), """{"kind":"text"}""" },
        { new ParameterShape.Configuration(), """{"kind":"configuration"}""" },
        { new ParameterShape.Unknown(), """{"kind":"unknown"}""" },
        { new ParameterShape.Runtime(), """{"kind":"runtime"}""" },
        { new ParameterShape.Enumeration(["b", "A", "\u00e4<\""]), """{"kind":"enumeration","choices":["b","A","\u00E4\u003C\u0022"]}""" },
        {
            new ParameterShape.Choice([("b", new ParameterShape.Real()), ("a", new ParameterShape.Integer()), ("B", new ParameterShape.Text())]),
            """{"kind":"choice","alternatives":{"B":{"kind":"text"},"a":{"kind":"integer"},"b":{"kind":"real"}}}"""
        },
        {
            new ParameterShape.Sequence(new ParameterShape.Object([("y", new ParameterShape.Boolean()), ("x", new ParameterShape.Sequence(new ParameterShape.Real()))])),
            """{"kind":"sequence","element":{"kind":"object","fields":{"x":{"kind":"sequence","element":{"kind":"real"}},"y":{"kind":"boolean"}}}}"""
        }
    };

    [Theory]
    [MemberData(nameof(ShapeForms))]
    public void JsonWritesEachShapeAsItsConverterDescribesIt(ParameterShape shape, string expected)
    {
        var catalog = ConfigurationCatalog.Discover(typeof(CoolingOffset).Assembly).WithConverter(new DescribingConverter(shape));
        var description = catalog.Describe("Consumer.CoolingOffset");

        Input(description, "Start").Shape.ShouldBe(shape);
        // The raw text, because parsing it would hide the escaping.
        description.ToJson().ShouldContain($"\"participation\":\"setting\",\"shape\":{expected}}}");
    }

    [Fact]
    public void JsonWritesAKnownNullDefaultAndOmitsAnUnknownDefault()
    {
        var offset = ConfigurationCatalog.Discover(typeof(OptionalOffset).Assembly).Describe("Consumer.OptionalOffset");
        var json = offset.ToJson();

        offset.Parameters["Amount"].DefaultValue.ShouldBeNull();
        Input(offset, "Amount").HasKnownDefault.ShouldBeTrue();
        Input(offset, "Label").HasKnownDefault.ShouldBeFalse();
        Parameter(json, "Amount").ToJsonString().ShouldBe(
            """{"key":"Amount","required":false,"nullable":true,"participation":"setting","shape":{"kind":"real"},"defaultValue":null}""");
        Parameter(json, "Label").ToJsonString().ShouldBe(
            """{"key":"Label","required":true,"nullable":true,"participation":"setting","shape":{"kind":"text"}}""");
    }

    // A null needs no conversion. Another default needs one, and a runtime value has no place in a document.
    [Fact]
    public void JsonOmitsAKnownDefaultThatADocumentCannotHold()
    {
        var json = new ConfigurationDescription("Test.Defaults", typeof(UnconvertedDefaults), new ConfigurationSettings(), new Dictionary<string, Type>()).ToJson();

        Inputs(json).ShouldBe<string>(
        [
            """{"key":"Start","required":false,"nullable":true,"participation":"setting","shape":{"kind":"unknown"},"defaultValue":null}""",
            """{"key":"Size","required":false,"nullable":false,"participation":"setting","shape":{"kind":"unknown"}}""",
            """{"key":"Callback","required":false,"nullable":true,"participation":"setting","shape":{"kind":"runtime"}}"""
        ]);
    }

    [Fact]
    public void ADefaultThatItsConversionRejectsIsKnownButLeftOutOfTheJson()
    {
        var description = new ConfigurationDescription("Test.Separator", typeof(SurrogateDefault), new ConfigurationSettings(), new Dictionary<string, Type>());

        Input(description, "Separator").ShouldBe(new Facts(false, false, true, ParameterParticipation.Setting, new ParameterShape.Text()));
        description.Parameters["Separator"].DefaultValue.ShouldBe('\ud800');
        Inputs(description.ToJson()).ShouldBe<string>(
            ["""{"key":"Separator","required":false,"nullable":false,"participation":"setting","shape":{"kind":"text"}}"""]);
    }

    [Fact]
    public void AConverterShapesAConsumerSettingOnlyInItsCatalog()
    {
        var plain = ConfigurationCatalog.Discover(typeof(CoolingOffset).Assembly);
        var converted = plain.WithConverter(new KelvinConverter());
        var offset = new CoolingOffset(new Temperature(300.5));

        // Without the converter the setting has neither a known shape nor an encoded value.
        StartInput(plain).Shape.ShouldBe(new ParameterShape.Unknown());
        Should.Throw<InvalidOperationException>(() => plain.Export(offset)).Message.ShouldContain("Start");
        StartInput(converted).ShouldBe(new Facts(true, false, false, ParameterParticipation.Setting, new ParameterShape.Real()));
        StartInput(converted.Where((id, _) => id == "Consumer.CoolingOffset")).Shape.ShouldBe(new ParameterShape.Real());
        var description = converted.Describe("Consumer.CoolingOffset").ToJson();
        Parameter(description, "Start")["shape"]!.ToJsonString().ShouldBe("""{"kind":"real"}""");

        var document = ConfigurationJson.Read(ConfigurationJson.Write(converted.Export(offset)));

        document.GetParameterValue("Start").ShouldBe(new ConfigurationValue.Real(300.5));
        converted.Build<CoolingOffset>(document).ShouldBe(offset);
        plain.CheckBuild<CoolingOffset>(document).Diagnostics.ShouldHaveSingleItem()
            .ShouldReport(ConfigurationCodes.UnrepresentableValue, "root.Start", "no portable representation for Temperature.");
        Should.Throw<InvalidOperationException>(() => plain.Build<CoolingOffset>(document)).Message.ShouldContain("Start");
    }

    [Fact]
    public void CancellationIsARuntimeInputEvenBeforeBinding()
    {
        // This terminator deliberately stays out of the shipped catalog.
        var description = new ConfigurationDescription("Test.Cancellation", typeof(CancellationTokenTerminator<>), new ConfigurationSettings(), new Dictionary<string, Type>());

        Input(description, "CancellationToken").Shape.ShouldBe(new ParameterShape.Runtime());
        Parameter(description.ToJson(), "CancellationToken")["shape"]!["kind"]!.GetValue<string>().ShouldBe("runtime");
    }

    // No document can hold a cancellation token or a value without a conversion, so asking a client for one would not help.
    [Fact]
    public void AnInputThatNoDocumentCanSupplyIsReportedWhateverTheDocumentHolds()
    {
        var types = new Dictionary<string, Type> { ["Test.Cancellation"] = typeof(CancellationTokenTerminator<>), ["Test.Cooling"] = typeof(CoolingOffset) };

        foreach (var value in new[] { null, ConfigurationValue.Null, new ConfigurationValue.Text("now") })
        {
            Finding("Test.Cancellation", "CancellationToken", value, typeof(CancellationTokenTerminator<RealVector>)).ShouldReport(
                ConfigurationCodes.RuntimeOnly, "root.CancellationToken", "runtime-only value. Supply it when starting the run.");
            Finding("Test.Cooling", "Start", value, typeof(CoolingOffset)).ShouldReport(
                ConfigurationCodes.UnrepresentableValue, "root.Start", "no portable representation for Temperature.");
        }

        ValidationDiagnostic Finding(string id, string key, ConfigurationValue? value, Type slot)
        {
            var definition = value is null ? new ConfigurationDefinition(id) : new ConfigurationDefinition(id, [(key, value)]);
            return new ConfigurationReader(types, new ConfigurationDocument(definition), new ConfigurationSettings()).Check(slot)
                .Diagnostics.ShouldHaveSingleItem();
        }
    }

    [Fact]
    public void ConverterErrorsIdentifyTheInputAndRegistrationsAreUnique()
    {
        var converted = ConfigurationCatalog.Discover(typeof(CoolingOffset).Assembly).WithConverter(new KelvinConverter());
        var document = converted.Export(new CoolingOffset(new Temperature(300))).WithParameterValue("Start", "warm");

        Should.Throw<InvalidOperationException>(() => converted.Build<CoolingOffset>(document)).Message.ShouldContain("root.Start: Expected kelvin.");
        Should.Throw<ArgumentException>(() => converted.WithConverter(new KelvinConverter()));
    }

    [Fact]
    public void NullableEnumDefaultsUseTheSameNameAsAnExplicitSetting()
    {
        var catalog = ConfigurationCatalog.Discover(typeof(OptionalOffset).Assembly);
        var description = catalog.Describe("Consumer.OptionalOffset");
        var unit = Parameter(description.ToJson(), "Unit")["defaultValue"]!.GetValue<string>();

        description.Parameters["Unit"].DefaultValue.ShouldBe(OffsetUnit.Absolute);
        unit.ShouldBe("Absolute");
        var draft = new ConfigurationDocument(new ConfigurationDefinition(description.Id, [("Label", ConfigurationValue.Null)]));
        var omitted = catalog.Build<OptionalOffset>(draft);
        omitted.Unit.ShouldBe(OffsetUnit.Absolute);
        catalog.Build<OptionalOffset>(draft.WithParameterValue("Unit", unit)).ShouldBe(omitted);
        catalog.Build<OptionalOffset>(draft.WithParameterValue("Unit", ConfigurationValue.Null)).Unit.ShouldBeNull();
    }

    [Fact]
    public void MissingConverterFieldsAreReportedAtTheSettingAndCancellationPropagates()
    {
        var catalog = ConfigurationCatalog.Discover(typeof(CoolingOffset).Assembly);
        var draft = new ConfigurationDocument(new ConfigurationDefinition("Consumer.CoolingOffset",
            [("Start", new ConfigurationValue.Data([]))]));
        var invalid = catalog.WithConverter(new RejectingConverter(new KeyNotFoundException("Missing kelvin.")));

        invalid.CheckBuild<CoolingOffset>(draft).Diagnostics.Single().ShouldReport(ConfigurationCodes.InvalidValue, "root.Start", "Missing kelvin.");
        invalid.CheckExport(new CoolingOffset(new Temperature(1))).Diagnostics.Single()
            .ShouldReport(ConfigurationCodes.UnrepresentableValue, "Start", "Missing kelvin.");
        var cancelled = catalog.WithConverter(new RejectingConverter(new OperationCanceledException()));
        Should.Throw<OperationCanceledException>(() => cancelled.CheckBuild<CoolingOffset>(draft));
    }

    private sealed class RejectingConverter(Exception error) : IConfigurationValueConverter<Temperature>
    {
        public ParameterShape Describe() => new ParameterShape.Object([("kelvin", new ParameterShape.Real())]);
        public ConfigurationValue Encode(Temperature value) => throw error;
        public Temperature Decode(ConfigurationValue value) => throw error;
    }

    private sealed class DescribingConverter(ParameterShape shape) : IConfigurationValueConverter<Temperature>
    {
        public ParameterShape Describe() => shape;
        public ConfigurationValue Encode(Temperature value) => throw new NotSupportedException();
        public Temperature Decode(ConfigurationValue value) => throw new NotSupportedException();
    }

    private sealed record UnconvertedDefaults : IConfigurationNode
    {
        public UnconvertedDefaults(Temperature? start = null, nint size = 5, Func<double>? callback = null)
        {
            (Start, Size, Callback) = (start, size, callback);
        }

        public Temperature? Start { get; init; }

        public nint Size { get; init; }

        public Func<double>? Callback { get; init; }

        public static IReadOnlyList<IParameter> Parameters { get; } =
        [
            new Parameter<UnconvertedDefaults, Temperature?>(nameof(Start), static node => node.Start, static (node, value) => node with { Start = value }),
            new Parameter<UnconvertedDefaults, nint>(nameof(Size), static node => node.Size, static (node, value) => node with { Size = value }),
            new Parameter<UnconvertedDefaults, Func<double>?>(nameof(Callback), static node => node.Callback, static (node, value) => node with { Callback = value })
        ];

        public IReadOnlyList<IParameter> GetParameters() => Parameters;
    }

    private sealed record SurrogateDefault : IConfigurationNode
    {
        public SurrogateDefault(char separator = '\ud800')
        {
            Separator = separator;
        }

        public char Separator { get; init; }

        public static IReadOnlyList<IParameter> Parameters { get; } =
            [new Parameter<SurrogateDefault, char>(nameof(Separator), static node => node.Separator, static (node, value) => node with { Separator = value })];

        public IReadOnlyList<IParameter> GetParameters() => Parameters;
    }

    private sealed record Facts(bool Required, bool Nullable, bool HasKnownDefault, ParameterParticipation Participation, ParameterShape Shape);

    private static Facts Input(ConfigurationDescription description, string key)
    {
        var input = description.Parameters[key];
        input.Name.ShouldBe(key);
        return new Facts(input.IsRequired, input.IsNullable, input.HasKnownDefault, input.Participation, input.Shape);
    }

    private static string[] Inputs(string json, bool withoutDefaults = false)
    {
        var inputs = JsonNode.Parse(json)!["parameters"]!.AsArray().Select(parameter => parameter!.AsObject()).ToArray();
        if (withoutDefaults)
        {
            foreach (var input in inputs)
                input.Remove("defaultValue");
        }
        return [.. inputs.Select(input => input.ToJsonString())];
    }

    private static JsonNode Parameter(string json, string key)
    {
        return JsonNode.Parse(json)!["parameters"]!.AsArray().Single(parameter => parameter!["key"]!.GetValue<string>() == key)!;
    }

    private static Facts StartInput(ConfigurationCatalog catalog)
    {
        return Input(catalog.Describe("Consumer.CoolingOffset").Bind<IConfigurationNode<IAdaptation>>(), "Start");
    }
}

// A consumer's setting type that the library cannot convert.
public readonly record struct Temperature(double Kelvin);

// Represents a temperature as a real number of kelvin.
public sealed class KelvinConverter : IConfigurationValueConverter<Temperature>
{
    public ParameterShape Describe() => new ParameterShape.Real();

    public ConfigurationValue Encode(Temperature value) => value.Kelvin;

    public Temperature Decode(ConfigurationValue value)
    {
        return value is ConfigurationValue.Real kelvin ? new Temperature(kelvin.Value) : throw new InvalidOperationException("Expected kelvin.");
    }
}

// A consumer's adaptation whose manually declared setting needs a converter.
[Configuration("Consumer.CoolingOffset")]
public sealed record CoolingOffset : IConfigurationNode<IAdaptation>
{
    public CoolingOffset(Temperature start)
    {
        Start = start;
    }

    public Temperature Start { get; init; }

    public static Parameter<CoolingOffset, Temperature> StartParameter { get; } =
        new(nameof(Start), static node => node.Start, static (node, value) => node with { Start = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [StartParameter];

    public IReadOnlyList<IParameter> GetParameters() => Parameters;

    public IAdaptation CreateExecutionNode(ResolutionScope scope) => new AdaptedOffset { Offset = Start.Kelvin };
}
