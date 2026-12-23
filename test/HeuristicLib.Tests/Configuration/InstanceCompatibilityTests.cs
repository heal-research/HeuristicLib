using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Tests.Configuration;

public sealed class InstanceCompatibilityTests
{
    private static readonly ExecutionSignature Broad =
        ExecutionSignature.For<ISearchSpace<RealVector>, IProblem<RealVector, ISearchSpace<RealVector>>, PopulationState<RealVector>>();

    [Fact]
    public void TheSignatureReportLocatesTheChildThatRejectsTheExecution()
    {
        var pipeline = new PipelineMutator<RealVector>([new GaussianMutator(1, 0.1)]);

        pipeline.Supports(Broad).ShouldBeTrue();
        Broad.Supports(pipeline).ShouldBeFalse();
        var report = SearchConfigurationValidation.Validate(pipeline, Broad);

        report.Diagnostics.Single().Path.ShouldBe("ChildOperators[0]");
    }

    [Fact]
    public void AConsumerOverrideRequiresAnInstanceEvenWhenTheBaseClassRejectsTheExecution()
    {
        var catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly, typeof(CustomMutator).Assembly);
        var slot = catalog.Describe("GeneticAlgorithm").Bind<IAlgorithm<RealVector>>().Parameters["Mutator"];

        var match = catalog.FindCompatible(slot, Broad).Single(m => m.Description.Id == "Consumer.CustomMutation");

        match.Compatibility.ShouldBe(ConfigurationCompatibility.Conditional);
        match.Reason.ShouldNotBeNull().Code.ShouldBe(ConfigurationCodes.InstanceRequired);
        SearchConfigurationValidation.Validate(new CustomMutator(1, 0.1), Broad).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void AnUnresolvedCandidateDoesNotExcludeConcreteMutators()
    {
        var catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);
        var slot = catalog.Describe("GeneticAlgorithm").Parameters["Mutator"];

        var matches = catalog.FindCompatible(slot);

        var concrete = matches.Single(m => m.Description.Id == "RealVector.GaussianMutator");
        concrete.Compatibility.ShouldBe(ConfigurationCompatibility.Conditional);
        concrete.Reason.ShouldNotBeNull().Code.ShouldBe(ConfigurationCodes.UnresolvedSlot);
        matches.Single(m => m.Description.Id == "PipelineMutator").Reason.ShouldNotBeNull().Code.ShouldBe(ConfigurationCodes.UnresolvedType);
        matches.Single(m => m.Description.Id == "TournamentSelector").Compatibility.ShouldBe(ConfigurationCompatibility.Incompatible);
    }

    // Gaussian mutation needs bounds, whatever candidate type the open slot is bound to.
    [Fact]
    public void AnOpenSlotStillExcludesABoundCandidateThatRejectsTheExecution()
    {
        var catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);
        var slot = catalog.Describe("GeneticAlgorithm").Parameters["Mutator"];

        var matches = catalog.FindCompatible(slot, Broad);

        var concrete = matches.Single(m => m.Description.Id == "RealVector.GaussianMutator");
        concrete.Compatibility.ShouldBe(ConfigurationCompatibility.Incompatible);
        concrete.Reason.ShouldNotBeNull().Code.ShouldBe(ValidationCodes.UnsupportedExecution);
        matches.Single(m => m.Description.Id == "PipelineMutator").Reason.ShouldNotBeNull().Code.ShouldBe(ConfigurationCodes.UnresolvedType);
    }

    [Configuration("Consumer.CustomMutation")]
    public sealed record CustomMutator : GaussianMutator
    {
        public CustomMutator(CountOrFraction positions, double mutationStrength) : base(positions, mutationStrength) { }

        public override bool Supports(ExecutionSignature execution) => true;
    }
}
