using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Prototypes.Consumer;
using Value = HEAL.HeuristicLib.Prototypes.Documents.ConfigurationValue;

namespace HEAL.HeuristicLib.Prototypes.Documents.Tests;

/// <summary>The same reader constructs configurations with generated and handwritten descriptors.</summary>
public sealed class GeneratedParameterTests
{
    private static readonly ConfigurationCatalog Catalog =
        ConfigurationCatalog.Discover(typeof(GaussianMutator).Assembly, typeof(AnnotatedChain).Assembly, typeof(TaggedTournament<>).Assembly);

    // Only constructor arguments and required members, with a manual configuration in the first slot.
    private static readonly ConfigurationDocument Draft = new(new ConfigurationDefinition("Consumer.AnnotatedChain",
    [
        ("First", new ConfigurationDefinition("Consumer.FixedOffset", [("Offset", 1.0)])),
        ("Rounds", 2),
        ("Second", new ConfigurationDefinition("Consumer.AnnotatedOffset", [("Offset", 0.5)])),
        ("Weight", 0.5)
    ]));

    [Fact]
    public void GeneratingParametersDoesNotOptTheRecordIntoDiscovery()
    {
        var offset = new LocalOffset(0.25);
        var mutator = new GaussianMutator(1, 0.5) { MutationStrengthAdaptation = offset };

        var tuned = LocalOffset.OffsetParameter.With(offset, 0.75);
        var updated = mutator.WithParameterValue("MutationStrengthAdaptation.Offset", 0.75);

        updated.MutationStrengthAdaptation.ShouldBe(tuned);
        offset.Offset.ShouldBe(0.25);
        Catalog.Types.Values.ShouldNotContain(typeof(LocalOffset));
        Should.Throw<InvalidOperationException>(() => Catalog.Export(mutator)).Message.ShouldContain("MutationStrengthAdaptation");
    }

    [Fact]
    public void TwoGeneratedSlotsShareOneChildAfterConstruction()
    {
        var document = Draft.WithParameterValue("First", new ConfigurationValue.Reference("shared"))
            .WithParameterValue("Second", new ConfigurationValue.Reference("shared"))
            .WithDefinition("shared", new ConfigurationDefinition("Consumer.AnnotatedOffset", [("Offset", 0.25)]));

        var chain = Catalog.Build<AnnotatedChain>(document);

        chain.First.ShouldBeSameAs(chain.Second);
        chain.Second.Offset.ShouldBe(0.25);
        chain.Rounds.ShouldBe(2);
        chain.Weight.ShouldBe(0.5);
    }

    [Fact]
    public void GenericSelectorKeepsTheBaseParameterAndBindsFromItsSlot()
    {
        var selector = new TaggedTournament<RealVector>(3) { Label = "parents" };
        var document = Catalog.Export(selector);

        var rebuilt = Catalog.Build<IOperator<Selection, RealVector>>(document)
            .ShouldBeOfType<TaggedTournament<RealVector>>();

        rebuilt.ShouldBe(selector);
        rebuilt.GetParameters().ShouldBe<IParameter>(
            [TournamentSelector<RealVector>.TournamentSizeParameter, TaggedTournament<RealVector>.LabelParameter]);
        rebuilt.WithParameterValue("TournamentSize", 5).ShouldBe(selector with { TournamentSize = 5 });
    }

    [Fact]
    public void GeneratedDescriptorsTypeEachSlotInSourceOrder()
    {
        // Declared types check the kinds at compile time: a child is a place in the graph, a scalar is data.
        Parameter<AnnotatedChain, IConfigurationNode<IAdaptation>> first = AnnotatedChain.FirstParameter;
        SettingParameter<AnnotatedChain, int> rounds = AnnotatedChain.RoundsParameter;
        Parameter<AnnotatedChain, AnnotatedOffset> second = AnnotatedChain.SecondParameter;
        SettingParameter<AnnotatedChain, double> weight = AnnotatedChain.WeightParameter;
        SettingParameter<AnnotatedChain, bool> enabled = AnnotatedChain.EnabledParameter;
        SettingParameter<AnnotatedChain, double?> limit = AnnotatedChain.LimitParameter;
        SettingParameter<AnnotatedChain, int?> digits = AnnotatedChain.DigitsParameter;
        var shared = new AnnotatedOffset(0.25);
        var chain = new AnnotatedChain(shared, 2) { Second = shared, Weight = 0.5 };

        chain.GetParameters().ShouldBe<IParameter>([first, rounds, second, weight, enabled, limit, digits]);

        // A typed path through one slot changes the offset wherever the chain holds it.
        var offset = AnnotatedChain.SecondParameter.Then(AnnotatedOffset.OffsetParameter);
        var changed = chain.WithParameterValue(offset, 1.0);
        changed.ShouldBe(chain with { First = new AnnotatedOffset(1.0), Second = new AnnotatedOffset(1.0) });
        changed.First.ShouldBeSameAs(changed.Second);
    }

