using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.Tests.Consumer;
using HEAL.HeuristicLib.Tests.TestSupport;
using State = HEAL.HeuristicLib.SingleSolutionState<HEAL.HeuristicLib.RealVectors.RealVector>;

namespace HEAL.HeuristicLib.Tests.Configuration;

public sealed class DescriptionBindingTests
{
    private static readonly ConfigurationCatalog Catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);

    [Fact]
    public void OpenDeclarationsAgreeWithTheBoundStaticLists()
    {
        // Closes each entry by the name of its type arguments, so that a new entry needs no row here.
        var arguments = new Dictionary<string, Type>
        {
            ["TCandidate"] = typeof(RealVector),
            ["TSearchState"] = typeof(State),
            ["TOperation"] = typeof(Mutation),
            ["T"] = typeof(long),
            ["TKey"] = typeof(string)
        };
        foreach (var (id, type) in Catalog.Types)
        {
            var open = Catalog.Describe(id);
            // This wrapper observes calls of an operator, not of an algorithm.
            arguments["TObservation"] = type == typeof(ObservedOperator<,,>)
                ? typeof(MutationObservation<RealVector>)
                : typeof(AlgorithmCallObservation<RealVector, State>);
            var slot = type.IsGenericTypeDefinition
                ? type.MakeGenericType([.. type.GetGenericArguments().Select(argument => arguments[argument.Name])])
                : type;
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
