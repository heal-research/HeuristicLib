#region advanced-imports
using System.Numerics;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Configuration.Declarations;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Random;
#endregion advanced-imports
using HEAL.HeuristicLib.Algorithms;

namespace HEAL.HeuristicLib.Tests.Docs.Configuration;

#region nudge-directions
public interface INudgeDirection
{
    static abstract double Sign(IRandomNumberGenerator random);
}

[ConfigurationOption("Increase")]
public readonly struct IncreaseDirection : INudgeDirection
{
    public static double Sign(IRandomNumberGenerator random) => 1;
}

[ConfigurationOption("Either")]
public readonly struct EitherDirection : INudgeDirection
{
    public static double Sign(IRandomNumberGenerator random) => random.NextBool() ? 1 : -1;
}
#endregion nudge-directions

#region directed-nudge-mutator
[Configuration("Example.DirectedNudgeMutator")]
public sealed partial record DirectedNudgeMutator<[ConfigurationChoice("Direction")] TDirection>
    : SingleCandidateMutator<RealVector>
    where TDirection : INudgeDirection
{
    public DirectedNudgeMutator(double step)
    {
        Step = step;
    }

    [Parameter]
    public double Step { get; init; }

    public override RealVector MutateCandidate(RealVector parent, IRandomNumberGenerator random)
    {
        if (parent.Count == 0)
        {
            return parent;
        }

        double[] elements = [.. parent];
        elements[random.NextInt(elements.Length)] += TDirection.Sign(random) * Step;
        return RealVector.FromOwnedArray(elements);
    }
}
#endregion directed-nudge-mutator

#region step-range-converter
public readonly record struct StepRange(double Minimum, double Maximum);

[ConfigurationConverter]
public sealed class StepRangeConverter : IConfigurationValueConverter<StepRange>
{
    public ParameterShape Describe()
    {
        return new ParameterShape.Object([("Maximum", new ParameterShape.Real()), ("Minimum", new ParameterShape.Real())]);
    }

    public ConfigurationValue Encode(StepRange value)
    {
        return new ConfigurationValue.Data([("Maximum", value.Maximum), ("Minimum", value.Minimum)]);
    }

    public StepRange Decode(ConfigurationValue value)
    {
        if (value is not ConfigurationValue.Data { Fields: { Count: 2 } fields })
        {
            throw new FormatException("expected the fields Minimum and Maximum.");
        }

        return new StepRange(Real(fields["Minimum"]), Real(fields["Maximum"]));
    }

    // A JavaScript client can write 2.0 as 2, so an integer that a double represents exactly is a real as well.
    private static double Real(ConfigurationValue value)
    {
        return value switch
        {
            ConfigurationValue.Real real => real.Value,
            ConfigurationValue.Integer integer when (double)integer.Value is var number
                && double.IsFinite(number) && new BigInteger(number) == integer.Value => number,
            _ => throw new FormatException("expected a real number.")
        };
    }
}
#endregion step-range-converter

#region range-nudge-mutator
[Configuration("Example.RangeNudgeMutator")]
public sealed partial record RangeNudgeMutator : SingleCandidateMutator<RealVector>
{
    public RangeNudgeMutator(StepRange steps)
    {
        Steps = steps;
    }

    [Parameter]
    public StepRange Steps { get; init; }

    public override RealVector MutateCandidate(RealVector parent, IRandomNumberGenerator random)
    {
        if (parent.Count == 0)
        {
            return parent;
        }

        double[] elements = [.. parent];
        elements[random.NextInt(elements.Length)] += random.NextDouble(Steps.Minimum, Steps.Maximum);
        return RealVector.FromOwnedArray(elements);
    }
}
#endregion range-nudge-mutator

