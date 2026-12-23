using System.Numerics;
using System.Text.Json.Nodes;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Tests.TestSupport;
using Value = HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Tests.Configuration;

// Built-in scalar settings keep their values through export, JSON and build, and reject values they cannot hold.
public sealed class ScalarSettingTests
{
    private static readonly ConfigurationCatalog Catalog = ConfigurationCatalog.Discover(typeof(ScalarSettingTests).Assembly)
        .Where((id, _) => id.StartsWith("Scalar.", StringComparison.Ordinal));

    // Rounding to nearest, ties to even, overflows from the midpoint above MaxValue and vanishes from half of Epsilon.
    private const double HalfOverflow = 65520;
    private static readonly double HalfVanishing = Math.Pow(2, -25);
    private static readonly double FloatOverflow = (double)float.MaxValue + Math.Pow(2, 103);
    private static readonly double FloatVanishing = Math.Pow(2, -150);

    // Each type at one extreme: an integral bound, the largest and smallest binary magnitudes with the special values, a
    // decimal bound and the code units next to the surrogate range.
    public static TheoryData<object, Value> Extremes => new()
    {
        { sbyte.MinValue, new Value.Integer(-128) },
        { byte.MaxValue, new Value.Integer(255) },
        { short.MinValue, new Value.Integer(-32768) },
        { ushort.MaxValue, new Value.Integer(65535) },
        { int.MinValue, new Value.Integer(-2147483648L) },
        { uint.MaxValue, new Value.Integer(4294967295L) },
        { long.MinValue, new Value.Integer(-(BigInteger.One << 63)) },
        { ulong.MaxValue, new Value.Integer((BigInteger.One << 64) - 1) },
        { Int128.MinValue, new Value.Integer(-(BigInteger.One << 127)) },
        { UInt128.MaxValue, new Value.Integer((BigInteger.One << 128) - 1) },
        { -(BigInteger.One << 200), new Value.Integer(-(BigInteger.One << 200)) },
        { Half.MaxValue, new Value.Real(65504) },
        { Half.Epsilon, new Value.Real(Math.Pow(2, -24)) },
        { Half.NegativeZero, new Value.Real(-0.0) },
        { Half.NaN, new Value.Real(double.NaN) },
        { Half.NegativeInfinity, new Value.Real(double.NegativeInfinity) },
        { float.MaxValue, new Value.Real(3.4028234663852886e38) },
        { float.Epsilon, new Value.Real(Math.Pow(2, -149)) },
        { -0f, new Value.Real(-0.0) },
        { float.NaN, new Value.Real(double.NaN) },
        { float.PositiveInfinity, new Value.Real(double.PositiveInfinity) },
        { double.MinValue, new Value.Real(double.MinValue) },
        { decimal.MinValue, new Value.DecimalNumber(decimal.MinValue) },
        { '\uD7FF', new Value.Text("\uD7FF") },
        { '\uE000', new Value.Text("\uE000") }
    };

    [Theory]
    [MemberData(nameof(Extremes))]
    public void AScalarSurvivesExportJsonAndBuildAlsoWhenNullable<T>(T value, Value encoded) where T : struct
    {
        var exported = Catalog.Export(new ScalarSetting<T>(value));
        var document = ConfigurationJson.Read(ConfigurationJson.Write(exported));
        var built = Catalog.Build<ScalarSetting<T>>(document);

        exported.GetParameterValue("Value").ShouldBe(encoded);
        document.ShouldBe(exported);
        built.Value.ShouldBe(value);
        // Equal zeros of opposite sign export differently.
        Catalog.Export(built).ShouldBe(exported);
        Catalog.Export(new ScalarSetting<T?>(value)).ShouldBe(exported);
        Catalog.Build<ScalarSetting<T?>>(document).Value.ShouldBe(value);
    }

