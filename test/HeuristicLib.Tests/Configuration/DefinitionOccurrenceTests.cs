using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Encodings.RealVectors;
using Value = HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Tests.Configuration;

/// <summary>A reference is checked at each use and built once. Each inline occurrence is checked and built alone.</summary>
public sealed class DefinitionOccurrenceTests
{
    private static readonly ConfigurationCatalog Catalog =
        ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly, typeof(CoolingOffset).Assembly)
            .Where((id, type) => type.Assembly == typeof(GeneticAlgorithm<>).Assembly ||
                id == "Consumer.CoolingOffset");

    private static readonly ConfigurationDefinition Algorithm = new("GeneticAlgorithm",
    [
        ("Creator", new ConfigurationDefinition("RealVector.UniformDistributedCreator")),
        ("Crossover", new ConfigurationDefinition("RealVector.DiscreteCrossover")),
        ("Mutator", new ConfigurationDefinition("RealVector.GaussianMutator",
            [("Positions", 1), ("MutationStrength", 0.1)]))
    ]);

    [Theory]
    [InlineData("Algorithms[0]")] // a counter in a cycle whose other algorithm supplies the search state
    [InlineData("Mutator")] // a generic selector whose candidate no use can supply
    public void AMisfitReferenceIsReportedAtItsUse(string path)
    {
        var (owner, misfit) = path == "Mutator"
            ? (Algorithm, new ConfigurationDefinition("TournamentSelector", [("TournamentSize", 3)]))
            : (new ConfigurationDefinition("CycleAlgorithm", [("Algorithms", new Value.Sequence([Algorithm, Algorithm]))]),
                new ConfigurationDefinition("Counter"));
        var valid = new ConfigurationDocument(owner);
        var invalid = valid.WithDefinition("misfit", misfit).WithParameterValue(path, new Value.Reference("misfit"));

        Catalog.CheckBuild<IAlgorithm<RealVector>>(valid).Diagnostics.ShouldBeEmpty();
        Catalog.CheckBuild<IAlgorithm<RealVector>>(invalid).Diagnostics.ShouldContain(d => d.Path == $"root.{path}");
        Should.Throw<InvalidOperationException>(() => Catalog.Build<IAlgorithm<RealVector>>(invalid))
            .Message.ShouldContain($"root.{path}:");
    }

    // The same definition object inline twice is two occurrences. A reference used twice is one.
    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 1)]
    public void BuildDecodesACustomSettingOncePerOccurrence(bool shared, int decodes)
    {
        var converter = new CountingConverter();
        var cooling = new ConfigurationDefinition("Consumer.CoolingOffset", [("Start", 300.5)]);
        var mutator = new ConfigurationDefinition("RealVector.GaussianMutator",
            [("Positions", 1), ("MutationStrength", 0.1), ("MutationStrengthAdaptation", cooling)]);
        Value item = shared ? new Value.Reference("mutator") : mutator;
        var document = new ConfigurationDocument(new ConfigurationDefinition("PipelineMutator",
            [("ChildOperators", new Value.Sequence([item, item]))]));
        if (shared)
            document = document.WithDefinition("mutator", mutator);

        var pipeline = Catalog.WithConverter(converter).Build<IOperator<Mutation, RealVector>>(document)
            .ShouldBeOfType<PipelineMutator<RealVector>>();

        converter.Decodes.ShouldBe(decodes);
        var expected = new CoolingOffset(new Temperature(300.5));
        var adaptations = pipeline.ChildOperators
            .Select(child => ((GaussianMutator)child).MutationStrengthAdaptation).ToArray();
        adaptations.ShouldAllBe(adaptation => expected.Equals(adaptation));
        ReferenceEquals(adaptations[0], adaptations[1]).ShouldBe(shared);
    }

    [Fact]
    public void DefinitionIdsContainingPathSyntaxCannotOverwriteAnInlineSetting()
    {
        static ConfigurationDefinition Mutator(double strength) =>
            new("RealVector.GaussianMutator", [("Positions", 1), ("MutationStrength", strength)]);
        static ConfigurationDefinition Pipeline(params Value[] items) =>
            new("PipelineMutator", [("ChildOperators", new Value.Sequence([.. items]))]);

        const string second = "first].ChildOperators[0";
        var document = new ConfigurationDocument(Pipeline(new Value.Reference("first"), new Value.Reference(second)),
            [("first", Pipeline(Mutator(0.1))), (second, Mutator(0.2))]);

        var pipeline = Catalog.Build<PipelineMutator<RealVector>>(document);
        pipeline.GetParameterValue("ChildOperators[0].ChildOperators[0].MutationStrength").ShouldBe(0.1);
        pipeline.GetParameterValue("ChildOperators[1].MutationStrength").ShouldBe(0.2);
    }

    private sealed class CountingConverter : IConfigurationValueConverter<Temperature>
    {
        private readonly KelvinConverter kelvin = new();

        public int Decodes { get; private set; }

        public ParameterShape Describe() => kelvin.Describe();

        public ConfigurationValue Encode(Temperature value) => kelvin.Encode(value);

        public Temperature Decode(ConfigurationValue value)
        {
            Decodes++;
            return kelvin.Decode(value);
        }
    }
}
