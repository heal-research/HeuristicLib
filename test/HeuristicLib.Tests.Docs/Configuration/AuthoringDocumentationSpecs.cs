#region nudge-imports
using HEAL.HeuristicLib;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.RealVectors;
#endregion nudge-imports
#region nudge-host-imports
using HEAL.HeuristicLib.Evolutionary;
#endregion nudge-host-imports
using System.Text.Json.Nodes;
using HEAL.HeuristicLib.TestFunctions;

namespace HEAL.HeuristicLib.Tests.Docs.Configuration;

#region nudge-mutator
/// <summary>Moves random coordinates up or down by <see cref="Step"/>.</summary>
[Configuration("Example.NudgeMutator")]
public sealed partial record NudgeMutator : SingleCandidateMutator<RealVector>
{
    public NudgeMutator(double step, int moves = 1)
    {
        Step = step;
        Moves = moves;
    }

    /// <summary>The distance of one move.</summary>
    [Parameter]
    public double Step { get; init; }

    /// <summary>The number of moves. Each one draws its coordinate anew.</summary>
    [Parameter]
    public int Moves { get; init; }

    public override RealVector MutateCandidate(RealVector parent, IRandomNumberGenerator random)
    {
        double[] elements = [.. parent];
        for (var move = 0; move < Moves && elements.Length > 0; move++)
        {
            elements[random.NextInt(elements.Length)] += random.NextBool() ? Step : -Step;
        }

        return RealVector.FromOwnedArray(elements);
    }
}
#endregion nudge-mutator

#region mutation-plan
public sealed partial record MutationPlan : IConfigurationNode
{
    [Parameter]
    public int Repetitions { get; init; } = 1;

    [Parameter]
    public required ValueArray<IOperator<Mutation, RealVector>> Mutators { get; init; }

    /// <summary>The configurations among the mutators that keep one executor across the repetitions.</summary>
    [Parameter]
    public ValueArray<IConfigurationNode> Shared { get; init; }

    public static ReferenceParameter<MutationPlan> SharedParameter { get; } =
        new(nameof(Shared), static plan => plan.Shared, static (plan, value) => plan with { Shared = value.ToValueArray() });
}
#endregion mutation-plan

