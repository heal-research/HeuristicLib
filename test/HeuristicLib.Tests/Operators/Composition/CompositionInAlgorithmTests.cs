using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;
using static HEAL.HeuristicLib.Tests.Operators.Composition.CompositionFixture;

namespace HEAL.HeuristicLib.Tests.Operators.Composition;

/// <summary>Saving, validation and analysis of all compositions, each in a slot of a genetic algorithm.</summary>
public sealed class CompositionInAlgorithmTests
{
    private static readonly ConfigurationCatalog Catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);

    private static readonly UniformDistributedCreator Creator = new();
    private static readonly DiscreteCrossover Crossover = new();
    private static readonly GaussianMutator Mutator = new(1.0, 0.1);
    private static readonly MutationRefiner<RealVector> Refiner = Mutator.AsRefiner();
    private static readonly ITrigger Trigger = HeuristicLib.Trigger.EveryNthIteration(2);
    private static readonly OutsideSearchSpaceCondition<RealVector> Outside = new();
    private static readonly RemoveDuplicatesInterceptor<RealVector, PopulationState<RealVector>> Interceptor = new(EqualityComparer<RealVector>.Default);
    private static readonly NoChangeOperator<Interception<PopulationState<RealVector>>, RealVector> Identity = new();

    private static readonly GeneticAlgorithm<RealVector> Base = GeneticAlgorithm.Create(Creator, Crossover, Mutator, populationSize: 10, maximumGenerations: 5, mutationRate: 0.5);

    private static readonly Dictionary<string, GeneticAlgorithm<RealVector>> Cases = new()
    {
        ["pipeline mutator"] = Base with { Mutator = Mutator.Then(Mutator) },
        ["pipeline refiner"] = Base with { Refiner = Refiner.Then(Refiner) },
        ["pipeline interceptor"] = Base with { Interceptor = Identity.Then(Identity) },
        ["iterated mutator"] = Base with { Mutator = Mutator.AsIterated(2) },
        ["iterated refiner"] = Base with { Refiner = Refiner.AsIterated(2) },
        ["iterated interceptor"] = Base with { Interceptor = Identity.AsIterated(2) },
        ["interceptor at a rate"] = Base with { Interceptor = Identity.AppliedAtRate(0.5) },
        ["interceptor when"] = Base with { Interceptor = Identity.AppliedWhen(Trigger) },
        ["refiner as mutator"] = Base with { Mutator = Refiner.AsMutator() },
        ["creator as mutator"] = Base with { Mutator = Creator.AsMutator().AppliedAtRate(0.1) },
        ["crossover as mutator"] = Base with { Mutator = Crossover.AsMutator(Creator) },
        ["mutated creator"] = Base with { Creator = Creator.TransformWith(Mutator) },
        ["refined creator"] = Base with { Creator = Creator.TransformWith(Refiner) },
        ["mutated crossover"] = Base with { Crossover = Crossover.TransformWith(Mutator) },
        ["refined crossover"] = Base with { Crossover = Crossover.TransformWith(Refiner) },
        ["refined mutator"] = Base with { Mutator = Mutator.TransformWith(Refiner) },
        ["checked mutator"] = Base with { Mutator = Mutator.CheckedForImprovement() },
        ["best creator"] = Base with { Creator = Creator.BestOf(3) },
        ["best crossover"] = Base with { Crossover = Crossover.BestOf(3) },
        ["best mutator"] = Base with { Mutator = Mutator.BestOf(3) },
        ["best refiner"] = Base with { Refiner = Refiner.BestOf(3) },
        ["mutator when"] = Base with { Mutator = Mutator.AppliedWhen(Trigger) },
        ["refiner when"] = Base with { Refiner = Refiner.AppliedWhen(Trigger) },
        ["crossover when"] = Base with { Crossover = Crossover.AppliedWhen(Trigger) },
        ["terminator when"] = Base with { Terminator = new AfterIterationsTerminator<RealVector>(2).AppliedWhen(Trigger) },
        ["mutator cycle"] = Base with { Mutator = Mutator.CycleWith(new PolynomialMutator()) },
        ["crossover cycle"] = Base with { Crossover = Crossover.CycleWith(new BlendAlphaCrossover(), Trigger) },
        ["selector cycle"] = Base with { Selector = Base.Selector.CycleWith(new RandomSelector<RealVector>()) },
        ["evaluator cycle"] = Base with { Evaluator = Base.Evaluator.CycleWith(new ProblemEvaluator<RealVector>()) },
        ["truncation"] = Base with { Selector = new RandomSelector<RealVector>().Among(new BestSelector<RealVector>(), 0.5) },
        ["mixed selector"] = Base with { Selector = Base.Selector.MixedWith(new RandomSelector<RealVector>(), 0.3) },
        ["mutator if"] = Base with { Mutator = Mutator.AppliedIf(new InSearchSpaceCondition<RealVector>()) },
        ["refiner if"] = Base with { Refiner = Refiner.AppliedIf(Outside) },
        ["evaluator if"] = Base with { Evaluator = Base.Evaluator.AppliedIf(Outside, new ProblemEvaluator<RealVector>()) }
    };

    public static TheoryData<string> Names => [.. Cases.Keys];

    [Theory]
    [MemberData(nameof(Names))]
    public void IsValidRunsAndRepeats(string name)
    {
        var problem = new TestFunctionProblem(new SphereFunction(3));

        RealVector[] Run() => [.. Cases[name].CreateRun(problem, Rng(), cancellationToken: TestContext.Current.CancellationToken).Complete().Population.Candidates];

        Run().ShouldBe(Run());
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void IsSavedAndLoaded(string name)
    {
        var configuration = Cases[name];
        Catalog.CheckExport(configuration).ToString().ShouldBe("valid");

        var document = Catalog.Export(configuration);
        var json = ConfigurationJson.Write(document);
        var loaded = (GeneticAlgorithm<RealVector>)Catalog.Build(ConfigurationJson.Read(json), typeof(GeneticAlgorithm<RealVector>));

        loaded.ShouldBe(configuration);
        ConfigurationJson.Write(Catalog.Export(loaded)).ShouldBe(json);
    }

    [Fact]
    public void TheReplacer_IsSavedAndLoaded()
    {
        var configuration = IslandGeneticAlgorithm.Create(Creator, Crossover, Mutator) with { ImmigrantReplacer = new RandomSelector<RealVector>().AsReplacer(previousPopulationCompetes: true) };

        Catalog.Build(ConfigurationJson.Read(ConfigurationJson.Write(Catalog.Export(configuration))), typeof(IslandGeneticAlgorithm<RealVector>)).ShouldBe(configuration);
    }

    [Fact]
    public void EveryDeclaration_CanBeDescribed() => Catalog.Validate().ToString().ShouldBe("valid");

    public static TheoryData<string, string> InvalidSettings => new()
    {
        { "best mutator", "Mutator.Trials" }
    };

    [Theory]
    [MemberData(nameof(InvalidSettings))]
    public void AnInvalidSetting_IsReportedAtItsLocation(string name, string path)
    {
        Report(Cases[name].WithParameterValue(path, 0)).ShouldContain($"{path}: must be positive");
    }

    [Fact]
    public void OtherInvalidSettings_AreReportedAtTheirLocation()
    {
        Report(Base with { Selector = new RandomSelector<RealVector>().Among(new BestSelector<RealVector>(), 0.0) }).ShouldContain("Selector.PoolSize: must be positive");
        Report(Base with { Selector = MixedSelector.Create<RealVector>() }).ShouldContain("Selector.ChildOperators: must not be empty");
        Report(Base with { Selector = MixedSelector.Create([Base.Selector], [1, 2]) }).ShouldContain("Selector.Weights: must be empty or hold one weight");
        Report(Base with { Mutator = CycleOperator.Create<Mutation, RealVector>() }).ShouldContain("Mutator.ChildOperators: must not be empty");
        Report(Base with { Mutator = Mutator.AppliedWhen(HeuristicLib.Trigger.EveryNthIteration(0)) }).ShouldContain("Mutator.Trigger.Interval: must be positive");
        Report(Base with { Mutator = Mutator.CycleWith(Mutator, HeuristicLib.Trigger.EveryNthIteration(0)) }).ShouldContain("Mutator.Trigger.Interval: must be positive");
        Report(Base with { Mutator = Crossover.AsMutator(Creator.BestOf(0)) }).ShouldContain("Mutator.PartnerCreator.Trials: must be positive");
    }

    private static string Report(GeneticAlgorithm<RealVector> algorithm) =>
        SearchConfigurationValidation.Validate(algorithm, new BoundedRealVectorSearchSpace(3, -1, 1)).ToString();

    [Fact]
    public void AnalyzersSeeBothSidesOfAConversion()
    {
        var refiner = new Halve();
        var asMutator = refiner.AsMutator();
        var outer = new Counter();
        var inner = new Counter();
        var algorithm = GeneticAlgorithm.Create(new Uniform(), new RandomParent(), asMutator, populationSize: 10, maximumGenerations: 5, mutationRate: 1);

        var run = algorithm.CreateRun(Problem, Rng(), [asMutator.Invocations.Counting(outer), refiner.Invocations.Counting(inner)], cancellationToken: TestContext.Current.CancellationToken);
        run.Complete();

        run.Result(outer).CurrentCount.ShouldBe(4);
        run.Result(inner).CurrentCount.ShouldBe(4);
    }

    [Fact]
    public void ASharedCache_ServesTheEvaluationsAfterBestOf()
    {
        var problemEvaluator = new ProblemEvaluator<RealVector>();
        var cached = problemEvaluator.Cached();
        var misses = new Counter();
        var algorithm = GeneticAlgorithm.Create(new Uniform(), new RandomParent(), new Noise().BestOf(3, cached), evaluator: cached, populationSize: 10, maximumGenerations: 2, mutationRate: 1, elites: 0);

        var run = algorithm.CreateRun(Problem, Rng(), [problemEvaluator.Invocations.CountingCandidates(misses)], cancellationToken: TestContext.Current.CancellationToken);
        run.Complete();

        // 10 initial candidates and 3 trials for each of 10 offspring. The kept offspring cost nothing more.
        run.Result(misses).CurrentCount.ShouldBe(40);
    }
}
