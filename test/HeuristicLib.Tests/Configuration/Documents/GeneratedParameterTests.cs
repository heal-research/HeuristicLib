using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.Tests.Consumer;
using Value = HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Tests.Configuration;

// The same reader constructs configurations with generated and handwritten descriptors.
public sealed class GeneratedParameterTests
{
    private static readonly ConfigurationCatalog Catalog =
        ConfigurationCatalog.Discover(typeof(GaussianMutator).Assembly, typeof(AnnotatedChain).Assembly, typeof(ConsumerOffset).Assembly);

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
        rebuilt.WithParameterValue("TournamentSize", 0.5).ShouldBe(selector with { TournamentSize = 0.5 });
    }

    [Fact]
    public void GeneratedDescriptorsTypeEachSlotInSourceOrder()
    {
        // Check the owner and value type of each descriptor at compile time.
        Parameter<AnnotatedChain, IConfigurationNode<IAdaptation>> first = AnnotatedChain.FirstParameter;
        Parameter<AnnotatedChain, int> rounds = AnnotatedChain.RoundsParameter;
        Parameter<AnnotatedChain, AnnotatedOffset> second = AnnotatedChain.SecondParameter;
        Parameter<AnnotatedChain, double> weight = AnnotatedChain.WeightParameter;
        Parameter<AnnotatedChain, bool> enabled = AnnotatedChain.EnabledParameter;
        Parameter<AnnotatedChain, double?> limit = AnnotatedChain.LimitParameter;
        Parameter<AnnotatedChain, int?> digits = AnnotatedChain.DigitsParameter;
        var shared = new AnnotatedOffset(0.25);
        var chain = new AnnotatedChain(shared, 2) { Second = shared, Weight = 0.5 };

        chain.GetParameters().ShouldBe<IParameter>([first, rounds, second, weight, enabled, limit, digits]);

        // A typed path through one slot changes the offset wherever the chain holds it.
        var offset = AnnotatedChain.SecondParameter.Then(AnnotatedOffset.OffsetParameter);
        var changed = chain.WithParameterValue(offset, 1.0);
        changed.ShouldBe(chain with { First = new AnnotatedOffset(1.0), Second = new AnnotatedOffset(1.0) });
        changed.First.ShouldBeSameAs(changed.Second);
    }

    // Both slots of the chain hold the same offset.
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

    [Fact]
    public void APropertyThatReplacesNullStillReceivesIt()
    {
        var document = new ConfigurationDocument(new ConfigurationDefinition("Consumer.AnnotatedLabel", [("Text", Value.Null)]));

        Catalog.Build<AnnotatedLabel>(document).Text.ShouldBe("none");
    }

    // Keeping a list that was built too early would leave nulls in it for good.
    [Fact]
    public void ReadingMixedParametersInAStaticInitializerFailsWithTheReason()
    {
        var error = Should.Throw<TypeInitializationException>(() => new EagerLabel().GetParameters());

        error.InnerException.ShouldBeOfType<InvalidOperationException>().Message.ShouldContain("SizeParameter is not initialized yet");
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
