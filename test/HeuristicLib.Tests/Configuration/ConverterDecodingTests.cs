using System.Numerics;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using Shape = HEAL.HeuristicLib.Configuration.ParameterShape;
using Value = HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Tests.Configuration;

// A client can write 300.0 as 300. The catalog hands a converter each number in the kind that its shape names.
public sealed class ConverterDecodingTests
{
    private static readonly ConfigurationCatalog Catalog = ConfigurationCatalog.Discover(typeof(CoolingOffset).Assembly);

    private static readonly BigInteger LargestExactInteger = BigInteger.One << 53;

    private static readonly Shape CountOrFraction = new Shape.Choice([("Count", new Shape.Integer()), ("Fraction", new Shape.Real())]);

    private static readonly Shape SecondsOrName = new Shape.Choice([("Seconds", new Shape.Real()), ("Name", new Shape.Text())]);

    // integer: becomes the described real or decimal if that type holds it exactly. Every other value keeps its kind.
    public static TheoryData<Shape, Value, Value> Received => new()
    {
        { new Shape.Real(), 300, 300.0 },
        { new Shape.Real(), LargestExactInteger, 9007199254740992.0 },
        { new Shape.Real(), LargestExactInteger + 1, LargestExactInteger + 1 },
        { new Shape.Real(), 0.5m, 0.5m },
        { new Shape.Decimal(), 2, 2m },
        { new Shape.Decimal(), new BigInteger(decimal.MaxValue) + 1, new BigInteger(decimal.MaxValue) + 1 },
        { new Shape.Decimal(), 2.0, 2.0 },
        { new Shape.Integer(), 2.0, 2.0 },
        { new Shape.Unknown(), 2, 2 },
        // Items and fields follow their own shapes. The shape says nothing about an extra field.
        { new Shape.Sequence(new Shape.Sequence(new Shape.Real())), List(List(1, 2.5), List(3)), List(List(1.0, 2.5), List(3.0)) },
        { new Shape.Object([("Rate", new Shape.Real()), ("Count", new Shape.Integer())]), Fields(1), Fields(1.0) },
        // Both alternatives accept 1, so its kind selects one. Only one of them accepts 3.
        { CountOrFraction, 1, 1 },
        { CountOrFraction, 1.0, 1.0 },
        { SecondsOrName, 3, 3.0 },
        { SecondsOrName, "soon", "soon" }
    };

    [Theory]
    [MemberData(nameof(Received), DisableDiscoveryEnumeration = true)]
    public void AConverterReceivesEachNumberInTheKindItsShapeNames(Shape shape, Value stored, Value received)
    {
        var converter = new RecordingConverter(shape);

        Catalog.WithConverter(converter).CheckBuild<CoolingOffset>(Start(stored)).Diagnostics.ShouldBeEmpty();

        converter.Received.ShouldBe(received);
    }

    [Fact]
    public void AConverterThatReadsOnlyRealNumbersAcceptsExactIntegers()
    {
        var catalog = Catalog.WithConverter(new KelvinConverter());

        catalog.Build<CoolingOffset>(Start(300)).ShouldBe(new CoolingOffset(new Temperature(300)));
        catalog.CheckBuild<CoolingOffset>(Start(LargestExactInteger + 1)).Diagnostics.ShouldHaveSingleItem()
            .ShouldBe(new ValidationDiagnostic("root.Start", "Expected kelvin."));
    }

    private static Value List(params Value[] items) => new Value.Sequence([.. items]);

    private static Value Fields(Value rate) => new Value.Data([("Rate", rate), ("Count", 1), ("Extra", 1)]);

    private static ConfigurationDocument Start(Value value) => new(new ConfigurationDefinition("Consumer.CoolingOffset", [("Start", value)]));

    private sealed class RecordingConverter(Shape shape) : IConfigurationValueConverter<Temperature>
    {
        public Value? Received { get; private set; }

        public Shape Describe() => shape;

        public Value Encode(Temperature value) => throw new NotSupportedException();

        public Temperature Decode(Value value)
        {
            Received = value;
            return new Temperature(0);
        }
    }
}