// Executes the examples of the configuration authoring page.
public sealed class AuthoringDocumentationSpecs
{
    private static readonly ConfigurationCatalog Catalog =
        ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly, typeof(NudgeMutator).Assembly);

    [Fact]
    public void AHandwrittenDescriptorTakesItsPlaceAmongTheGeneratedOnes()
    {
        var mutator = new NudgeMutator(0.5);
        var plan = new MutationPlan { Mutators = [mutator], Shared = [mutator] };

        plan.GetParameters().ShouldBe<IParameter>([MutationPlan.RepetitionsParameter, MutationPlan.MutatorsParameter, MutationPlan.SharedParameter]);
        MutationPlan.MutatorsParameter.GetChildren(plan).ShouldBe([mutator]);
        MutationPlan.SharedParameter.GetChildren(plan).ShouldBeEmpty();
        plan.WithParameterValue("Mutators[0].Step", 0.25).Mutators.ShouldBe([new NudgeMutator(0.25)]);
    }

    [Fact]
    public void EachMoveShiftsOneCoordinateByTheStep()
    {
        var parent = new RealVector(0.0, 0.0, 0.0);

        var child = new NudgeMutator(0.25, moves: 2).MutateCandidate(parent, RandomNumberGenerator.Create(seed: 7));

        // Two moves of 0.25 can add up, cancel or land on different coordinates.
        child.Count.ShouldBe(3);
        child.ShouldAllBe(coordinate => Math.Abs(coordinate * 4 - Math.Round(coordinate * 4)) < 1e-12);
        child.Sum(coordinate => Math.Abs(coordinate)).ShouldBeLessThanOrEqualTo(0.5);
    }

    [Fact]
    public void TheCatalogDescribesTheDeclaredInputs()
    {
        #region nudge-check
        var catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly, typeof(NudgeMutator).Assembly);
        catalog.Validate().ThrowIfInvalid();

        var description = catalog.Describe("Example.NudgeMutator");
        #endregion nudge-check

        // The page's table lists the inputs in this order, the type's own before the inherited one.
        description.Parameters.Keys.ToArray().ShouldBe(["Step", "Moves", "MaxDegreeOfParallelism"]);

        description.Description.ShouldBe("Moves random coordinates up or down by `Step`.");
        var step = description.Parameters["Step"];
        step.Description.ShouldBe("The distance of one move.");
        step.IsRequired.ShouldBeTrue();
        step.HasKnownDefault.ShouldBeFalse();

        var moves = description.Parameters["Moves"];
        moves.IsRequired.ShouldBeFalse();
        moves.HasKnownDefault.ShouldBeTrue();
        moves.DefaultValue.ShouldBe(1);

        var parallelism = description.Parameters["MaxDegreeOfParallelism"];
        parallelism.IsRequired.ShouldBeFalse();
        parallelism.DefaultValue.ShouldBe(1);
    }

    [Fact]
    public void AMutatorBuiltFromADocumentExportsItsEffectiveSettings()
    {
        var catalog = Catalog;

        #region nudge-round-trip
        var document = new ConfigurationDocument(new ConfigurationDefinition("Example.NudgeMutator", [("Step", 0.25)]));
        var mutator = catalog.Build<IOperator<Mutation, RealVector>>(document);
        var json = ConfigurationJson.Write(catalog.Export(mutator));
        #endregion nudge-round-trip

        mutator.ShouldBe(new NudgeMutator(0.25));
        // The page quotes the exported document, indented.
        FormattedJson.Indented(json).ShouldBe(FormattedJson.Page("""
            {
              "version": 1,
              "root": {
                "type": "Example.NudgeMutator",
                "parameters": {
                  "MaxDegreeOfParallelism": 1,
                  "Moves": 1,
                  "Step": 0.25
                }
              }
            }
            """));
    }

    [Fact]
    public void AnOmittedInitPropertyKeepsItsInitializerAndASuppliedOneIsSetAfterConstruction()
    {
        var document = new ConfigurationDocument(new ConfigurationDefinition("Example.NudgeMutator",
            [("Step", 0.5), ("Moves", 3), ("MaxDegreeOfParallelism", -1)]));

        Catalog.Build<NudgeMutator>(document).ShouldBe(new NudgeMutator(0.5, 3) with { MaxDegreeOfParallelism = -1 });
    }

    [Fact]
    public void AMissingRequiredSettingIsReportedAtItsPath()
    {
        var document = new ConfigurationDocument(new ConfigurationDefinition("Example.NudgeMutator", [("Moves", 2)]));

        Catalog.CheckBuild<NudgeMutator>(document).Diagnostics.ShouldHaveSingleItem().ToString()
            .ShouldBe("root.Step: missing required setting.");
    }

    [Fact]
    public void AnInheritedSupportsCheckMakesTheMutatorCompatibleWithARealVectorRun()
    {
        var slot = Catalog.Describe("GeneticAlgorithm").Bind<IAlgorithm<RealVector>>().Parameters["Mutator"];
        var execution = ExecutionSignature.For<BoundedRealVectorSearchSpace, TestFunctionProblem, PopulationState<RealVector>>();

        var match = Catalog.FindCompatible(slot, execution).Single(candidate => candidate.Description.Id == "Example.NudgeMutator");

        match.Compatibility.ShouldBe(ConfigurationCompatibility.Compatible);
    }

    [Fact]
    public void HandwrittenDeclarationsDescribeTheSameInputsAsGeneratedOnes()
    {
        var generated = JsonNode.Parse(Catalog.Describe("Example.NudgeMutator").ToJson())!;
        var handwritten = JsonNode.Parse(Catalog.Describe("Example.HandwrittenNudgeMutator").ToJson())!;

        handwritten["parameters"]!.ToJsonString().ShouldBe(generated["parameters"]!.ToJsonString());
        new Handwritten.NudgeMutator(0.25).GetParameters().Select(parameter => parameter.Name).ToArray()
            .ShouldBe(new NudgeMutator(0.25).GetParameters().Select(parameter => parameter.Name).ToArray());
    }
}
