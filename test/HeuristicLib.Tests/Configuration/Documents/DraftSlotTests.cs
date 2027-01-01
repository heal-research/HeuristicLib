using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.RealVectors;
using Value = HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Tests.Configuration;

// Binding and draft queries reach the slot types that construction infers, also in unbuildable drafts.
public sealed class DraftSlotTests
{
    private static readonly ConfigurationCatalog Catalog =
        ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly, typeof(CatalogValidationTests).Assembly)
            .Where((id, type) => type.Assembly == typeof(GeneticAlgorithm<>).Assembly
                || id is "Review.Constrained" or "Review.Dual" or "Consumer.CoolingOffset" || id.StartsWith("Draft.", StringComparison.Ordinal));

    private static readonly ConfigurationDefinition Int = new("Draft.IntRole");
    private static readonly ConfigurationDefinition Text = new("Draft.TextRole");

    [Fact]
    public void ABareConstrainedSlotBindsACandidateThroughItsConstraint()
    {
        var inner = Catalog.Describe("Review.Constrained").Parameters["Inner"].ValueType;
        inner.IsGenericParameter.ShouldBeTrue();

        Catalog.Describe("RealVector.GaussianMutator").Bind(inner).ConfigurationType
            .ShouldBe(typeof(GaussianMutator));
        Catalog.Describe("CountedOperator").Bind(inner).ConfigurationType.ShouldBe(typeof(CountedOperator<Mutation, RealVector>));
        Should.Throw<InvalidOperationException>(() => Catalog.Describe("TournamentSelector").Bind(inner));
    }

    [Fact]
    public void ADraftPathContinuesBelowABareConstrainedSlot()
    {
        var draft = new ConfigurationDocument(new ConfigurationDefinition("GeneticAlgorithm",
        [
            ("Mutator", new ConfigurationDefinition("Review.Constrained", [("Inner", new ConfigurationDefinition("CountedOperator"))]))
        ]));

        var matches = Catalog.FindCompatible<IAlgorithm<RealVector>>(draft, "Mutator.Inner.ChildOperator");

        Decisions(matches).ShouldBe(Decisions(Catalog.FindCompatible(
            Catalog.Describe("CountedOperator").Bind<IOperator<Mutation, RealVector>>().Parameters["ChildOperator"])));
    }

    [Fact]
    public void AClosedSlotRefinesTheNestedArgumentsOfAPartlyBoundWrapper()
    {
        var algorithm = Catalog.Describe("GeneticAlgorithm");
        var open = algorithm.Parameters["Interceptor"].ValueType;
        var closed = algorithm.Bind<IAlgorithm<RealVector>>().Parameters["Interceptor"].ValueType;

        var counted = Catalog.Describe("CountedOperator").Bind(open).Bind(closed);

        counted.ConfigurationType.ShouldBe(typeof(CountedOperator<Interception<PopulationState<RealVector>>, RealVector>));
        Should.Throw<InvalidOperationException>(() => Catalog.Describe("CountedOperator").Bind(open).Bind<IOperator<Mutation, RealVector>>());
    }

    [Fact]
    public void ASharedOwnerGetsItsBindingFromTheTypedUseOutsideTheQueryPath()
    {
        var link = new Value.Reference("pipeline");
        var draft = new ConfigurationDocument(new ConfigurationDefinition("SharingAlgorithm",
        [
            ("Shared", new Value.Sequence([link])),
            ("ChildAlgorithm", new ConfigurationDefinition("GeneticAlgorithm", [("Mutator", link)]))
        ]), [("pipeline", new ConfigurationDefinition("PipelineOperator"))]);

        var matches = Catalog.FindCompatible<IAlgorithm<RealVector>>(draft, "Shared[0].ChildOperators[0]");

        matches.Single(match => match.Description.Id == "CountedOperator").Description.ConfigurationType
            .ShouldBe(typeof(CountedOperator<Mutation, RealVector>));
    }

    [Fact]
    public void AnOwnerWithSeveralMatchingContractsStillExposesItsOwnSlots()
    {
        // Under an open root, the dual mutator and crossover fits the counted child slot in two roles.
        var draft = new ConfigurationDocument(new ConfigurationDefinition("CountedOperator",
        [
            ("ChildOperator", new ConfigurationDefinition("Review.Dual"))
        ]));

        var matches = Catalog.FindCompatible<IConfigurationNode>(draft, "ChildOperator.MutationStrengthAdaptation");

        Decisions(matches).ShouldBe(Decisions(Catalog.FindCompatible(
            Catalog.Describe("Review.Dual").Parameters["MutationStrengthAdaptation"])));
    }

    [Fact]
    public void ASiblingAlgorithmSuppliesTheSearchStateForTheNextCycleEntry()
    {
        var draft = new ConfigurationDocument(new ConfigurationDefinition("CycleAlgorithm",
        [
            ("Algorithms", new Value.Sequence([new ConfigurationDefinition("GeneticAlgorithm")]))
        ]));

        var matches = Catalog.FindCompatible<IAlgorithm<RealVector>>(draft, "Algorithms[1]");

        matches.Single(match => match.Description.Id == "SharingAlgorithm").Description.ConfigurationType
            .ShouldBe(typeof(SharingAlgorithm<RealVector, PopulationState<RealVector>>));
    }

    [Fact]
    public void AnIncompleteDraftStillAnswersForAReachableSlot()
    {
        // The algorithm and its mutator miss required inputs, and the selector names no catalog entry.
        var draft = new ConfigurationDocument(new ConfigurationDefinition("GeneticAlgorithm",
        [
            ("Mutator", new ConfigurationDefinition("RealVector.GaussianMutator")),
            ("Selector", new ConfigurationDefinition("Vendor.Roulette"))
        ]));

        var matches = Catalog.FindCompatible<IAlgorithm<RealVector>>(draft, "Mutator.MutationStrengthAdaptation");

        Decisions(matches).ShouldBe(Decisions(Catalog.FindCompatible(
            Catalog.Describe("RealVector.GaussianMutator").Parameters["MutationStrengthAdaptation"])));
    }

    [Fact]
    public void ACyclicDraftStillAnswersForAReachableSlot()
    {
        // The open root leaves the arguments to the children, and the referenced definition counts itself.
        var counted = new ConfigurationDefinition("CountedOperator", [("ChildOperator", new Value.Reference("loop"))]);
        var draft = new ConfigurationDocument(counted, [("loop", counted)]);

        var matches = Catalog.FindCompatible<IConfigurationNode>(draft, "ChildOperator.Counter");

        Decisions(matches).ShouldBe(Decisions(Catalog.FindCompatible(Catalog.Describe("CountedOperator").Parameters["Counter"])));
    }

    // The open root leaves the argument to the children, so only the current child closes the queried slot.
    [Theory]
    [InlineData("inline")]
    [InlineData("reference")]
    [InlineData("list item")]
    [InlineData("through a reference")]
    public void TheCurrentChildDoesNotConstrainItsReplacement(string occupant)
    {
        var (draft, path) = occupant switch
        {
            "inline" => (Draft(HolderOf(Int)), "Main"),
            "reference" => (Draft(HolderOf(new Value.Reference("x")), ("x", Int)), "Main"),
            "list item" => (Draft(ManyOf(Int)), "Items[0]"),
            _ => (Draft(HolderOf(new Value.Reference("h")), ("h", HolderOf(Int))), "Main.Main")
        };

        var matches = Catalog.FindCompatible<IConfigurationNode>(draft, path);

        Compatibility(matches, "Draft.TextRole").ShouldBe(ConfigurationCompatibility.Conditional);
        Compatibility(matches, "Draft.GenericRole").ShouldBe(ConfigurationCompatibility.Conditional);
        Catalog.CheckBuild<IConfigurationNode>(draft.WithParameterValue(path, Text)).Diagnostics.ShouldBeEmpty();
    }

    // Only an int role at the path lets each draft build, whatever the current child is.
    [Theory]
    [InlineData("sibling")]
    [InlineData("list sibling")]
    [InlineData("other use of the reference")]
    [InlineData("broken reference")]
    [InlineData("owner typed by its use")]
    public void OtherChildrenStillConstrainTheReplacement(string constraint)
    {
        var (draft, path) = constraint switch
        {
            "sibling" => (Draft(HolderOf(Int, Int)), "Main"),
            "list sibling" => (Draft(ManyOf(Text, Int)), "Items[0]"),
            "other use of the reference" => (Draft(HolderOf(new Value.Reference("x"), new Value.Reference("x")), ("x", Int)), "Main"),
            "broken reference" => (Draft(HolderOf(new Value.Reference("missing"), new Value.Reference("x")), ("x", Int)), "Main"),
            _ => (Draft(ManyOf(new Value.Reference("h"), Int), ("h", HolderOf(Text))), "Items[0].Main")
        };

        var matches = Catalog.FindCompatible<IConfigurationNode>(draft, path);

        Compatibility(matches, "Draft.TextRole").ShouldBe(ConfigurationCompatibility.Incompatible);
        var generic = matches.Single(match => match.Description.Id == "Draft.GenericRole");
        generic.Compatibility.ShouldBe(ConfigurationCompatibility.Compatible);
        generic.Description.TypeArguments.ShouldBe([typeof(int)]);
        Catalog.CheckBuild<IConfigurationNode>(draft.WithParameterValue(path, Text)).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void ACountedOperatorUnderAnOpenRootCanCountAnotherOperation()
    {
        var draft = Draft(new ConfigurationDefinition("CountedOperator",
        [
            ("ChildOperator", new ConfigurationDefinition("RealVector.GaussianMutator", [("Positions", 1), ("MutationStrength", 0.1)])),
            ("Counter", new ConfigurationDefinition("Counter"))
        ]));
        var crossover = new ConfigurationDefinition("RealVector.DiscreteCrossover");

        var matches = Catalog.FindCompatible<IConfigurationNode>(draft, "ChildOperator");

        Compatibility(matches, crossover.Type).ShouldNotBe(ConfigurationCompatibility.Incompatible);
        Catalog.Build<IConfigurationNode>(draft.WithParameterValue("ChildOperator", crossover))
            .ShouldBeOfType<CountedOperator<Crossover, RealVector>>();
    }

    private static ConfigurationDocument Draft(ConfigurationDefinition root, params (string Id, ConfigurationDefinition Definition)[] definitions)
    {
        return new(root, [.. definitions]);
    }

    private static ConfigurationDefinition HolderOf(Value main, Value? hint = null)
    {
        return new("Draft.Holder", hint is null ? [("Main", main)] : [("Main", main), ("Hint", hint)]);
    }

    private static ConfigurationDefinition ManyOf(params Value[] items) => new("Draft.Many", [("Items", new Value.Sequence([.. items]))]);

    private static ConfigurationCompatibility Compatibility(ValueArray<ConfigurationMatch> matches, string id)
    {
        return matches.Single(match => match.Description.Id == id).Compatibility;
    }

    private static (string Id, ConfigurationCompatibility Compatibility, CompatibilityReason? Reason)[] Decisions(ValueArray<ConfigurationMatch> matches)
    {
        return [.. matches.Select(match => (match.Description.Id, match.Compatibility, match.Reason))];
    }

    public interface IRole<T> : IConfigurationNode
    {
        Type ItemType => typeof(T);
    }

    [Configuration("Draft.IntRole")]
    public sealed record IntRole : IRole<int>;

    [Configuration("Draft.TextRole")]
    public sealed record TextRole : IRole<string>;

    [Configuration("Draft.GenericRole")]
    public sealed record GenericRole<T> : IRole<T>;

    // Main and Hint constrain the same argument.
    [Configuration("Draft.Holder")]
    public sealed record Holder<T>(IRole<T> Main, IRole<T>? Hint = null) : IRole<T>
    {
        public static Parameter<Holder<T>, IRole<T>> MainParameter { get; } =
            new(nameof(Main), static holder => holder.Main, static (holder, value) => holder with { Main = value });

        public static Parameter<Holder<T>, IRole<T>?> HintParameter { get; } =
            new(nameof(Hint), static holder => holder.Hint, static (holder, value) => holder with { Hint = value }) { IsNullable = true };

        public static IReadOnlyList<IParameter> Parameters { get; } = [MainParameter, HintParameter];

        public IReadOnlyList<IParameter> GetParameters() => Parameters;
    }

    // The items constrain each other, as the algorithms of a cycle do.
    [Configuration("Draft.Many")]
    public sealed record Many<T> : IRole<T>
    {
        public Many(IReadOnlyList<IRole<T>> items)
        {
            Items = [.. items];
        }

        public ValueArray<IRole<T>> Items { get; init; }

        public static Parameter<Many<T>, ValueArray<IRole<T>>> ItemsParameter { get; } =
            new(nameof(Items), static many => many.Items, static (many, items) => many with { Items = items });

        public static IReadOnlyList<IParameter> Parameters { get; } = [ItemsParameter];

        public IReadOnlyList<IParameter> GetParameters() => Parameters;
    }
}
