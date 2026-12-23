using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Inspection;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Tests.Consumer;
using HEAL.HeuristicLib.Tests.TestSupport;
using State = HEAL.HeuristicLib.Algorithms.PopulationState<HEAL.HeuristicLib.Encodings.RealVectors.RealVector>;

namespace HEAL.HeuristicLib.Tests.Configuration;

public sealed class DescriptionBindingTests
{
    private static readonly ConfigurationCatalog Catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);

    [Fact]
    public void OpenDeclarationsAgreeWithTheBoundStaticLists()
    {
        Type[] closed =
        [
            typeof(GeneticAlgorithm<RealVector>), typeof(CycleAlgorithm<RealVector, State>),
            typeof(SharingAlgorithm<RealVector, State>), typeof(CountedOperator<Mutation, RealVector>),
            typeof(CountedAlgorithm<RealVector, State, AlgorithmCallObservation<RealVector, State>>),
            typeof(AfterOperatorCountTerminator<RealVector>), typeof(TournamentSelector<RealVector>),
            typeof(ProblemEvaluator<RealVector>), typeof(PipelineMutator<RealVector>)
        ];
        foreach (var (id, type) in Catalog.Types)
        {
            var open = Catalog.Describe(id);
            var slot = type.IsGenericTypeDefinition ? closed.Single(t => t.GetGenericTypeDefinition() == type) : type;
            var bound = open.Bind(slot);

            bound.ConfigurationType.ShouldBe(slot);
            bound.Parameters.Keys.Order().ShouldBe(open.Parameters.Keys.Order());
            foreach (var (key, parameter) in bound.Parameters)
            {
                parameter.IsRequired.ShouldBe(open.Parameters[key].IsRequired);
                parameter.IsNullable.ShouldBe(open.Parameters[key].IsNullable);
                if (parameter.Parameter is not null)
                    parameter.ValueType.ShouldBe(parameter.Parameter.ValueType);
            }
        }
    }

    // The text slot binds the argument, which must be a struct.
    [Fact]
    public void AnArgumentThatViolatesAConstraintIsRejectedWithTheReason()
    {
        var catalog = ConfigurationCatalog.Discover(typeof(DescriptionBindingTests).Assembly).Where((id, _) => id == "Inference.Sized");
        var slot = typeof(DraftSlotTests.IRole<string>);

        var error = Should.Throw<InvalidOperationException>(() => catalog.Describe("Inference.Sized").Bind(slot));

        error.Message.ShouldBe($"Generic constraints on {typeof(Sized<>)} reject {typeof(string)}.");
        error.InnerException.ShouldBeAssignableTo<ArgumentException>();
        var match = catalog.FindCompatible(slot).ShouldHaveSingleItem();
        match.Compatibility.ShouldBe(ConfigurationCompatibility.Incompatible);
        match.Reason.ShouldBe(new CompatibilityReason(ConfigurationCodes.IncompatibleType, "The configuration does not accept the types inferred from the slot."));
        match.Description.IsBound.ShouldBeFalse();
        catalog.CheckBuild(new ConfigurationDocument(new ConfigurationDefinition("Inference.Sized")), slot).Diagnostics[0]
            .ShouldReport(ConfigurationCodes.IncompatibleType, "root", "'Inference.Sized' does not fit IRole<String>. Its constraints reject String.");
    }

    [Fact]
    public void KnownNullDefaultIsIndependentOfWhetherAnInputIsNullable()
    {
        var catalog = ConfigurationCatalog.Discover(typeof(OptionalOffset).Assembly);
        var inputs = catalog.Describe("Consumer.OptionalOffset").Parameters;
        var amount = inputs["Amount"];
        amount.HasKnownDefault.ShouldBeTrue();
        amount.DefaultValue.ShouldBeNull();
        amount.IsRequired.ShouldBeFalse();
        amount.IsNullable.ShouldBeTrue();
        inputs["Label"].IsRequired.ShouldBeTrue();
        inputs["Label"].IsNullable.ShouldBeTrue();
        inputs["Label"].HasKnownDefault.ShouldBeFalse();

        var draft = new ConfigurationDocument(new ConfigurationDefinition("Consumer.OptionalOffset"));
        Should.Throw<InvalidOperationException>(() => catalog.Build<OptionalOffset>(draft)).Message.ShouldContain("Label");
        catalog.Build<OptionalOffset>(draft.WithParameterValue("Label", ConfigurationValue.Null))
            .ShouldBe(new OptionalOffset { Label = null });
    }
}
