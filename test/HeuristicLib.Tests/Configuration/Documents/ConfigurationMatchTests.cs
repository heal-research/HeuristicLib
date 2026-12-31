using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;
using static HEAL.HeuristicLib.Configuration.ConfigurationCompatibility;
using Candidate = (string Id, HEAL.HeuristicLib.Configuration.ConfigurationCompatibility Compatibility);
using Value = HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Tests.Configuration;

// Report how each catalog entry can fill a child slot, with or without an execution context.
public sealed class ConfigurationMatchTests
{
    private static readonly ConfigurationCatalog Catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);

    private static readonly ExecutionSignature Bounded =
        ExecutionSignature.For<BoundedRealVectorSearchSpace, TestFunctionProblem, PopulationState<RealVector>>();

    private static readonly ExecutionSignature Broad =
        ExecutionSignature.For<ISearchSpace<RealVector>, IProblem<RealVector, ISearchSpace<RealVector>>, PopulationState<RealVector>>();

    private static ConfigurationDescription Algorithm => Catalog.Describe("GeneticAlgorithm").Bind<IAlgorithm<RealVector>>();

    private static ParameterDescription MutatorSlot => Algorithm.Parameters["Mutator"];

    [Fact]
    public void RootDiscoveryBindsAlgorithmsBeforeADraftExists()
    {
        var matches = Catalog.FindCompatible(typeof(IAlgorithm<RealVector>), Bounded);
        var algorithm = matches.Single(match => match.Description.Id == "GeneticAlgorithm");

        algorithm.Description.ConfigurationType.ShouldBe(typeof(GeneticAlgorithm<RealVector>));
        algorithm.Compatibility.ShouldBe(Conditional);
        CompatibilityOf(matches, "RealVector.GaussianMutator").ShouldBe(Incompatible);
        Should.Throw<ArgumentException>(() => Catalog.FindCompatible(typeof(IAlgorithm<>)));
    }

    [Fact]
    public void OpenDescriptionsDistinguishChildListsFromSingleChildren()
    {
        Catalog.Describe("PipelineOperator").Parameters["ChildOperators"].IsList.ShouldBeTrue();
        Catalog.Describe("GeneticAlgorithm").Parameters["Mutator"].IsList.ShouldBeFalse();
    }

    // One entry of each kind that matters for a real-vector mutation slot, where only the last three fit.
    private static readonly ConfigurationCatalog Small = Catalog.Where((id, _) => id is "GeneticAlgorithm" or "TournamentSelector"
        or "Permutation.SwapMutator" or "RealVector.GaussianMutator" or "PipelineOperator" or "CountedOperator");

    private static readonly Candidate[] BoundedMutators =
        [("RealVector.GaussianMutator", Compatible), ("PipelineOperator", Conditional), ("CountedOperator", Conditional)];

    private static ExecutionSignature? Context(string? name)
    {
        return name switch
        {
            nameof(Bounded) => Bounded,
            nameof(Broad) => Broad,
            _ => null
        };
    }

    private static ConfigurationCompatibility CompatibilityOf(IEnumerable<ConfigurationMatch> matches, string id)
    {
        return matches.Single(match => match.Description.Id == id).Compatibility;
    }

    private static CompatibilityReason? ReasonOf(IEnumerable<ConfigurationMatch> matches, string id)
    {
        return matches.Single(match => match.Description.Id == id).Reason;
    }

    private static Candidate[] Candidates(IEnumerable<ConfigurationMatch> matches)
    {
        return [.. matches.Where(match => match.Compatibility != Incompatible).Select(match => (match.Description.Id, match.Compatibility))];
    }

    [Theory]
    [InlineData(nameof(Bounded))]
    [InlineData(nameof(Broad))]
    [InlineData(null)]
    public void EveryEntryIsReportedAndOnlyACompatibleOneHasNoReason(string? context)
    {
        var matches = Catalog.FindCompatible(MutatorSlot, Context(context));

        matches.Select(match => match.Description.Id).ShouldBe<string>(Catalog.Types.Keys, ignoreOrder: true);
        matches.ShouldAllBe(match => (match.Reason == null) == (match.Compatibility == Compatible));
        matches.Select(match => match.Reason).OfType<CompatibilityReason>()
            .ShouldAllBe(reason => !string.IsNullOrWhiteSpace(reason.Code) && !string.IsNullOrWhiteSpace(reason.Message));
    }

    // An absent optional adaptation does not make the bounded answer conditional.
    [Theory]
    [InlineData(nameof(Bounded), Compatible, null)]
    [InlineData(nameof(Broad), Incompatible, ValidationCodes.UnsupportedExecution)]
    [InlineData(null, Conditional, ConfigurationCodes.ExecutionUnknown)]
    public void GaussianMutationNeedsABoundedSearchSpace(string? context, ConfigurationCompatibility expected, string? code)
    {
        Catalog.Describe("RealVector.GaussianMutator").Parameters["MutationStrengthAdaptation"].IsRequired.ShouldBeFalse();

        var match = Catalog.FindCompatible(MutatorSlot, Context(context)).Single(match => match.Description.Id == "RealVector.GaussianMutator");

        match.Compatibility.ShouldBe(expected);
        (match.Reason?.Code).ShouldBe(code);
    }

    [Theory]
    [InlineData(nameof(Bounded))]
    [InlineData(nameof(Broad))]
    [InlineData(null)]
    public void WrappersDependOnTheirChildrenAndOtherRolesDoNotFit(string? context)
    {
        var matches = Catalog.FindCompatible(MutatorSlot, Context(context));

        CompatibilityOf(matches, "PipelineOperator").ShouldBe(Conditional);
        CompatibilityOf(matches, "CountedOperator").ShouldBe(Conditional);
        CompatibilityOf(matches, "TournamentSelector").ShouldBe(Incompatible);
        ReasonOf(matches, "PipelineOperator").ShouldBe(new CompatibilityReason(ConfigurationCodes.ChildrenRequired, "Execution support depends on the selected children."));
        ReasonOf(matches, "CountedOperator").ShouldNotBeNull().Code.ShouldBe(ConfigurationCodes.ChildrenRequired);
        ReasonOf(matches, "TournamentSelector").ShouldNotBeNull().Code.ShouldBe(ConfigurationCodes.IncompatibleType);
    }

    [Fact]
    public void AFilteredCatalogReportsOnlyItsOwnEntries()
    {
        Candidates(Small.FindCompatible(MutatorSlot, Bounded)).ShouldBe(BoundedMutators, ignoreOrder: true);

        var restricted = Small.Where((_, type) => type != typeof(GaussianMutator));
        var matches = restricted.FindCompatible(MutatorSlot, Bounded);
        matches.Select(match => match.Description.Id).ShouldBe<string>(restricted.Types.Keys, ignoreOrder: true);
        Candidates(matches).ShouldBe<Candidate>([("PipelineOperator", Conditional), ("CountedOperator", Conditional)], ignoreOrder: true);
    }

    [Fact]
    public void ADraftPathFollowsDefinitionReferencesToTheSlotItNames()
    {
        var draft = new ConfigurationDocument(new ConfigurationDefinition("GeneticAlgorithm"));
        var nested = draft.WithParameterValue("Mutator", new Value.Reference("mutation"))
            .WithDefinition("mutation", new ConfigurationDefinition("PipelineOperator",
                [("ChildOperators", new Value.Sequence([new ConfigurationDefinition("RealVector.GaussianMutator")]))]));

        Candidates(Small.FindCompatible<IAlgorithm<RealVector>>(draft, "Mutator", Bounded))
            .ShouldBe(BoundedMutators, ignoreOrder: true);
        Candidates(Small.FindCompatible<IAlgorithm<RealVector>>(nested, "Mutator.ChildOperators[0]", Bounded))
            .ShouldBe(BoundedMutators, ignoreOrder: true);
    }

    [Fact]
    public void OnlyAChildSlotCanBeMatched()
    {
        var shared = Catalog.Describe("SharingAlgorithm").Bind<SharingAlgorithm<RealVector, PopulationState<RealVector>>>()
            .Parameters["Shared"];
        var draft = new ConfigurationDocument(new ConfigurationDefinition("GeneticAlgorithm"));

        Should.Throw<ArgumentException>(() => Catalog.FindCompatible(Algorithm.Parameters["PopulationSize"], Bounded));
        Should.Throw<ArgumentException>(() => Catalog.FindCompatible(shared, Bounded));
        Should.Throw<ArgumentException>(() => Catalog.FindCompatible<IAlgorithm<RealVector>>(draft, "PopulationSize", Bounded));
    }
}
