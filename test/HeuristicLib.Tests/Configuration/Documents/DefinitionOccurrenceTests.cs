using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.RealVectors;
using Value = HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Tests.Configuration;

// A reference is checked at each use and built once. Each inline occurrence is checked and built alone.
public sealed class DefinitionOccurrenceTests
{
    private static readonly ConfigurationCatalog Catalog =
        ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly, typeof(CoolingOffset).Assembly)
            .Where((id, type) => type.Assembly == typeof(GeneticAlgorithm<>).Assembly
                || id == "Consumer.CoolingOffset" || id.StartsWith("Variance.", StringComparison.Ordinal));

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

    // The finding belongs to the definition, so two uses report it once. The identifier stays one key, whatever it contains.
    [Theory]
    [InlineData("mutation.v2", "definitions[\"mutation.v2\"].MutationStrength")]
    [InlineData("x\"].Algorithms[0", "definitions[\"x\\\"].Algorithms[0\"].MutationStrength")]
    public void AFindingInASharedDefinitionIsReportedOnceAtTheDefinition(string id, string path)
    {
        var cycle = new ConfigurationDocument(new ConfigurationDefinition("CycleAlgorithm", [("Algorithms", new Value.Sequence([Algorithm, Algorithm]))]))
            .WithDefinition(id, new ConfigurationDefinition("RealVector.GaussianMutator", [("Positions", 1), ("MutationStrength", "strong")]))
            .WithParameterValue("Algorithms[0].Mutator", new Value.Reference(id))
            .WithParameterValue("Algorithms[1].Mutator", new Value.Reference(id));

        var diagnostic = Catalog.CheckBuild<IAlgorithm<RealVector>>(cycle).Diagnostics.ShouldHaveSingleItem();

        diagnostic.Code.ShouldBe(ConfigurationCodes.InvalidValue);
        diagnostic.Location.Segments.ShouldBe([
            new ValidationSegment.Name("definitions"), new ValidationSegment.Key(id), new ValidationSegment.Name("MutationStrength")]);
        diagnostic.Path.ShouldBe(path);
    }

    // fit: CLR assignability of a closed child to a closed slot. Out widens reference-type arguments only.
    [Theory]
    [InlineData("Adaptation", typeof(CovariantScale), false)] // library contract, as in the Gaussian mutator's adaptation slot
    [InlineData("Adaptation", typeof(CovariantScale), true)]
    [InlineData("Variant", typeof(TextVariant), false)] // consumer contract
    [InlineData("Variant", typeof(TextVariant), true)]
    public void ACovariantChildFitsInlineAndByReference(string slot, Type child, bool referenced)
    {
        var parameter = Catalog.Describe("Variance.Owner").Parameters[slot];
        var id = Catalog.Types.Single(pair => pair.Value == child).Key;
        child.IsAssignableTo(parameter.ValueType).ShouldBeTrue();

        Catalog.FindCompatible(parameter).Single(match => match.Description.Id == id).Compatibility
            .ShouldBe(ConfigurationCompatibility.Compatible);
        Catalog.Describe(id).Bind(parameter.ValueType).ConfigurationType.ShouldBe(child);
        var document = Owning(slot, id, referenced);
        Catalog.CheckBuild<VarianceOwner>(document).Diagnostics.ShouldBeEmpty();
        var owner = Catalog.Build<VarianceOwner>(document);
        owner.GetParameterValue(slot).ShouldBeOfType(child);
        // A single use exports inline.
        var exported = Catalog.Export(owner);
        exported.GetParameterValue(slot).ShouldBe(new ConfigurationDefinition(id));
        Catalog.CheckBuild<VarianceOwner>(exported).Diagnostics.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("Invariant", typeof(InvariantScale), false)] // invariant parameter
    [InlineData("Invariant", typeof(InvariantScale), true)]
    [InlineData("Narrow", typeof(BroadAdaptation), false)] // narrowing direction
    [InlineData("Narrow", typeof(BroadAdaptation), true)]
    [InlineData("Variant", typeof(NumberVariant), false)] // value-type argument, although object accepts int
    [InlineData("Variant", typeof(NumberVariant), true)]
    public void AChildThatIsNotAssignableIsRejectedInlineAndByReference(string slot, Type child, bool referenced)
    {
        var parameter = Catalog.Describe("Variance.Owner").Parameters[slot];
        var id = Catalog.Types.Single(pair => pair.Value == child).Key;
        child.IsAssignableTo(parameter.ValueType).ShouldBeFalse();

        Catalog.FindCompatible(parameter).Single(match => match.Description.Id == id).Compatibility
            .ShouldBe(ConfigurationCompatibility.Incompatible);
        Should.Throw<InvalidOperationException>(() => Catalog.Describe(id).Bind(parameter.ValueType));
        var document = Owning(slot, id, referenced);
        var diagnostic = Catalog.CheckBuild<VarianceOwner>(document).Diagnostics.ShouldHaveSingleItem();
        diagnostic.Code.ShouldBe(ConfigurationCodes.IncompatibleType);
        diagnostic.Path.ShouldBe($"root.{slot}");
        diagnostic.Message.ShouldContain("does not fit");
        Should.Throw<InvalidOperationException>(() => Catalog.Build<VarianceOwner>(document));
    }

    // Open inference stays exact: the slot's argument binds the candidate's, as without variance.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnOpenChildTakesTheArgumentOfACovariantSlot(bool referenced)
    {
        var parameter = Catalog.Describe("Variance.Owner").Parameters["Variant"];

        var match = Catalog.FindCompatible(parameter).Single(match => match.Description.Id == "Variance.Generic");
        match.Compatibility.ShouldBe(ConfigurationCompatibility.Compatible);
        match.Description.TypeArguments.ShouldBe([typeof(object)]);
        Catalog.Describe("Variance.Generic").Bind(parameter.ValueType).TypeArguments.ShouldBe([typeof(object)]);
        Catalog.Build<VarianceOwner>(Owning("Variant", "Variance.Generic", referenced)).Variant
            .ShouldBeOfType<GenericVariant<object>>();
    }

    private static ConfigurationDocument Owning(string slot, string id, bool referenced)
    {
        return referenced
            ? new ConfigurationDocument(new ConfigurationDefinition("Variance.Owner", [(slot, new Value.Reference("a"))]),
                [("a", new ConfigurationDefinition(id))])
            : new ConfigurationDocument(new ConfigurationDefinition("Variance.Owner", [(slot, new ConfigurationDefinition(id))]));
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
        var document = new ConfigurationDocument(new ConfigurationDefinition("PipelineOperator",
            [("ChildOperators", new Value.Sequence([item, item]))]));
        if (shared)
            document = document.WithDefinition("mutator", mutator);

        var pipeline = Catalog.WithConverter(converter).Build<IOperator<Mutation, RealVector>>(document)
            .ShouldBeOfType<PipelineOperator<Mutation, RealVector>>();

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
        static ConfigurationDefinition Mutator(double strength)
        {
            return new("RealVector.GaussianMutator", [("Positions", 1), ("MutationStrength", strength)]);
        }

        static ConfigurationDefinition Pipeline(params Value[] items)
        {
            return new("PipelineOperator", [("ChildOperators", new Value.Sequence([.. items]))]);
        }

        const string second = "first].ChildOperators[0";
        var document = new ConfigurationDocument(Pipeline(new Value.Reference("first"), new Value.Reference(second)),
            [("first", Pipeline(Mutator(0.1))), (second, Mutator(0.2))]);

        var pipeline = Catalog.Build<PipelineOperator<Mutation, RealVector>>(document);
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

[Configuration("Variance.Covariant")]
public sealed class CovariantScale : Adaptation<AdaptedScale>
{
    public override AdaptedScale CreateExecutionNode(ResolutionScope scope) => new();
}

[Configuration("Variance.Broad")]
public sealed class BroadAdaptation : IConfigurationNode<IAdaptation>
{
    public IAdaptation CreateExecutionNode(ResolutionScope scope) => new AdaptedScale();
}

public interface IInvariantAdaptation<TAdapted> : IConfigurationNode<TAdapted> where TAdapted : class, IAdaptation;

[Configuration("Variance.Invariant")]
public sealed class InvariantScale : IInvariantAdaptation<AdaptedScale>
{
    public AdaptedScale CreateExecutionNode(ResolutionScope scope) => new();
}

// A consumer contract with a covariant parameter.
public interface IVariant<out T> : IConfigurationNode
{
    Type ItemType => typeof(T);
}

[Configuration("Variance.Text")]
public sealed record TextVariant : IVariant<string>;

[Configuration("Variance.Number")]
public sealed record NumberVariant : IVariant<int>;

[Configuration("Variance.Generic")]
public sealed record GenericVariant<T> : IVariant<T>;

[Configuration("Variance.Owner")]
public sealed record VarianceOwner(
    IConfigurationNode<IAdaptation>? Adaptation = null,
    IInvariantAdaptation<IAdaptation>? Invariant = null,
    IConfigurationNode<AdaptedScale>? Narrow = null,
    IVariant<object>? Variant = null) : IConfigurationNode
{
    public static Parameter<VarianceOwner, IConfigurationNode<IAdaptation>?> AdaptationParameter { get; } =
        new(nameof(Adaptation), static owner => owner.Adaptation, static (owner, value) => owner with { Adaptation = value }) { IsNullable = true };

    public static Parameter<VarianceOwner, IInvariantAdaptation<IAdaptation>?> InvariantParameter { get; } =
        new(nameof(Invariant), static owner => owner.Invariant, static (owner, value) => owner with { Invariant = value }) { IsNullable = true };

    public static Parameter<VarianceOwner, IConfigurationNode<AdaptedScale>?> NarrowParameter { get; } =
        new(nameof(Narrow), static owner => owner.Narrow, static (owner, value) => owner with { Narrow = value }) { IsNullable = true };

    public static Parameter<VarianceOwner, IVariant<object>?> VariantParameter { get; } =
        new(nameof(Variant), static owner => owner.Variant, static (owner, value) => owner with { Variant = value }) { IsNullable = true };

    public static IReadOnlyList<IParameter> Parameters { get; } =
        [AdaptationParameter, InvariantParameter, NarrowParameter, VariantParameter];

    public IReadOnlyList<IParameter> GetParameters() => Parameters;
}