/// <summary>Executes the examples of the advanced configuration authoring page.</summary>
public sealed class AuthoringAdvancedDocumentationSpecs
{
    private static readonly ConfigurationCatalog Catalog =
        ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly, typeof(DirectedNudgeMutator<>).Assembly);

    [Fact]
    public void TheIncreasingDirectionMovesOneCoordinateUp()
    {
        var parent = new RealVector(0.0, 0.0);

        var child = new DirectedNudgeMutator<IncreaseDirection>(0.5).MutateCandidate(parent, RandomNumberGenerator.Create(seed: 3));

        child.Order().ToArray().ShouldBe([0.0, 0.5]);
    }

    [Fact]
    public void ADocumentChoosesTheDirectionByName()
    {
        var catalog = Catalog;

        #region directed-nudge-document
        var document = new ConfigurationDocument(new ConfigurationDefinition("Example.DirectedNudgeMutator",
        [
            ("Direction", "Either"),
            ("Step", 0.5)
        ]));
        var mutator = catalog.Build<IOperator<Mutation, RealVector>>(document);
        #endregion directed-nudge-document

        mutator.ShouldBe(new DirectedNudgeMutator<EitherDirection>(0.5));
        // The page quotes the exported document, indented.
        FormattedJson.Indented(ConfigurationJson.Write(catalog.Export(mutator))).ShouldBe(FormattedJson.Page("""
            {
              "version": 1,
              "root": {
                "type": "Example.DirectedNudgeMutator",
                "parameters": {
                  "Direction": "Either",
                  "MaxDegreeOfParallelism": 1,
                  "Step": 0.5
                }
              }
            }
            """));
    }

    [Fact]
    public void TheChoiceListsTheOptionsThatFitItsConstraint()
    {
        var open = Catalog.Describe("Example.DirectedNudgeMutator");
        var direction = open.Parameters["Direction"];

        open.IsBound.ShouldBeFalse();
        direction.IsRequired.ShouldBeTrue();
        direction.Choices.ToArray().ShouldBe(["Either", "Increase"]);
        Catalog.Options[typeof(EitherDirection)].ShouldBe("Either");
        // The page's example of restricting the options.
        Catalog.WhereOption((name, _) => name != "Increase").Describe("Example.DirectedNudgeMutator")
            .Parameters["Direction"].Choices.ToArray().ShouldBe(["Either"]);
    }

    [Fact]
    public void AnUnknownOptionNameIsReportedAtTheChoice()
    {
        var document = new ConfigurationDocument(new ConfigurationDefinition("Example.DirectedNudgeMutator",
            [("Direction", "Decrease"), ("Step", 0.5)]));

        Catalog.CheckBuild<IOperator<Mutation, RealVector>>(document).Diagnostics
            .ShouldContain(new ValidationDiagnostic("root.Direction", "expected Either or Increase."));
    }

    [Fact]
    public void ADiscoveredConverterSavesAndRestoresTheStepRange()
    {
        var catalog = Catalog;

        #region range-nudge-round-trip
        var mutator = new RangeNudgeMutator(new StepRange(-0.5, 0.5));
        var json = ConfigurationJson.Write(catalog.Export(mutator));
        var restored = catalog.Build<IOperator<Mutation, RealVector>>(ConfigurationJson.Read(json));
        #endregion range-nudge-round-trip

        restored.ShouldBe(mutator);
        // The page quotes the exported document, indented.
        FormattedJson.Indented(json).ShouldBe(FormattedJson.Page("""
            {
              "version": 1,
              "root": {
                "type": "Example.RangeNudgeMutator",
                "parameters": {
                  "MaxDegreeOfParallelism": 1,
                  "Steps": {
                    "Maximum": 0.5,
                    "Minimum": -0.5
                  }
                }
              }
            }
            """));
    }

    [Fact]
    public void TheConverterAcceptsWholeNumbersAndReportsOtherValuesAtTheSetting()
    {
        var whole = new ConfigurationDocument(new ConfigurationDefinition("Example.RangeNudgeMutator",
            [("Steps", new ConfigurationValue.Data([("Maximum", 1), ("Minimum", 0)]))]));
        var text = new ConfigurationDocument(new ConfigurationDefinition("Example.RangeNudgeMutator",
            [("Steps", new ConfigurationValue.Data([("Maximum", 1), ("Minimum", "low")]))]));

        Catalog.Build<RangeNudgeMutator>(whole).Steps.ShouldBe(new StepRange(0, 1));
        // The page quotes this diagnostic.
        Catalog.CheckBuild<RangeNudgeMutator>(text).Diagnostics.ShouldHaveSingleItem()
            .ShouldBe(new ValidationDiagnostic("root.Steps", "expected a real number."));
    }

    [Fact]
    public void TheDescriptionShowsTheConvertersShape()
    {
        var steps = Catalog.Describe("Example.RangeNudgeMutator").ToPortable().Parameters.Single(parameter => parameter.Key == "Steps");

        steps.Participation.ShouldBe(ParameterParticipation.Setting);
        steps.Shape.ShouldBe(new ParameterShape.Object([("Maximum", new ParameterShape.Real()), ("Minimum", new ParameterShape.Real())]));
    }
}
