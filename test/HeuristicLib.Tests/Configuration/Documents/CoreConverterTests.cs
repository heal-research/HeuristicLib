using HEAL.HeuristicLib.BoolVectors;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.IntegerVectors;
using HEAL.HeuristicLib.Permutations;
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
        var choice = new ChoosePerItemOperator<Mutation, RealVector>([new NoChangeMutator<RealVector>(), new NoChangeMutator<RealVector>()])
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

    [Fact]
    public void CandidatesOfWholeNumbersAndBitsAreRestored()
    {
        ShouldRestore(new PermutationConverter(), Permutation.Create(2, 0, 1), Permutation.Range(0));
        ShouldRestore(new IntegerVectorConverter(), IntegerVector.Create(int.MinValue, 0, int.MaxValue), new IntegerVector());
        ShouldRestore(new BoolVectorConverter(), BoolVector.Create(true, false, true), new BoolVector());

        static void ShouldRestore<T>(IConfigurationValueConverter<T> converter, params T[] candidates)
        {
            foreach (var candidate in candidates)
                converter.Decode(converter.Encode(candidate)).ShouldBe(candidate);
        }
    }

    public static TheoryData<IConfigurationNode, string, string, string, string> Candidates => new()
    {
        // The setting, its JSON, a value of another kind, where that is reported and what is expected there.
        { Setting(Permutation.Create(1, 0)), "[1,0]", "[1,0.5]", "[1]", "expected an integer." },
        { Setting(IntegerVector.Create(-3, 4)), "[-3,4]", "\"3\"", "", "expected a sequence of integers." },
        { Setting(BoolVector.Create(false, true)), "[false,true]", "[false,1]", "[1]", "expected a boolean." }
    };

    [Theory]
    [MemberData(nameof(Candidates), DisableDiscoveryEnumeration = true)]
    public void TheCatalogHandlesACandidateSetting(IConfigurationNode setting, string stored, string other, string path, string expected)
    {
        var json = ConfigurationJson.Write(SettingCatalog.Export(setting));
        var wrong = json.Replace(stored, other);
        var schema = SettingCatalog.ToJsonSchema(setting.GetType());

        json.ShouldContain($"\"Value\":{stored}");
        SettingCatalog.Build(ConfigurationJson.Read(json), setting.GetType()).ShouldBe(setting);
        JsonSchemaEvaluator.Accepts(schema, json).ShouldBeTrue();
        JsonSchemaEvaluator.Accepts(schema, wrong).ShouldBeFalse();
        SettingCatalog.CheckBuild(ConfigurationJson.Read(wrong), setting.GetType()).Diagnostics.ShouldHaveSingleItem()
            .ShouldReport(ConfigurationCodes.InvalidValue, $"root.Value{path}", expected);
    }

    // Only the converter can see that these values fit no candidate, although each item is an integer.
    [Fact]
    public void AnIntegerSequenceThatIsNoCandidateIsReported()
    {
        var repeated = new ConfigurationDocument(new ConfigurationDefinition("Scalar.Setting",
            [("Value", new ConfigurationValue.Sequence([0, 0]))]));
        var tooLarge = new ConfigurationDocument(new ConfigurationDefinition("Scalar.Setting",
            [("Value", new ConfigurationValue.Sequence([1L << 31]))]));

        SettingCatalog.CheckBuild<ScalarSettingTests.ScalarSetting<Permutation>>(repeated).Diagnostics.ShouldHaveSingleItem()
            .ShouldReport(ConfigurationCodes.InvalidValue, "root.Value", "The provided elements do not form a valid permutation.");
        SettingCatalog.CheckBuild<ScalarSettingTests.ScalarSetting<IntegerVector>>(tooLarge).Diagnostics.ShouldHaveSingleItem()
            .ShouldReport(ConfigurationCodes.ValueOutOfRange, "root.Value", "item 0 cannot be represented as a 32-bit integer.");
    }

    private static readonly ConfigurationCatalog SettingCatalog =
        ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly, typeof(ScalarSettingTests).Assembly);

    private static ScalarSettingTests.ScalarSetting<T> Setting<T>(T value) => new(value);

    [Fact]
    public void AnotherFormOfACandidateIsRejected()
    {
        ConfigurationValue number = 1;
        ConfigurationValue tooLarge = new ConfigurationValue.Sequence([0, (long)int.MaxValue + 1]);
        ConfigurationValue twice = new ConfigurationValue.Sequence([0, 0]);

        Should.Throw<InvalidOperationException>(() => new PermutationConverter().Decode(number))
            .Message.ShouldBe("expected a sequence of integers.");
        Should.Throw<InvalidOperationException>(() => new BoolVectorConverter().Decode(number))
            .Message.ShouldBe("expected a sequence of Boolean values.");
        Should.Throw<InvalidOperationException>(() => new BoolVectorConverter().Decode(twice))
            .Message.ShouldBe("item 0 is not a Boolean value.");
        Should.Throw<OverflowException>(() => new IntegerVectorConverter().Decode(tooLarge)).Message.ShouldStartWith("item 1 ");
        Should.Throw<ArgumentException>(() => new PermutationConverter().Decode(twice));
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
