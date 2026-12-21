using System.Text.Json;
using System.Text.Json.Nodes;
using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Configuration.Declarations;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Tests.Consumer;
using State = HEAL.HeuristicLib.Algorithms.PopulationState<HEAL.HeuristicLib.Encodings.RealVectors.RealVector>;

namespace HEAL.HeuristicLib.Tests.Configuration;

/// <summary>Export catalog metadata that a host can inspect without the configuration types.</summary>
public sealed class PortableDescriptionTests
{
    private static readonly ConfigurationCatalog Catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);

    [Fact]
    public void ExportDoesNotSubstituteCharactersInACatalogIdentifier()
    {
        var description = new PortableConfigurationDescription("consumer.\ud800", true, []);

        Should.Throw<JsonException>(() => description.ToJson());
    }

    [Fact]
    public void AnOpenAndABoundAlgorithmDescribeTheSameInputs()
    {
        var open = Catalog.Describe("GeneticAlgorithm").ToPortable();
        var bound = Catalog.Describe("GeneticAlgorithm").Bind<IAlgorithm<RealVector>>().ToPortable();

        (open.Id, open.Version, open.IsBound, bound.IsBound).ShouldBe(("GeneticAlgorithm", 1, false, true));
        // A child slot names no contract. The catalog's slot queries decide which candidates fit it.
        bound.Parameters.ShouldBe<PortableParameterDescription>(open.Parameters, ignoreOrder: true);
        Input(bound, "Mutator").ShouldBe(new PortableParameterDescription("Mutator", true, false, ParameterParticipation.Child,
            new ParameterShape.Configuration(), null));
        // A property initializer is only known by constructing the algorithm.
        Input(bound, "MaximumGenerations").ShouldBe(new PortableParameterDescription("MaximumGenerations", false, true,
            ParameterParticipation.Setting, new ParameterShape.Integer(), null));
    }

    [Fact]
    public void ASettingDescribesTheValuesItsPortableEncodingAccepts()
    {
        var mutator = Catalog.Describe("RealVector.GaussianMutator").ToPortable();
        var counted = Catalog.Describe("Counted").Bind<IOperator<Mutation, RealVector>>().ToPortable();

        // An integer counts positions and a real is a fraction of them.
        Input(mutator, "Positions").ShouldBe(new PortableParameterDescription("Positions", true, false, ParameterParticipation.Setting,
            new ParameterShape.Choice([("Count", new ParameterShape.Integer()), ("Fraction", new ParameterShape.Real())]), null));
        Input(counted, "Metric").ShouldBe(new PortableParameterDescription("Metric", false, false, ParameterParticipation.Setting,
            new ParameterShape.Enumeration([.. Enum.GetNames<OperatorCountMetric>()]), "Invocations"));
        Input(counted, "ChildOperator").Shape.ShouldBe(new ParameterShape.Configuration());
    }

    [Fact]
    public void AnUnboundObservationIsOfferedAsAnEnumeration()
    {
        var counted = Catalog.Describe("CountedAlgorithm").Bind<IAlgorithm<RealVector, State>>().ToPortable();

        counted.IsBound.ShouldBeFalse();
        Input(counted, "Observation").ShouldBe(new PortableParameterDescription("Observation", true, false, ParameterParticipation.Setting,
            new ParameterShape.Enumeration(["Calls", "Iterations"]), null));
    }

    // A cycle owns its algorithms. Sharing only refers to configurations that are defined elsewhere in the graph.
    [Theory]
    [InlineData("CycleAlgorithm", "Algorithms", ParameterParticipation.Child)]
    [InlineData("SharingAlgorithm", "Shared", ParameterParticipation.Reference)]
    public void AListInputIsASequenceOfConfigurations(string id, string key, ParameterParticipation participation)
    {
        var input = Input(Catalog.Describe(id).Bind<IAlgorithm<RealVector, State>>().ToPortable(), key);

        (input.Required, input.Nullable, input.Participation).ShouldBe((true, false, participation));
        input.Shape.ShouldBeOfType<ParameterShape.Sequence>().Element.ShouldBeOfType<ParameterShape.Configuration>();
    }

    [Fact]
    public void JsonNamesKeysAndShapesWithoutClrTypes()
    {
        var json = Catalog.Describe("GeneticAlgorithm").Bind<IAlgorithm<RealVector>>().ToPortable().ToJson();
        var root = JsonNode.Parse(json)!.AsObject();

        root.Select(property => property.Key).ShouldBe<string>(["version", "id", "isBound", "parameters"]);
        root.Remove("parameters");
        root.ToJsonString().ShouldBe("""{"version":1,"id":"GeneticAlgorithm","isBound":true}""");
        Parameter(json, "Mutator").ToJsonString().ShouldBe(
            """{"key":"Mutator","required":true,"nullable":false,"participation":"child","shape":{"kind":"configuration"}}""");
        foreach (var clr in new[] { "RealVector", "IOperator", "HEAL.", "System.", "`" })
            json.ShouldNotContain(clr);
    }

    [Fact]
    public void JsonWritesAKnownNullDefaultAndOmitsAnUnknownDefault()
    {
        var offset = ConfigurationCatalog.Discover(typeof(OptionalOffset).Assembly).Describe("Consumer.OptionalOffset").ToPortable();
        var json = offset.ToJson();

        Input(offset, "Amount").DefaultValue.ShouldBe(ConfigurationValue.Null);
        Input(offset, "Label").DefaultValue.ShouldBeNull();
        Parameter(json, "Amount").ToJsonString().ShouldBe(
            """{"key":"Amount","required":false,"nullable":true,"participation":"setting","shape":{"kind":"real"},"defaultValue":null}""");
        Parameter(json, "Label").ToJsonString().ShouldBe(
            """{"key":"Label","required":true,"nullable":true,"participation":"setting","shape":{"kind":"text"}}""");
    }

    [Fact]
    public void AConverterMakesAConsumerSettingPortableOnlyInItsCatalog()
    {
        var plain = ConfigurationCatalog.Discover(typeof(CoolingOffset).Assembly);
        var converted = plain.WithConverter(new KelvinConverter());
        var offset = new CoolingOffset(new Temperature(300.5));

        // Without the converter the setting has neither a portable shape nor a portable value.
        Start(plain).Shape.ShouldBe(new ParameterShape.Unknown());
        Should.Throw<InvalidOperationException>(() => plain.Export(offset)).Message.ShouldContain("Start");
        Start(converted).ShouldBe(new PortableParameterDescription("Start", true, false, ParameterParticipation.Setting,
            new ParameterShape.Real(), null));
        Start(converted.Where((id, _) => id == "Consumer.CoolingOffset")).Shape.ShouldBe(new ParameterShape.Real());
        var description = converted.Describe("Consumer.CoolingOffset").ToPortable().ToJson();
        Parameter(description, "Start")["shape"]!.ToJsonString().ShouldBe("""{"kind":"real"}""");

        var document = ConfigurationJson.Read(ConfigurationJson.Write(converted.Export(offset)));

        document.GetParameterValue("Start").ShouldBe(new ConfigurationValue.Real(300.5));
        converted.Build<CoolingOffset>(document).ShouldBe(offset);
        Should.Throw<InvalidOperationException>(() => plain.Build<CoolingOffset>(document)).Message.ShouldContain("Start");
    }

    [Fact]
    public void CancellationIsARuntimeInputEvenBeforeBinding()
    {
        // This terminator deliberately stays out of the shipped catalog.
        var description = new ConfigurationDescription("Test.Cancellation", typeof(CancellationTokenTerminator<>), new ConfigurationSettings());
        var portable = description.ToPortable();

        Input(portable, "CancellationToken").Shape.ShouldBe(new ParameterShape.Runtime());
        Parameter(portable.ToJson(), "CancellationToken")["shape"]!["kind"]!.GetValue<string>().ShouldBe("runtime");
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
        var unit = Input(description.ToPortable(), "Unit");

        description.Parameters["Unit"].DefaultValue.ShouldBe(OffsetUnit.Absolute);
        unit.DefaultValue.ShouldBe(new ConfigurationValue.Text("Absolute"));
        var draft = new ConfigurationDocument(new ConfigurationDefinition(description.Id, [("Label", ConfigurationValue.Null)]));
        var omitted = catalog.Build<OptionalOffset>(draft);
        omitted.Unit.ShouldBe(OffsetUnit.Absolute);
        catalog.Build<OptionalOffset>(draft.WithParameterValue("Unit", unit.DefaultValue!)).ShouldBe(omitted);
        catalog.Build<OptionalOffset>(draft.WithParameterValue("Unit", ConfigurationValue.Null)).Unit.ShouldBeNull();
    }

    [Fact]
    public void MissingConverterFieldsAreReportedAtTheSettingAndCancellationPropagates()
    {
        var catalog = ConfigurationCatalog.Discover(typeof(CoolingOffset).Assembly);
        var draft = new ConfigurationDocument(new ConfigurationDefinition("Consumer.CoolingOffset",
            [("Start", new ConfigurationValue.Data([]))]));
        var invalid = catalog.WithConverter(new RejectingConverter(new KeyNotFoundException("Missing kelvin.")));

        invalid.CheckBuild<CoolingOffset>(draft).Diagnostics.Single().ShouldBe(new ValidationDiagnostic("root.Start", "Missing kelvin."));
        invalid.CheckExport(new CoolingOffset(new Temperature(1))).Diagnostics.Single().Path.ShouldBe("Start");
        var cancelled = catalog.WithConverter(new RejectingConverter(new OperationCanceledException()));
        Should.Throw<OperationCanceledException>(() => cancelled.CheckBuild<CoolingOffset>(draft));
    }

    private sealed class RejectingConverter(Exception error) : IConfigurationValueConverter<Temperature>
    {
        public ParameterShape Describe() => new ParameterShape.Object([("kelvin", new ParameterShape.Real())]);
        public ConfigurationValue Encode(Temperature value) => throw error;
        public Temperature Decode(ConfigurationValue value) => throw error;
    }

    private static PortableParameterDescription Input(PortableConfigurationDescription description, string key)
    {
        return description.Parameters.Single(parameter => parameter.Key == key);
    }

    private static JsonNode Parameter(string json, string key)
    {
        return JsonNode.Parse(json)!["parameters"]!.AsArray().Single(parameter => parameter!["key"]!.GetValue<string>() == key)!;
    }

    private static PortableParameterDescription Start(ConfigurationCatalog catalog)
    {
        return Input(catalog.Describe("Consumer.CoolingOffset").Bind<IConfigurationNode<IAdaptation>>().ToPortable(), "Start");
    }
}

/// <summary>A consumer's setting type that the library has no portable representation for.</summary>
public readonly record struct Temperature(double Kelvin);

/// <summary>Represents a temperature as a real number of kelvin.</summary>
public sealed class KelvinConverter : IConfigurationValueConverter<Temperature>
{
    public ParameterShape Describe() => new ParameterShape.Real();

    public ConfigurationValue Encode(Temperature value) => value.Kelvin;

    public Temperature Decode(ConfigurationValue value)
    {
        return value is ConfigurationValue.Real kelvin ? new Temperature(kelvin.Value) : throw new InvalidOperationException("Expected kelvin.");
    }
}

/// <summary>A consumer's adaptation whose manually declared setting needs a converter.</summary>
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
