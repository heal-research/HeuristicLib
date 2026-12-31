using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.Tests.TestSupport;

namespace HEAL.HeuristicLib.Tests.Configuration;

public sealed class CoreConverterTests
{
    private static readonly ConfigurationCatalog Catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);

    private static readonly long SevenYears = 1L << 51;

    // ticks: restored exactly below 2^51, about seven years, and at both ends of the range
    public static TheoryData<long> Ticks =>
        [0, 1, -1, 3, 12_345_678_901, SevenYears - 1, 1 - SevenYears, long.MaxValue, long.MinValue];

    [Theory]
    [MemberData(nameof(Ticks))]
    public void ATimeLimitIsRestoredToTheTick(long ticks)
    {
        var terminator = new AfterElapsedTimeTerminator<RealVector>(new TimeSpan(ticks));

        var json = ConfigurationJson.Write(Catalog.Export(terminator));

        Catalog.Build<AfterElapsedTimeTerminator<RealVector>>(ConfigurationJson.Read(json)).ShouldBe(terminator);
    }

    [Theory]
    [InlineData("""{"Seconds":90}""", 90)]
    [InlineData("""{"Seconds":0.5}""", 0.5)]
    public void ATimeLimitIsANumberOfSeconds(string json, double seconds)
    {
        Catalog.Build<AfterElapsedTimeTerminator<RealVector>>(TimeLimit(json)).MaximumElapsedTime.ShouldBe(TimeSpan.FromSeconds(seconds));
    }

    [Theory]
    [InlineData("90", ConfigurationCodes.InvalidValue)]
    [InlineData("\"00:01:30\"", ConfigurationCodes.InvalidValue)]
    [InlineData("""{"Minutes":1}""", ConfigurationCodes.InvalidValue)]
    [InlineData("""{"Seconds":1,"Minutes":1}""", ConfigurationCodes.InvalidValue)]
    [InlineData("""{"Seconds":{"$real":"NaN"}}""", ConfigurationCodes.InvalidValue)]
    [InlineData("""{"Seconds":1e12}""", ConfigurationCodes.ValueOutOfRange)]
    [InlineData("""{"Seconds":{"$real":"-Infinity"}}""", ConfigurationCodes.ValueOutOfRange)]
    public void AnotherFormOfATimeLimitIsReported(string json, string code)
    {
        var diagnostic = Catalog.CheckBuild<AfterElapsedTimeTerminator<RealVector>>(TimeLimit(json)).Diagnostics.ShouldHaveSingleItem();

        diagnostic.Code.ShouldBe(code);
        diagnostic.Location.ToString().ShouldBe("root.MaximumElapsedTime");
    }

    // The special values have a meaning in both settings: infinity leaves an objective out of a target and dominates a choice.
    [Fact]
    public void ListsOfNumbersKeepTheirSpecialValues()
    {
        var target = new TargetTerminator<RealVector>([1.0, double.PositiveInfinity, double.NaN]);
        var choice = new ChoosePerItemOperator<Mutation, RealVector>([new NoChangeOperator<Mutation, RealVector>(), new NoChangeOperator<Mutation, RealVector>()])
        {
            Weights = [0.25, double.PositiveInfinity]
        };

        Catalog.Build<TargetTerminator<RealVector>>(Reloaded(target)).Target.ShouldBe(target.Target);
        Catalog.Build<ChoosePerItemOperator<Mutation, RealVector>>(Reloaded(choice)).Weights.ShouldBe(choice.Weights);
    }

    [Fact]
    public void AnItemThatIsNoNumberIsReportedAtItsIndex()
    {
        var document = ConfigurationJson.Read("""{"version":1,"root":{"type":"TargetTerminator","parameters":{"Target":[1,"low"]}}}""");

        Catalog.CheckBuild<TargetTerminator<RealVector>>(document).Diagnostics.ShouldHaveSingleItem()
            .ShouldReport(ConfigurationCodes.InvalidValue, "root.Target[1]", "expected a real number.");
    }

    private static ConfigurationDocument Reloaded(IConfigurationNode configuration)
    {
        return ConfigurationJson.Read(ConfigurationJson.Write(Catalog.Export(configuration)));
    }

    private static ConfigurationDocument TimeLimit(string json)
    {
        return ConfigurationJson.Read($$"""{"version":1,"root":{"type":"AfterElapsedTimeTerminator","parameters":{"MaximumElapsedTime":{{json}} } } }""");
    }
}