    // A manual mutator holds a generated chain whose two slots hold one generated offset.
    [Fact]
    public void ExportedGraphRebuildsWithTheOffsetBothSlotsShare()
    {
        var shared = new AnnotatedOffset(0.25);
        var mutator = new GaussianMutator(1, 0.1)
        {
            MutationStrengthAdaptation = new AnnotatedChain(shared, 3)
            {
                Second = shared,
                Weight = 0.5,
                Enabled = false,
                Limit = null,
                Digits = 2
            }
        };

        var document = ConfigurationJson.Read(ConfigurationJson.Write(Catalog.Export(mutator)));
        var rebuilt = Catalog.Build<GaussianMutator>(document);

        rebuilt.ShouldBe(mutator);
        var chain = rebuilt.MutationStrengthAdaptation.ShouldBeOfType<AnnotatedChain>();
        chain.First.ShouldBeSameAs(chain.Second);
    }

    [Fact]
    public void OmittedSettingsKeepTheirInitializers()
    {
        var expected = new AnnotatedChain(new ConsumerOffset(1.0), 2)
        {
            Second = new AnnotatedOffset(0.5),
            Weight = 0.5
        };

        Catalog.Build<AnnotatedChain>(Draft).ShouldBe(expected);
        // An explicit null replaces a default that is not null.
        var unlimited = Draft.WithParameterValue("Limit", Value.Null);
        Catalog.Build<AnnotatedChain>(unlimited).ShouldBe(expected with { Limit = null });
    }

    // Each row breaks one slot of the draft. The reader reports its path.
    [Theory]
    [InlineData(Edit.Remove, "Rounds")] // constructor argument
    [InlineData(Edit.Remove, "Weight")] // required member
    [InlineData(Edit.Remove, "Second.Offset")] // constructor argument of a generated child
    [InlineData(Edit.Null, "First")] // constructor argument that is not nullable
    [InlineData(Edit.Null, "Enabled")] // optional setting that is not nullable
    [InlineData(Edit.Fraction, "Digits")] // nullable count
    [InlineData(Edit.Fraction, "Strength")] // unknown setting
    [InlineData(Edit.ManualOffset, "Second")] // configuration that does not fit the concrete slot
    public void ReaderReportsThePathOfTheInvalidSlot(Edit edit, string path)
    {
        var invalid = edit switch
        {
            Edit.Remove => Draft.WithoutParameterValue(path),
            Edit.Null => Draft.WithParameterValue(path, Value.Null),
            Edit.Fraction => Draft.WithParameterValue(path, 0.5),
            _ => Draft.WithParameterValue(path, new ConfigurationDefinition("Consumer.FixedOffset", [("Offset", 0.5)]))
        };

        Should.Throw<InvalidOperationException>(() => Catalog.Build<AnnotatedChain>(invalid)).Message.ShouldContain(path);
    }

    // A host's selection also applies to generated configurations, at the root and below it.
    [Theory]
    [InlineData("Consumer.AnnotatedChain")]
    [InlineData("Consumer.AnnotatedOffset")]
    public void FilteredCatalogRejectsAnExcludedGeneratedConfiguration(string excluded)
    {
        var catalog = Catalog.Where((id, _) => id != excluded);

        Should.Throw<InvalidOperationException>(() => catalog.Build<AnnotatedChain>(Draft)).Message.ShouldContain(excluded);
    }

    public enum Edit
    {
        Remove,
        Null,
        Fraction,
        ManualOffset
    }
}

/// <summary>A generated leaf. Its one setting reaches the constructor.</summary>
[Configuration("Consumer.AnnotatedOffset")]
public sealed partial record AnnotatedOffset : IConfigurationNode<IAdaptation>
{
    public AnnotatedOffset(double offset)
    {
        Offset = offset;
    }

    [Parameter]
    public double Offset { get; init; }

    public IAdaptation CreateExecutionNode(ResolutionScope scope) => new AdaptedOffset { Offset = Offset };
}

/// <summary>A generated composite with an interface slot and a concrete slot, which can hold the same offset.</summary>
/// <remarks>It covers constructor arguments, required members, initializer defaults and nullable settings.</remarks>
[Configuration("Consumer.AnnotatedChain")]
public sealed partial record AnnotatedChain : IConfigurationNode<IAdaptation>
{
    public AnnotatedChain(IConfigurationNode<IAdaptation> first, int rounds)
    {
        First = first;
        Rounds = rounds;
    }

    [Parameter]
    public IConfigurationNode<IAdaptation> First { get; init; }

    /// <summary>How often the second adaptation follows the first.</summary>
    [Parameter]
    public int Rounds { get; init; }

    [Parameter]
    public required AnnotatedOffset Second { get; init; }

    /// <summary>The share of the chained change added to the base value.</summary>
    [Parameter]
    public required double Weight { get; init; }

    [Parameter]
    public bool Enabled { get; init; } = true;

    /// <summary>The largest result, or none when null.</summary>
    [Parameter]
    public double? Limit { get; init; } = 100.0;

    /// <summary>The decimal digits to round the result to, or none when null.</summary>
    [Parameter]
    public int? Digits { get; init; }

    public IAdaptation CreateExecutionNode(ResolutionScope scope)
    {
        throw new NotSupportedException("Only its construction is under test.");
    }
}