    [Fact]
    public void EachScalarTypeIsDescribedByTheKindOfItsValues()
    {
        ParameterShape[] integers =
        [
            Shape<sbyte>(), Shape<byte>(), Shape<short>(), Shape<ushort>(), Shape<int>(), Shape<uint>(), Shape<long>(),
            Shape<ulong>(), Shape<Int128>(), Shape<UInt128>(), Shape<BigInteger>()
        ];
        ParameterShape[] reals = [Shape<Half>(), Shape<float>(), Shape<double>()];

        integers.ShouldAllBe(shape => shape is ParameterShape.Integer);
        reals.ShouldAllBe(shape => shape is ParameterShape.Real);
        Shape<decimal>().ShouldBeOfType<ParameterShape.Decimal>();
        Shape<char>().ShouldBeOfType<ParameterShape.Text>();
    }

    [Fact]
    public void ANullableScalarIsDescribedLikeItsTypeAndKeepsAnExplicitNull()
    {
        var input = Catalog.Describe("Scalar.Setting").Bind<ScalarSetting<Half?>>().Parameters["Value"];
        var document = Catalog.Export(new ScalarSetting<Half?>(null));

        (input.IsRequired, input.IsNullable, input.HasKnownDefault, input.Participation).ShouldBe((true, true, false, ParameterParticipation.Setting));
        input.Shape.ShouldBe(new ParameterShape.Real());
        document.GetParameterValue("Value").ShouldBe(Value.Null);
        Catalog.Build<ScalarSetting<Half?>>(ConfigurationJson.Read(ConfigurationJson.Write(document))).Value.ShouldBeNull();
    }

    [Fact]
    public void ConstructorDefaultsOfScalarTypesAreKnownWithoutConstruction()
    {
        var description = Catalog.Describe("Scalar.Defaults");
        var written = JsonNode.Parse(description.ToJson())!["parameters"]!.AsArray()
            .Select(input => (input!["key"]!.GetValue<string>(), input["defaultValue"]?.ToJsonString()));

        description.Parameters.Values.Select(input => (input.Name, input.DefaultValue)).ShouldBe<(string, object?)>(
            [("Count", (byte)200), ("Limit", (ushort)7), ("Rate", 0.25f), ("Separator", ';')], ignoreOrder: true);
        written.ShouldBe<(string, string?)>(
            [("Count", "200"), ("Limit", "7"), ("Rate", "0.25"), ("Separator", "\";\"")], ignoreOrder: true);
        Catalog.Build<ScalarDefaults>(new ConfigurationDocument(new ConfigurationDefinition("Scalar.Defaults"))).ShouldBe(new ScalarDefaults());
    }

    // Integers: a type takes every integer it holds exactly. One beyond its range, or beyond its largest run of consecutive
    // integers, does not fit.
    public static TheoryData<object, int> Bounds => new()
    {
        { sbyte.MinValue, -1 }, { sbyte.MaxValue, 1 }, { byte.MinValue, -1 }, { byte.MaxValue, 1 },
        { short.MinValue, -1 }, { short.MaxValue, 1 }, { ushort.MinValue, -1 }, { ushort.MaxValue, 1 },
        { int.MinValue, -1 }, { int.MaxValue, 1 }, { uint.MinValue, -1 }, { uint.MaxValue, 1 },
        { long.MinValue, -1 }, { long.MaxValue, 1 }, { ulong.MinValue, -1 }, { ulong.MaxValue, 1 },
        { Int128.MinValue, -1 }, { Int128.MaxValue, 1 }, { UInt128.MinValue, -1 }, { UInt128.MaxValue, 1 },
        { decimal.MinValue, -1 }, { decimal.MaxValue, 1 },
        { (Half)2048, 1 }, { Half.MaxValue, 32 }, { 16777216f, 1 }, { 9007199254740992.0, 1 }
    };

    [Theory]
    [MemberData(nameof(Bounds))]
    public void AnIntegerJustBeyondWhatATypeHoldsExactlyDoesNotFit<T>(T bound, int step) where T : INumber<T>
    {
        var integer = BigInteger.CreateTruncating(bound);

        Build<T>(new Value.Integer(integer)).ShouldBe(bound);
        Catalog.CheckBuild<ScalarSetting<T>>(Document(new Value.Integer(integer + step))).Diagnostics.ShouldHaveSingleItem()
            .ShouldReport(ConfigurationCodes.ValueOutOfRange, "root.Value", "cannot be represented by this setting.");
    }

