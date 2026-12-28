using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.Tests.Consumer;
using HEAL.HeuristicLib.Tests.TestSupport;
using Value = HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Tests.Configuration;

// A catalog uses the converters declared in the assemblies it scans, the library's own included.
public sealed class ConverterDiscoveryTests
{
    private static readonly ConfigurationCatalog Library = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);

    private static readonly ConfigurationCatalog Consumer = ConfigurationCatalog.Discover(typeof(WaypointOffset).Assembly);

    private static ConfigurationDocument Waypoint(Value target)
    {
        return new(new ConfigurationDefinition("Consumer.WaypointOffset", [("Target", target)]));
    }

    [Fact]
    public void WholeCoordinatesCanArriveAsJsonIntegers()
    {
        var document = ConfigurationJson.Read("""
            {"version":1,"root":{"type":"Consumer.WaypointOffset","parameters":{"Target":[1,2]}}}
            """);

        Consumer.Build<WaypointOffset>(document).Target.ShouldBe(new Waypoint(1, 2));
    }

    [Fact]
    public void TheLibraryConvertersAreOrdinaryDiscoveredConverters()
    {
        var positions = Library.Describe("RealVector.GaussianMutator").Parameters["Positions"];
        var minimum = Library.Describe("RealVector.UniformDistributedCreator").Parameters["Minimum"];

        positions.Shape.ShouldBe(new CountOrFractionConverter().Describe());
        minimum.Shape.ShouldBe(new RealVectorConverter().Describe());
        // The scanned library already supplies them, so a host cannot register a second conversion for the same type.
        Should.Throw<ArgumentException>(() => Library.WithConverter(new RealVectorConverter()));
        Should.Throw<ArgumentException>(() => Library.WithConverter(new CountOrFractionConverter()));
        Should.Throw<ArgumentException>(() => Library.WithConverter(new PermutationConverter()));
        Should.Throw<ArgumentException>(() => Library.WithConverter(new IntegerVectorConverter()));
        Should.Throw<ArgumentException>(() => Library.WithConverter(new BoolVectorConverter()));
        // A host that scans only its own assembly registers the library's converters like any other.
        Consumer.WithConverter(new RealVectorConverter()).WithConverter(new CountOrFractionConverter()).ShouldNotBeNull();
    }

    [Fact]
    public void BothCountOrFractionAlternativesSurviveExport()
    {
        var count = new GaussianMutator(CountOrFraction.FromCount(1), 0.1);
        var fraction = new GaussianMutator(CountOrFraction.FromFraction(1.0), 0.1);

        Library.Export(count).GetParameterValue("Positions").ShouldBe(new Value.Integer(1));
        Library.Export(fraction).GetParameterValue("Positions").ShouldBe(new Value.Real(1.0));
        Library.Build<GaussianMutator>(ConfigurationJson.Read(ConfigurationJson.Write(Library.Export(fraction)))).ShouldBe(fraction);
    }

    [Fact]
    public void ACountBeyondItsRangeIsNoWrongKindOfValue()
    {
        var document = Library.Export(new GaussianMutator(1, 0.1));

        Library.CheckBuild<GaussianMutator>(document.WithParameterValue("Positions", "half")).Diagnostics.ShouldHaveSingleItem()
            .ShouldReport(ConfigurationCodes.InvalidValue, "root.Positions", "expected an integer count or a real fraction.");
        Library.CheckBuild<GaussianMutator>(document.WithParameterValue("Positions", int.MaxValue + 1L)).Diagnostics.ShouldHaveSingleItem()
            .ShouldReport(ConfigurationCodes.ValueOutOfRange, "root.Positions", "cannot be represented by this setting.");
    }

    [Fact]
    public void AConverterInAConsumerAssemblyMakesItsSettingPortableWithoutRegistration()
    {
        var offset = new WaypointOffset(new Waypoint(1.5, -2));
        var filtered = Consumer.Where((id, _) => id == "Consumer.WaypointOffset");

        var document = ConfigurationJson.Read(ConfigurationJson.Write(filtered.Export(offset)));

        document.ShouldBe(Waypoint(new Value.Sequence([1.5, -2.0])));
        filtered.Build<IConfigurationNode<IAdaptation>>(document).ShouldBe(offset);
        filtered.Describe("Consumer.WaypointOffset").Parameters["Target"].Shape
            .ShouldBe(new ParameterShape.Sequence(new ParameterShape.Real()));
    }

    [Fact]
    public void EachItemOfADescribedSequenceIsCheckedAtItsOwnIndexBeforeTheConverterDecodes()
    {
        var items = Consumer.CheckBuild<WaypointOffset>(Waypoint(new Value.Sequence(["east", 2.5, Value.Null])));
        var whole = Consumer.CheckBuild<WaypointOffset>(Waypoint(new Value.Sequence([1.5, 2.5, 3.5])));
        var coordinates = Library.CheckBuild<UniformDistributedCreator>(new ConfigurationDocument(
            new ConfigurationDefinition("RealVector.UniformDistributedCreator", [("Minimum", new Value.Sequence([0, true]))])));

        Findings(items).ShouldBe(
        [
            (ConfigurationCodes.InvalidValue, "root.Target[0]", "expected a real number."),
            (ConfigurationCodes.InvalidValue, "root.Target[2]", "expected a real number.")
        ]);
        // Once every item fits, the converter judges the whole value.
        Findings(whole).ShouldBe([(ConfigurationCodes.InvalidValue, "root.Target", "expected two coordinates.")]);
        Findings(coordinates).ShouldBe([(ConfigurationCodes.InvalidValue, "root.Minimum[1]", "expected a real number.")]);
    }

    private static IEnumerable<(string Code, string Path, string Message)> Findings(ValidationReport report)
    {
        return report.Diagnostics.Select(diagnostic => (diagnostic.Code, diagnostic.Path, diagnostic.Message));
    }
}
