using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Encodings.RealVectors;
using Value = HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Tests.Configuration;

/// <summary>Binding and draft queries reach the slot types that construction infers, also in unbuildable drafts.</summary>
public sealed class DraftSlotTests
{
    private static readonly ConfigurationCatalog Catalog =
        ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly, typeof(CatalogValidationTests).Assembly)
            .Where((id, type) => type.Assembly == typeof(GeneticAlgorithm<>).Assembly ||
                id is "Review.Constrained" or "Review.Dual" or "Consumer.CoolingOffset");

    [Fact]
    public void ABareConstrainedSlotBindsACandidateThroughItsConstraint()
    {
        var inner = Catalog.Describe("Review.Constrained").Parameters["Inner"].ValueType;
        inner.IsGenericParameter.ShouldBeTrue();

        Catalog.Describe("RealVector.GaussianMutator").Bind(inner).ConfigurationType
            .ShouldBe(typeof(GaussianMutator));
        Catalog.Describe("Counted").Bind(inner).ConfigurationType.ShouldBe(typeof(Counted<Mutation, RealVector>));
        Should.Throw<InvalidOperationException>(() => Catalog.Describe("TournamentSelector").Bind(inner));
    }

    [Fact]
    public void ADraftPathContinuesBelowABareConstrainedSlot()
    {
        var draft = new ConfigurationDocument(new ConfigurationDefinition("GeneticAlgorithm",
        [
            ("Mutator", new ConfigurationDefinition("Review.Constrained", [("Inner", new ConfigurationDefinition("Counted"))]))
        ]));

        var matches = Catalog.FindCompatible<IAlgorithm<RealVector>>(draft, "Mutator.Inner.ChildOperator");

        Portable(matches).ShouldBe(Portable(Catalog.FindCompatible(
            Catalog.Describe("Counted").Bind<IOperator<Mutation, RealVector>>().Parameters["ChildOperator"])));
    }

    [Fact]
    public void AClosedSlotRefinesTheNestedArgumentsOfAPartlyBoundWrapper()
    {
        var algorithm = Catalog.Describe("GeneticAlgorithm");
        var open = algorithm.Parameters["Interceptor"].ValueType;
        var closed = algorithm.Bind<IAlgorithm<RealVector>>().Parameters["Interceptor"].ValueType;

        var counted = Catalog.Describe("Counted").Bind(open).Bind(closed);

        counted.ConfigurationType.ShouldBe(typeof(Counted<Interception<PopulationState<RealVector>>, RealVector>));
        Should.Throw<InvalidOperationException>(() => Catalog.Describe("Counted").Bind(open).Bind<IOperator<Mutation, RealVector>>());
    }

    [Fact]
    public void ASharedOwnerGetsItsBindingFromTheTypedUseOutsideTheQueryPath()
    {
        var link = new Value.Reference("pipeline");
        var draft = new ConfigurationDocument(new ConfigurationDefinition("SharingAlgorithm",
        [
            ("Shared", new Value.Sequence([link])),
            ("ChildAlgorithm", new ConfigurationDefinition("GeneticAlgorithm", [("Mutator", link)]))
        ]), [("pipeline", new ConfigurationDefinition("PipelineMutator"))]);

        var matches = Catalog.FindCompatible<IAlgorithm<RealVector>>(draft, "Shared[0].ChildOperators[0]");

        matches.Single(match => match.Description.Id == "Counted").Description.ConfigurationType
            .ShouldBe(typeof(Counted<Mutation, RealVector>));
    }

    [Fact]
    public void AnOwnerWithSeveralMatchingContractsStillExposesItsOwnSlots()
    {
        // Under an open root, the dual mutator and crossover fits the counted child slot in two roles.
        var draft = new ConfigurationDocument(new ConfigurationDefinition("Counted",
        [
            ("ChildOperator", new ConfigurationDefinition("Review.Dual"))
        ]));

        var matches = Catalog.FindCompatible<IConfigurationNode>(draft, "ChildOperator.MutationStrengthAdaptation");

        Portable(matches).ShouldBe(Portable(Catalog.FindCompatible(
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

        Portable(matches).ShouldBe(Portable(Catalog.FindCompatible(
            Catalog.Describe("RealVector.GaussianMutator").Parameters["MutationStrengthAdaptation"])));
    }

    [Fact]
    public void ACyclicDraftStillAnswersForAReachableSlot()
    {
        // The open root leaves the arguments to the children, and the referenced definition counts itself.
        var counted = new ConfigurationDefinition("Counted", [("ChildOperator", new Value.Reference("loop"))]);
        var draft = new ConfigurationDocument(counted, [("loop", counted)]);

        var matches = Catalog.FindCompatible<IConfigurationNode>(draft, "ChildOperator.Counter");

        Portable(matches).ShouldBe(Portable(Catalog.FindCompatible(Catalog.Describe("Counted").Parameters["Counter"])));
    }

    private static PortableConfigurationMatch[] Portable(ValueArray<ConfigurationMatch> matches) =>
        [.. matches.Select(match => match.ToPortable())];
}