    // Half and float: a finite real rounds to the nearest value, also just below the overflow midpoint and just above the
    // vanishing point.
    public static TheoryData<object, double> Rounded => new()
    {
        { 0.1f, 0.1 },
        { float.MaxValue, Math.BitDecrement(FloatOverflow) },
        { -float.Epsilon, -Math.BitIncrement(FloatVanishing) },
        { Half.MaxValue, Math.BitDecrement(HalfOverflow) },
        { Half.Epsilon, Math.BitIncrement(HalfVanishing) }
    };

    [Theory]
    [MemberData(nameof(Rounded))]
    public void AFiniteRealRoundsToTheNearestNarrowerValue<T>(T nearest, double real)
    {
        Build<T>(real).ShouldBe(nearest);
    }

    [Fact]
    public void ARealThatOverflowsOrVanishesInANarrowerTypeDoesNotFit()
    {
        Value[] lostByFloat = [FloatOverflow, -FloatOverflow, FloatVanishing, -FloatVanishing];
        Value[] lostByHalf = [HalfOverflow, -HalfOverflow, HalfVanishing, -HalfVanishing];

        lostByFloat.Where(Fits<float>).ShouldBeEmpty();
        lostByHalf.Where(Fits<Half>).ShouldBeEmpty();
        Misfit<float>(FloatOverflow).ShouldReport(ConfigurationCodes.ValueOutOfRange, "root.Value", "cannot be represented by this setting.");
    }

    [Fact]
    public void ADecimalTakesAnExactIntegerButNoBinaryRealAlsoAsASequenceItem()
    {
        var sequences = Catalog.WithConverter(new DecimalsConverter());

        Build<decimal>(2).ShouldBe(2m);
        Fits<decimal>(2.0).ShouldBeFalse();
        sequences.CheckBuild<ScalarSetting<ValueArray<decimal>>>(Document(new Value.Sequence([1, 2.5m]))).IsValid.ShouldBeTrue();
        sequences.CheckBuild<ScalarSetting<ValueArray<decimal>>>(Document(new Value.Sequence([2.5m, 2.5]))).Diagnostics.ShouldHaveSingleItem()
            .ShouldReport(ConfigurationCodes.InvalidValue, "root.Value[1]", "expected a decimal number.");
        sequences.CheckBuild<ScalarSetting<ValueArray<decimal>>>(Document(new Value.Sequence([new Value.Integer(BigInteger.One << 200)]))).Diagnostics
            .ShouldHaveSingleItem().ShouldReport(ConfigurationCodes.ValueOutOfRange, "root.Value[0]", "cannot be represented by this setting.");
    }

    // A character is exactly one UTF-16 code unit outside the surrogate range, stored as text.
    [Fact]
    public void ACharacterIsOneCodeUnitOutsideTheSurrogateRange()
    {
        Value[] misfits = ["", "ab", "\uD83D\uDE00", "\uD800", "\uDFFF", 120];

        misfits.Where(Fits<char>).ShouldBeEmpty();
        Misfit<char>("ab").ShouldReport(ConfigurationCodes.InvalidValue, "root.Value", "expected a single character.");
        Should.Throw<InvalidOperationException>(() => Document('\uD800'));
        Catalog.CheckExport(new ScalarSetting<char>('\uDFFF')).Diagnostics.ShouldHaveSingleItem()
            .ShouldReport(ConfigurationCodes.UnrepresentableValue, "Value", "a surrogate is not a whole character.");
    }

