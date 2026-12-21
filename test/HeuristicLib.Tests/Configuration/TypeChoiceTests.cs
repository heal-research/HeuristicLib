using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Inspection;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems.TestFunctions;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.Tests.Consumer;
using State = HEAL.HeuristicLib.Algorithms.PopulationState<HEAL.HeuristicLib.Encodings.RealVectors.RealVector>;
using Value = HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Tests.Configuration;

// A document selects a generic argument by the name of an option that the host's catalog discovered.
public sealed class TypeChoiceTests
{
    private static readonly ConfigurationCatalog Library = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);

    private static readonly ConfigurationCatalog Consumer =
        ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly, typeof(ScaledOffset<>).Assembly);

    private static ConfigurationDefinition Algorithm => new("GeneticAlgorithm",
    [
        ("Creator", new ConfigurationDefinition("RealVector.UniformDistributedCreator")),
        ("Crossover", new ConfigurationDefinition("RealVector.DiscreteCrossover")),
        ("Mutator", new ConfigurationDefinition("RealVector.GaussianMutator", [("Positions", 1), ("MutationStrength", 0.1)])),
        ("PopulationSize", 10), ("MaximumGenerations", 4)
    ]);

    private static ConfigurationDocument Counted(string observation)
    {
        return new(new ConfigurationDefinition("CountedAlgorithm",
        [
            ("Observation", observation), ("ChildAlgorithm", Algorithm), ("Counter", new ConfigurationDefinition("Counter"))
        ]));
    }

    private static ConfigurationDocument Scaled(string scaling)
    {
        return new(new ConfigurationDefinition("Consumer.ScaledOffset", [("Scaling", scaling), ("Offset", 1.5)]));
    }

    [Fact]
    public void EachScannedAssemblyContributesTheOptionsThatFitTheConstraints()
    {
        var library = Library.Describe("CountedAlgorithm").Bind<IAlgorithm<RealVector, State>>().Parameters["Observation"];
        var consumer = Consumer.Describe("CountedAlgorithm").Bind<IAlgorithm<RealVector, State>>().Parameters["Observation"];

        Library.Options.ShouldBe(new Dictionary<Type, string>
        {
            [typeof(AlgorithmCallObservation<,>)] = "Calls",
            [typeof(AlgorithmObservation<,>)] = "Iterations"
        }, ignoreOrder: true);
        library.Choices.ShouldBe<string>(["Calls", "Iterations"]);
        // The consumer's scalings do not satisfy the observation constraint, but its observation does.
        consumer.Choices.ShouldBe<string>(["Calls", "Consumer.EvenIterations", "Iterations"]);
        Consumer.Describe("Consumer.ScaledOffset").Parameters["Scaling"].Choices.ShouldBe<string>(["Doubled", "Identity"]);
    }

    [Fact]
    public void AConsumerOptionClosesFromTheLibraryOwnersArgumentsAndRoundTrips()
    {
        var document = ConfigurationJson.Read(ConfigurationJson.Write(Counted("Consumer.EvenIterations")));

        var counted = Consumer.Build<IAlgorithm<RealVector>>(document)
            .ShouldBeOfType<CountedAlgorithm<RealVector, State, EvenIterationObservation<RealVector, State>>>();
        var counter = counted.Counter.ShouldBeOfType<Counter>();
        var run = counted.CreateRun(new TestFunctionProblem(new SphereFunction(4)), RandomNumberGenerator.Create(42),
            cancellationToken: TestContext.Current.CancellationToken);
        run.Complete();

        // Four iterations, of which the second and the fourth count.
        run.Result(counter).CurrentCount.ShouldBe(2);
        var exported = Consumer.Export(counted);
        exported.GetParameterValue("Observation").ShouldBe(new Value.Text("Consumer.EvenIterations"));
        // A counter is compared by identity, so compare the documents.
        Consumer.Export(Consumer.Build<IAlgorithm<RealVector>>(exported)).ShouldBe(exported);
    }

    [Fact]
    public void AConsumerOwnerSelectsANongenericOption()
    {
        var offset = Consumer.Build<IConfigurationNode<IAdaptation>>(Scaled("Doubled")).ShouldBeOfType<ScaledOffset<DoubledScaling>>();
        var description = Consumer.Describe("Consumer.ScaledOffset");
        var scaling = description.Parameters["Scaling"];

        offset.Offset.ShouldBe(1.5);
        Consumer.Export(offset).ShouldBe(Scaled("Doubled"));
        description.IsBound.ShouldBeFalse();
        (scaling.IsRequired, scaling.IsNullable, scaling.HasKnownDefault, scaling.Participation)
            .ShouldBe((true, false, false, ParameterParticipation.Setting));
        scaling.Shape.ShouldBe(new ParameterShape.Enumeration(["Doubled", "Identity"]));
        description.ToJson().ShouldContain("""{"kind":"enumeration","choices":["Doubled","Identity"]}""");
        description.ToJson().ShouldNotContain(nameof(DoubledScaling));
    }

    [Fact]
    public void TheChoiceMustAgreeWithASlotThatBindsTheSameArgument()
    {
        var slot = typeof(CountedAlgorithm<RealVector, State, AlgorithmObservation<RealVector, State>>);

        var diagnostic = Consumer.CheckBuild(Counted("Calls"), slot).Diagnostics.ShouldHaveSingleItem();

        diagnostic.Path.ShouldBe("root");
        diagnostic.Message.ShouldStartWith("Observation 'Calls' of 'CountedAlgorithm' does not fit");
        Consumer.Describe("CountedAlgorithm").Bind(slot).Parameters["Observation"].Choices
            .ShouldBe<string>(["Calls", "Consumer.EvenIterations", "Iterations"]);
        Consumer.CheckBuild(Counted("Iterations"), slot).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void AChoiceWaitsForTheArgumentsItsConstraintsRead()
    {
        // Without its child, the counted algorithm's search state stays open, so no observation can be closed yet.
        var document = new ConfigurationDocument(new ConfigurationDefinition("CountedAlgorithm",
            [("Observation", "Calls"), ("Counter", new ConfigurationDefinition("Counter"))]));

        var report = Consumer.CheckBuild<IAlgorithm<RealVector>>(document);

        report.Diagnostics.Select(diagnostic => diagnostic.Path).ShouldBe<string>(["root.ChildAlgorithm"]);
    }

    [Fact]
    public void AHostRestrictsTheOptionsThatChoicesOfferReadAndExport()
    {
        var restricted = Consumer.WhereOption((name, _) => name != "Doubled");

        restricted.Options.Values.ShouldNotContain("Doubled");
        restricted.Describe("Consumer.ScaledOffset").Parameters["Scaling"].Choices.ShouldBe<string>(["Identity"]);
        restricted.CheckBuild<IConfigurationNode<IAdaptation>>(Scaled("Doubled")).Diagnostics
            .ShouldBe<ValidationDiagnostic>([new("root.Scaling", "expected Identity.")]);
        restricted.CheckExport(new ScaledOffset<DoubledScaling>(1.5)).Diagnostics.ShouldHaveSingleItem().Path.ShouldBe("Scaling");
        // Filtering the configurations keeps the options.
        Consumer.Where((id, _) => id == "Consumer.ScaledOffset").Options.ShouldBe(Consumer.Options, ignoreOrder: true);
    }

    [Fact]
    public void ValidationReportsAChoiceWithoutAnyOptionLeft()
    {
        var empty = Consumer.WhereOption((_, type) => type.Assembly != typeof(ScaledOffset<>).Assembly);

        var diagnostic = empty.Validate().Diagnostics.ShouldHaveSingleItem();

        diagnostic.Path.ShouldBe("Consumer.ScaledOffset");
        diagnostic.Message.ShouldContain("Scaling");
        Should.Throw<InvalidOperationException>(() => empty.Describe("Consumer.ScaledOffset"));
        // The library's observations are still offered for the library's choice.
        empty.Describe("CountedAlgorithm").Parameters["Observation"].Choices.ShouldBe<string>(["Calls", "Iterations"]);
    }
}
