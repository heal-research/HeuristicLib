using HEAL.HeuristicLib.Analysis;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.RealVectors;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.Configuration;

public sealed class ConfigurationChoiceSpecs
{
    private static ConfigurationDefinition Algorithm => new("GeneticAlgorithm",
    [
        ("Creator", new ConfigurationDefinition("RealVector.UniformDistributedCreator")),
        ("Crossover", new ConfigurationDefinition("RealVector.DiscreteCrossover")),
        ("Mutator", new ConfigurationDefinition("RealVector.GaussianMutator", [("Positions", 1), ("MutationStrength", 0.1)]))
    ]);

    [Fact]
    public void ChooseWhatACountedAlgorithmCountsByName()
    {
        var catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);
        var observation = catalog.Describe("CountedAlgorithm").Bind<IAlgorithm<RealVector, PopulationState<RealVector>>>()
            .Parameters["Observation"];
        var document = new ConfigurationDocument(new ConfigurationDefinition("CountedAlgorithm",
        [
            ("Observation", "Iterations"), ("ChildAlgorithm", Algorithm), ("Counter", new ConfigurationDefinition("Counter"))
        ]));

        var counted = catalog.Build<IAlgorithm<RealVector>>(document);

        observation.Choices.ShouldBe<string>(["Calls", "Iterations"]);
        counted.ShouldBeOfType<CountedAlgorithm<RealVector, PopulationState<RealVector>, AlgorithmObservation<RealVector, PopulationState<RealVector>>>>();
        catalog.Export(counted).GetParameterValue("Observation").ShouldBe(new ConfigurationValue.Text("Iterations"));
    }

    [Fact]
    public void OfferOnlyTheOptionsAHostSupports()
    {
        var catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly)
            .WhereOption((name, _) => name == "Iterations")
            // Without an operator observation, this wrapper has nothing left to choose.
            .Where((id, _) => id != "ObservedOperator");

        var observation = catalog.Describe("CountedAlgorithm").Parameters["Observation"];

        observation.Choices.ShouldBe<string>(["Iterations"]);
        catalog.Validate().ThrowIfInvalid();
    }

    [Fact]
    public void ShipAConverterBesideTheConfigurationThatNeedsIt()
    {
        var catalog = ConfigurationCatalog.Discover(typeof(HeatedOffset).Assembly);
        var offset = new HeatedOffset(new Celsius(21.5));

        var document = catalog.Export(offset);

        document.GetParameterValue("Start").ShouldBe(new ConfigurationValue.Real(21.5));
        catalog.Build<HeatedOffset>(document).ShouldBe(offset);
    }

    [Fact]
    public void SelectAConsumerStrategyThroughAGenericArgument()
    {
        var catalog = ConfigurationCatalog.Discover(typeof(SwitchedOffset<>).Assembly);
        var document = new ConfigurationDocument(new ConfigurationDefinition("Spec.SwitchedOffset", [("Sign", "Negative")]));

        var offset = catalog.Build<IConfigurationNode<IAdaptation>>(document);

        offset.ShouldBeOfType<SwitchedOffset<Negative>>();
        catalog.Describe("Spec.SwitchedOffset").Parameters["Sign"].Choices.ShouldBe<string>(["Negative", "Positive"]);
    }
}

public readonly record struct Celsius(double Degrees);

// A consumer's converter. Every catalog that scans this assembly uses it.
[ConfigurationConverter]
public sealed class CelsiusConverter : IConfigurationValueConverter<Celsius>
{
    public ParameterShape Describe() => new ParameterShape.Real();

    public ConfigurationValue Encode(Celsius value) => value.Degrees;

    public Celsius Decode(ConfigurationValue value)
    {
        return value is ConfigurationValue.Real degrees ? new Celsius(degrees.Value) : throw new InvalidOperationException("Expected degrees.");
    }
}

[Configuration("Spec.HeatedOffset")]
public sealed record HeatedOffset(Celsius Start) : IConfigurationNode<IAdaptation>
{
    public static Parameter<HeatedOffset, Celsius> StartParameter { get; } =
        new(nameof(Start), static node => node.Start, static (node, value) => node with { Start = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [StartParameter];

    public IReadOnlyList<IParameter> GetParameters() => Parameters;

    public IAdaptation CreateExecutionNode(ResolutionScope scope) => new AdaptedOffset { Offset = Start.Degrees };
}

public interface ISign
{
    static abstract double Factor { get; }
}

[ConfigurationOption("Positive")]
public readonly struct Positive : ISign
{
    public static double Factor => 1;
}

[ConfigurationOption("Negative")]
public readonly struct Negative : ISign
{
    public static double Factor => -1;
}

// A consumer's configuration whose strategy a document selects by name.
[Configuration("Spec.SwitchedOffset")]
public sealed record SwitchedOffset<[ConfigurationChoice("Sign")] TSign> : IConfigurationNode<IAdaptation> where TSign : ISign
{
    public IAdaptation CreateExecutionNode(ResolutionScope scope) => new AdaptedOffset { Offset = TSign.Factor };
}