    [Fact]
    public void AnEnumerationIsStoredByTheNameOfItsValue()
    {
        Misfit<ConfigurationCompatibility>("Unknown").ShouldReport(ConfigurationCodes.InvalidValue, "root.Value",
            "expected one of Compatible, Conditional, Incompatible.");
        Catalog.CheckExport(new ScalarSetting<ConfigurationCompatibility>((ConfigurationCompatibility)7)).Diagnostics.ShouldHaveSingleItem()
            .ShouldReport(ConfigurationCodes.UnrepresentableValue, "Value", "'7' is not a named value of ConfigurationCompatibility.");
    }

    [Fact]
    public void ImplicitConversionsKeepTheKindOfEachScalarType()
    {
        Value[] converted = [(sbyte)-1, (byte)1, (short)-1, (ushort)1, Int128.MinValue, UInt128.MaxValue, BigInteger.One << 200, (Half)0.5, 0.1f, 'x'];

        converted.ShouldBe(
        [
            new Value.Integer(-1), new Value.Integer(1), new Value.Integer(-1), new Value.Integer(1),
            new Value.Integer(-(BigInteger.One << 127)), new Value.Integer((BigInteger.One << 128) - 1), new Value.Integer(BigInteger.One << 200),
            new Value.Real(0.5), new Value.Real(0.100000001490116119384765625), new Value.Text("x")
        ]);
    }

    private static ConfigurationDocument Document(Value value) => new(new ConfigurationDefinition("Scalar.Setting", [("Value", value)]));

    private static T Build<T>(Value value) => Catalog.Build<ScalarSetting<T>>(Document(value)).Value;

    private static bool Fits<T>(Value value) => Catalog.CheckBuild<ScalarSetting<T>>(Document(value)).IsValid;

    private static ValidationDiagnostic Misfit<T>(Value value)
    {
        return Catalog.CheckBuild<ScalarSetting<T>>(Document(value)).Diagnostics.ShouldHaveSingleItem();
    }

    private static ParameterShape Shape<T>() => Catalog.Describe("Scalar.Setting").Bind<ScalarSetting<T>>().Parameters["Value"].Shape;

    [Configuration("Scalar.Setting")]
    public sealed record ScalarSetting<T>(T Value) : IConfigurationNode
    {
        public static Parameter<ScalarSetting<T>, T> ValueParameter { get; } =
            new(nameof(Value), static node => node.Value, static (node, value) => node with { Value = value });

        public static IReadOnlyList<IParameter> Parameters => [ValueParameter];

        public IReadOnlyList<IParameter> GetParameters() => Parameters;
    }

    [Configuration("Scalar.Defaults")]
    public sealed record ScalarDefaults(byte Count = 200, char Separator = ';', float Rate = 0.25f, ushort? Limit = 7) : IConfigurationNode
    {
        public static Parameter<ScalarDefaults, byte> CountParameter { get; } =
            new(nameof(Count), static node => node.Count, static (node, value) => node with { Count = value });

        public static Parameter<ScalarDefaults, char> SeparatorParameter { get; } =
            new(nameof(Separator), static node => node.Separator, static (node, value) => node with { Separator = value });

        public static Parameter<ScalarDefaults, float> RateParameter { get; } =
            new(nameof(Rate), static node => node.Rate, static (node, value) => node with { Rate = value });

        public static Parameter<ScalarDefaults, ushort?> LimitParameter { get; } =
            new(nameof(Limit), static node => node.Limit, static (node, value) => node with { Limit = value });

        public static IReadOnlyList<IParameter> Parameters { get; } = [CountParameter, SeparatorParameter, RateParameter, LimitParameter];

        public IReadOnlyList<IParameter> GetParameters() => Parameters;
    }

    // Element shapes are applied before Decode, so Decode sees only decimal numbers.
    private sealed class DecimalsConverter : IConfigurationValueConverter<ValueArray<decimal>>
    {
        public ParameterShape Describe() => new ParameterShape.Sequence(new ParameterShape.Decimal());

        public Value Encode(ValueArray<decimal> value) => new Value.Sequence([.. value.Select(item => (Value)item)]);

        public ValueArray<decimal> Decode(Value value)
        {
            return [.. ((Value.Sequence)value).Items.Select(item => ((Value.DecimalNumber)item).Value)];
        }
    }
}
