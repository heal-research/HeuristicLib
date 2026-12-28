using HEAL.HeuristicLib.Analysis;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;
using HEAL.HeuristicLib.Tests.Consumer;
using HEAL.HeuristicLib.Tests.TestSupport;
using Named = System.Collections.Generic.Dictionary<string, HEAL.HeuristicLib.IConfigurationNode>;
using State = HEAL.HeuristicLib.PopulationState<HEAL.HeuristicLib.RealVectors.RealVector>;
using Value = HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Tests.Configuration;

// An analyzer placed in a configuration is saved as an ordinary child. A program finds it again by a name in the document.
public sealed class PlacedAnalyzerTests
{
    private static readonly ConfigurationCatalog Catalog =
        ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly, typeof(StateCountAnalyzer<,>).Assembly);

    private static readonly TestFunctionProblem Problem = new(new SphereFunction(4));

    // Mutates every child, so that a clock over the mutations moves.
    private static readonly GeneticAlgorithm<RealVector> Algorithm = new()
    {
        Creator = new UniformDistributedCreator(),
        Crossover = new DiscreteCrossover(),
        Mutator = new GaussianMutator(1, 0.1),
        PopulationSize = 10,
        MaximumGenerations = 6,
        MutationRate = 1
    };

    [Fact]
    public void ALoadedAnalyzerRecordsTheSameCurveWithTheSameCounter()
    {
        var mutations = new Counter();
        var best = Analyzer.BestSoFar<RealVector>([mutations.Clock], TraceRetention.EveryNth(2));
        var placed = Algorithm.Substitute(best, Algorithm.Mutator.Invocations.CountingCandidates(mutations));
        var original = Run(placed);

        var document = Transfer(Catalog.Export(placed, new Named { ["best"] = best, ["mutations"] = mutations }));
        var loaded = Catalog.Build<GeneticAlgorithm<RealVector>>(document, out var named);
        var run = Run(loaded);

        var found = named["best"].ShouldBeOfType<BestSoFarAnalyzer<RealVector>>();
        found.ShouldNotBeSameAs(best);
        var clock = named["mutations"].ShouldBeOfType<Counter>().Clock;
        var curve = run.Result(found).Select(point => (point.Evaluations, point.At(clock), point.Value[0])).ToArray();
        curve.Length.ShouldBeGreaterThan(1);
        curve[^1].Item2.ShouldBeGreaterThan(0);
        curve.ShouldBe(original.Result(best).Select(point => (point.Evaluations, point.At(mutations.Clock), point.Value[0])));
        Catalog.Export(loaded, named).ShouldBe(document);
    }

    // The core library has no analyzer of an algorithm that a document can hold, because traces hold functions.
    [Fact]
    public void AConsumersAnalyzerAndRetentionAreSavedLikeTheLibrarysOwn()
    {
        var mutations = new Counter();
        var states = new StateCountAnalyzer<RealVector, State>(mutations.Clock);
        var best = Analyzer.BestSoFar<RealVector>(retention: new FirstValuesRetention(2));
        IAlgorithm<RealVector, State> placed = Algorithm.Substitute(best, Algorithm.Mutator.Invocations.Counting(mutations)).Observed(states);

        var document = Transfer(Catalog.Export(placed, new Named { ["states"] = states, ["best"] = best }));
        var loaded = Catalog.Build<IAlgorithm<RealVector, State>>(document, out var named);
        var run = Run(loaded);

        document.Root.Type.ShouldBe("ObservedAlgorithm");
        document.GetParameterValue("Observation").ShouldBe("Iterations");
        var count = run.Result(named["states"].ShouldBeOfType<StateCountAnalyzer<RealVector, State>>());
        count.States.ShouldBe(6);
        count.LastTime.ShouldBeGreaterThan(0);
        run.Result((BestSoFarAnalyzer<RealVector>)named["best"]).Count.ShouldBe(2);
        JsonSchemaEvaluator.Accepts(Catalog.ToJsonSchema<IAlgorithm<RealVector, State>>(), ConfigurationJson.Write(document)).ShouldBeTrue();
    }

    // The chosen observation decides the type, although the analyzer also accepts every other one.
    [Fact]
    public void AnAnalyzerOfEveryObservationIsSavedWithTheChosenOne()
    {
        var any = new AnyObservationAnalyzer();
        var placed = Algorithm with { Mutator = Algorithm.Mutator.Observed(any) };

        var loaded = Catalog.Build<GeneticAlgorithm<RealVector>>(Transfer(Catalog.Export(placed, new Named { ["any"] = any })), out var named);

        var count = Run(loaded).Result(named["any"].ShouldBeOfType<AnyObservationAnalyzer>()).Value;
        count.ShouldBeGreaterThan(0);
        count.ShouldBe(Run(placed).Result(any).Value);
    }

    [Fact]
    public void AnOperatorObservedInSeveralPlacesKeepsOneAnalyzer()
    {
        var evaluator = new ProblemEvaluator<RealVector>();
        var best = Analyzer.BestSoFar(evaluator);
        var first = Algorithm with { Evaluator = evaluator, MaximumGenerations = 2 };
        IAlgorithm<RealVector, State> placed = PipelineAlgorithm.Create(first, first with { PopulationSize = 12 }).Substitute(best);

        var document = Transfer(Catalog.Export(placed, new Named { ["best"] = best }));
        var loaded = Catalog.Build<IAlgorithm<RealVector, State>>(document, out var named);

        Run(loaded).Result((BestSoFarAnalyzer<RealVector>)named["best"]).Latest!.Value.Evaluations
            .ShouldBe(Run(placed).Result(best).Latest!.Value.Evaluations);
        loaded.GetParameterValue("Algorithms[0].Evaluator").ShouldBeSameAs(loaded.GetParameterValue("Algorithms[1].Evaluator"));
    }

    // The counter has two places, so it becomes a definition without a name from the caller.
    [Fact]
    public void AnAnalyzerOfSeveralOperatorsStaysOneAnalyzer()
    {
        var best = Analyzer.BestSoFar<RealVector>();
        var first = Algorithm with { Evaluator = new ProblemEvaluator<RealVector>(), MaximumGenerations = 2 };
        var second = first with { Evaluator = new ProblemEvaluator<RealVector>(), PopulationSize = 12 };
        IAlgorithm<RealVector, State> placed = PipelineAlgorithm.Create(first, second).Substitute(best);

        var loaded = Catalog.Build<IAlgorithm<RealVector, State>>(
            Transfer(Catalog.Export(placed, new Named { ["best"] = best })), out var named);

        loaded.GetParameterValue("Algorithms[0].Evaluator").ShouldNotBeSameAs(loaded.GetParameterValue("Algorithms[1].Evaluator"));
        loaded.GetParameterValue("Algorithms[0].Evaluator.Receiver").ShouldBeSameAs(named["best"]);
        loaded.GetParameterValue("Algorithms[1].Evaluator.Receiver").ShouldBeSameAs(named["best"]);
        Run(loaded).Result((BestSoFarAnalyzer<RealVector>)named["best"]).Select(point => (point.Evaluations, point.Value[0]))
            .ShouldBe(Run(placed).Result(best).Select(point => (point.Evaluations, point.Value[0])));
    }

    [Fact]
    public void OnlyWhatADocumentNamesIsReturned()
    {
        var best = Analyzer.BestSoFar<RealVector>();

        var loaded = Catalog.Build<GeneticAlgorithm<RealVector>>(Catalog.Export(Algorithm.Substitute(best)), out var named);

        named.Keys.ShouldBe(["node1"]);
        named["node1"].ShouldBeSameAs(loaded.GetParameterValue("Evaluator.Receiver").ShouldBeOfType<BestSoFarAnalyzer<RealVector>>().Evaluations);
    }

    [Fact]
    public void AnUnusedDefinitionIsNotReturned()
    {
        var document = Catalog.Export(Algorithm).WithDefinition("unused", new ConfigurationDefinition("Counter"));

        Catalog.Build(document, typeof(GeneticAlgorithm<RealVector>), out var named);

        named.ShouldBeEmpty();
    }

    [Fact]
    public void ANameBelongsToOneConfigurationBelowTheRoot()
    {
        var counter = new Counter();

        Should.Throw<ArgumentException>(() => Catalog.Export(Algorithm, new Named { ["calls"] = counter }))
            .Message.ShouldStartWith("'calls' names a configuration that the document does not store below its root.");
        Should.Throw<ArgumentException>(() => Catalog.Export(Algorithm, new Named { ["root"] = Algorithm }));
        Should.Throw<ArgumentException>(() => Catalog.Export(Algorithm, new Named { ["a"] = counter, ["b"] = counter }))
            .Message.ShouldStartWith("'b' and 'a' name the same configuration.");
        var blank = Should.Throw<ArgumentException>(() => Catalog.Export(Algorithm, new Named { [" "] = Algorithm.Mutator }));
        blank.Message.ShouldStartWith("The name of a configuration is blank.");
        blank.ParamName.ShouldBe("named");
    }

    [Fact]
    public void AGeneratedNameDoesNotReplaceAChosenOne()
    {
        var chosen = new Counter();
        var other = new Counter();
        var mutator = Algorithm.Mutator.Counted(chosen).Counted(chosen).Counted(other).Counted(other);

        var document = Catalog.Export(mutator, new Named { ["node1"] = chosen });

        document.Definitions.Select(pair => pair.Key).Order().ShouldBe(["node1", "node2"]);
        document.GetParameterValue("ChildOperator.ChildOperator.Counter").ShouldBe(new Value.Reference("node1"));
        document.GetParameterValue("Counter").ShouldBe(new Value.Reference("node2"));
    }

    [Fact]
    public void AnAnalyzerThatHoldsAFunctionIsReportedAtTheFunction()
    {
        var placed = Algorithm.Substitute(
            Algorithm.Mutator.Invocations.Trace(observation => observation.Offspring.Count),
            Algorithm.Crossover.Invocations.Aggregate(() => new List<int>(), (counts, observation) => counts.Add(observation.Offspring.Count)),
            Algorithm.Selector.Invocations.Observing(_ => { }));

        Catalog.CheckExport(placed).Diagnostics.Where(finding => finding.Code == ConfigurationCodes.RuntimeOnly).Select(finding => finding.Path)
            .ShouldBe(["Crossover.Receiver.Create", "Crossover.Receiver.Update", "Mutator.Receiver.Value", "Selector.Receiver.Callback"], ignoreOrder: true);
    }

    [Fact]
    public void AComparerIsReportedAtItsPath()
    {
        var comparer = Comparer<ObjectiveVector>.Create((left, right) => left[0].CompareTo(right[0]));

        var finding = Catalog.CheckExport(Algorithm.Substitute(Analyzer.BestSoFar<RealVector>(objectiveComparer: comparer))).Diagnostics.ShouldHaveSingleItem();

        (finding.Code, finding.Path).ShouldBe((ConfigurationCodes.UnrepresentableValue, "Evaluator.Receiver.ObjectiveComparer"));
    }

    // The receiver and its clocks are children, so a substitution also reaches a counter that only a clock holds.
    [Fact]
    public void ReplacingACounterAlsoReplacesItInTheClocksOfAnAnalyzer()
    {
        var mutations = new Counter();
        var replacement = new Counter();
        var best = Analyzer.BestSoFar<RealVector>([mutations.Clock]);
        var trace = Algorithm.Crossover.Invocations.Trace(observation => observation.Offspring.Count, [mutations.Clock]);

        var changed = Algorithm.Substitute(best, trace).Substitute(mutations, _ => replacement);

        changed.GetParameterValue("Evaluator.Receiver.Clocks[0].Counter").ShouldBeSameAs(replacement);
        changed.GetParameterValue("Crossover.Receiver.Clocks[0].Counter").ShouldBeSameAs(replacement);
    }

    [Fact]
    public void RetentionsWithTheSameSettingsAreEqualAlsoAfterLoading()
    {
        var retentions = Create();

        retentions.ShouldBe(Create());
        retentions.Distinct().Count().ShouldBe(retentions.Length);
        retentions.Select(retention => Catalog.Build<TraceRetention>(Transfer(Catalog.Export(retention)))).ShouldBe(retentions);

        static TraceRetention[] Create() =>
        [
            TraceRetention.EveryObservation(), TraceRetention.EveryNth(2), TraceRetention.EveryNth(3), TraceRetention.OnChange(),
            TraceRetention.LatestOnly(), new FirstValuesRetention(2), new FirstValuesRetention(3)
        ];
    }

    [Fact]
    public void EverySettingOfAPlacedAnalyzerCanBeReplaced()
    {
        var best = Analyzer.BestSoFar<RealVector>(retention: TraceRetention.EveryNth(2));
        var placed = Algorithm.Substitute(best);
        var counter = new Counter();
        var comparer = Comparer<ObjectiveVector>.Default;

        var changed = placed.WithParameterValue("Evaluator.Receiver.Retention.Interval", 3).Substitute(best.Evaluations, _ => counter)
            .WithParameterValue("Evaluator.Receiver.ObjectiveComparer", comparer);

        var analyzer = changed.GetParameterValue("Evaluator.Receiver").ShouldBeOfType<BestSoFarAnalyzer<RealVector>>();
        analyzer.Retention.ShouldBeOfType<EveryNthRetention>().Interval.ShouldBe(3);
        analyzer.Evaluations.ShouldBeSameAs(counter);
        analyzer.ObjectiveComparer.ShouldBeSameAs(comparer);
    }

    // A function that is declared as a setting cannot hide a placement, so the run still notices what was not placed.
    [Fact]
    public void APlacedTraceDoesNotHideThatAnotherAnalyzerWasForgotten()
    {
        var run = Algorithm.CreateRun(Problem, RandomNumberGenerator.Create(42), [Algorithm.Mutator.Invocations.Trace(observation => observation.Offspring.Count)],
            cancellationToken: TestContext.Current.CancellationToken);

        Should.Throw<InvalidOperationException>(() => run.Result(Analyzer.BestSoFar<RealVector>()));
    }

    [Fact]
    public void ADraftListsTheAnalyzersThatFitTheObservation()
    {
        var document = Catalog.Export(Algorithm.Substitute(Analyzer.BestSoFar<RealVector>()));

        Catalog.FindCompatible<GeneticAlgorithm<RealVector>>(document, "Evaluator.Receiver")
            .Where(match => match.Compatibility != ConfigurationCompatibility.Incompatible).Select(match => match.Description.Id)
            .ShouldBe(["BestSoFarAnalyzer", "Consumer.AnyObservationAnalyzer"]);
        // The operation of the evaluator slot admits no other observation.
        Catalog.CheckBuild<GeneticAlgorithm<RealVector>>(document.WithParameterValue("Evaluator.Observation", "Mutation")).Diagnostics
            .ShouldContain(finding => finding.Path == "root.Evaluator.Observation" && finding.Code == ConfigurationCodes.InvalidValue);
    }

    private static ConfigurationDocument Transfer(ConfigurationDocument document) => ConfigurationJson.Read(ConfigurationJson.Write(document));

    private static AlgorithmRun Run(IAlgorithm<RealVector, State> algorithm)
    {
        var run = algorithm.CreateRun(Problem, RandomNumberGenerator.Create(42));
        run.Complete();
        return run;
    }
}
