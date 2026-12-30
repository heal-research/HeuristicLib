using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;
using HEAL.HeuristicLib.Tests.Consumer;
using HEAL.HeuristicLib.Tests.TestSupport;
using State = HEAL.HeuristicLib.PopulationState<HEAL.HeuristicLib.RealVectors.RealVector>;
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
            [typeof(AlgorithmObservation<,>)] = "Iterations",
            [typeof(CreationObservation<>)] = "Creation",
            [typeof(CrossoverObservation<>)] = "Crossover",
            [typeof(EvaluationObservation<>)] = "Evaluation",
            [typeof(InterceptionObservation<,>)] = "Interception",
            [typeof(MutationObservation<>)] = "Mutation",
            [typeof(ExplorationObservation<>)] = "Exploration",
            [typeof(RefinementObservation<>)] = "Refinement",
            [typeof(ReplacementObservation<>)] = "Replacement",
            [typeof(SelectionObservation<>)] = "Selection",
            [typeof(TerminationObservation<>)] = "Termination"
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

        diagnostic.Code.ShouldBe(ConfigurationCodes.IncompatibleType);
        diagnostic.Path.ShouldBe("root.Observation");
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
        restricted.CheckBuild<IConfigurationNode<IAdaptation>>(Scaled("Doubled")).Diagnostics.ShouldHaveSingleItem()
            .ShouldReport(ConfigurationCodes.InvalidValue, "root.Scaling", "expected Identity.");
        restricted.CheckExport(new ScaledOffset<DoubledScaling>(1.5)).Diagnostics.ShouldHaveSingleItem()
            .ShouldReport(ConfigurationCodes.UnrepresentableValue, "Scaling", "DoubledScaling is not an option of this catalog.");
        // Filtering the configurations keeps the options.
        Consumer.Where((id, _) => id == "Consumer.ScaledOffset").Options.ShouldBe(Consumer.Options, ignoreOrder: true);
    }

    // No document can name an excluded option, also when a constructor or a closed slot selects it.
    [Fact]
    public void AnExcludedOptionIsRejectedWhereNoDocumentNamesIt()
    {
        var catalog = ConfigurationCatalog.Discover(typeof(ScaledOffset<>).Assembly, typeof(TypeChoiceTests).Assembly)
            .Where((id, _) => id is "Consumer.ScaledOffset" or "Choice.DefaultScaling");
        var restricted = catalog.WhereOption((name, _) => name != "Doubled");
        var document = new ConfigurationDocument(new ConfigurationDefinition("Choice.DefaultScaling"));
        var slot = typeof(ScaledOffset<DoubledScaling>);

        catalog.Build<DefaultScaling>(document).ShouldBe(new DefaultScaling());
        Should.Throw<InvalidOperationException>(() => restricted.Build<DefaultScaling>(document))
            .Message.ShouldBe("Adaptation.Scaling: DoubledScaling is not an option of this catalog.");
        restricted.CheckExport(new DefaultScaling()).Diagnostics.ShouldHaveSingleItem()
            .ShouldReport(ConfigurationCodes.UnrepresentableValue, "Adaptation.Scaling", "DoubledScaling is not an option of this catalog.");
        // The declaration is valid. The slot asks for a type that this host does not offer.
        restricted.Validate().Diagnostics.ShouldBeEmpty();
        restricted.CheckBuild(Scaled("Identity"), slot).Diagnostics
            .ShouldContain(finding => finding.Code == ConfigurationCodes.IncompatibleType && finding.Path == "root.Scaling");
        restricted.CheckBuild(Scaled("Doubled"), slot).Diagnostics
            .Select(finding => (finding.Code, finding.Path)).ShouldBe(
                [(ConfigurationCodes.IncompatibleType, "root"), (ConfigurationCodes.InvalidValue, "root.Scaling")]);
        Match(catalog).Compatibility.ShouldNotBe(ConfigurationCompatibility.Incompatible);
        Match(restricted).Compatibility.ShouldBe(ConfigurationCompatibility.Incompatible);
        Match(restricted).Reason.ShouldNotBeNull().Code.ShouldBe(ConfigurationCodes.IncompatibleType);

        ConfigurationMatch Match(ConfigurationCatalog host)
        {
            return host.FindCompatible(slot).Single(match => match.Description.Id == "Consumer.ScaledOffset");
        }
    }

    // A choice is a document key and a path segment, like every parameter name.
    [Theory]
    [InlineData("")]
    [InlineData("mode.name")]
    [InlineData("mode[0]")]
    public void AChoiceNeedsAParameterName(string name)
    {
        Should.Throw<ArgumentException>(() => new ConfigurationChoiceAttribute(name));
    }

    [Fact]
    public void ValidationReportsAChoiceWithoutAnyOptionLeft()
    {
        var empty = Consumer.WhereOption((_, type) => type.Assembly != typeof(ScaledOffset<>).Assembly);

        var diagnostic = empty.Validate().Diagnostics.ShouldHaveSingleItem();

        diagnostic.Code.ShouldBe(ConfigurationCodes.InvalidDeclaration);
        diagnostic.Location.Segments.ShouldBe([new ValidationSegment.Key("Consumer.ScaledOffset")]);
        diagnostic.Message.ShouldContain("Scaling");
        Should.Throw<InvalidOperationException>(() => empty.Describe("Consumer.ScaledOffset"));
        // The library's observations are still offered for the library's choice.
        empty.Describe("CountedAlgorithm").Parameters["Observation"].Choices.ShouldBe<string>(["Calls", "Iterations"]);
    }

    [Configuration("Choice.DefaultScaling")]
    public sealed record DefaultScaling : IConfigurationNode
    {
        public IConfigurationNode<IAdaptation> Adaptation { get; init; } = new ScaledOffset<DoubledScaling>(1.5);

        public static Parameter<DefaultScaling, IConfigurationNode<IAdaptation>> AdaptationParameter { get; } =
            new(nameof(Adaptation), static owner => owner.Adaptation, static (owner, value) => owner with { Adaptation = value });

        public static IReadOnlyList<IParameter> Parameters { get; } = [AdaptationParameter];

        public IReadOnlyList<IParameter> GetParameters() => Parameters;
    }
}
