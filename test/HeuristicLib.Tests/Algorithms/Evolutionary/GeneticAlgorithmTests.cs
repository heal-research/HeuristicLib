using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;
using HEAL.HeuristicLib.Tests.Algorithms;
using HEAL.HeuristicLib.Tests.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;
using SinglePointCrossover = HEAL.HeuristicLib.RealVectors.SinglePointCrossover;
using UniformDistributedCreator = HEAL.HeuristicLib.RealVectors.UniformDistributedCreator;

namespace HEAL.HeuristicLib.Tests.Evolutionary;

public class GeneticAlgorithmTests
{
    [Fact]
    public void GeneticAlgorithm_ConfigurationRetainsConfiguredValues()
    {
        var creator = new UniformDistributedCreator { Maximum = 3.0 };
        var crossover = new SinglePointCrossover();
        var mutator = new GaussianMutator(0.1, 0.1);
        var evaluator = new DummyEvaluator<RealVector, BoundedRealVectorSearchSpace, IProblem<RealVector, BoundedRealVectorSearchSpace>>();
        var selector = new RandomSelector<RealVector>();

        var algorithm = new GeneticAlgorithm<RealVector>
        {
            PopulationSize = 250,
            Creator = creator,
            Crossover = crossover,
            Mutator = mutator,
            MutationRate = 0.15,
            Evaluator = evaluator,
            Selector = selector,
            Elites = 1
        };

        algorithm.PopulationSize.ShouldBe(250);
        algorithm.Creator.ShouldBeSameAs(creator);
        algorithm.Crossover.ShouldBeSameAs(crossover);
        algorithm.Mutator.ShouldBeSameAs(mutator);
        algorithm.MutationRate.ShouldBe(0.15);
        algorithm.Evaluator.ShouldBeSameAs(evaluator);
        algorithm.Selector.ShouldBeSameAs(selector);
        algorithm.Elites.ShouldBe(1);
        algorithm.Terminator.ShouldBeNull();
        algorithm.MaximumGenerations.ShouldBe(GeneticAlgorithmDefaults.MaximumGenerations);
        algorithm.Interceptor.ShouldBeNull();
    }

    // populationSize: rejected for size <= 0; built for size >= 1.
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    public void CreateExecutor_RequiresAPositivePopulationSize(int populationSize, bool builds)
    {
        var algorithm = AlgorithmTrial.Genetic(ExecutorConstruction.RealVectorSpace) with { PopulationSize = populationSize };

        ExecutorConstruction.ShouldBuildOnlyWhen(builds,
            () => ExecutorConstruction.BuildAlgorithm<PopulationState<RealVector>>(algorithm, SingleObjective.Minimize),
            nameof(GeneticAlgorithm<>.PopulationSize));
    }

    // Without elites, neither replacement nor elite selection ranks the population, so a Pareto objective serves.
    [Fact]
    public void Run_WithoutElites_NeedsNoTotalOrder()
    {
        var problem = new MultiObjectiveTestFunctionProblem(new Zdt1(dimension: 3));
        var algorithm = new GeneticAlgorithm<RealVector>
        {
            PopulationSize = 4,
            MaximumGenerations = 2,
            Creator = new UniformDistributedCreator(),
            Crossover = new SinglePointCrossover(),
            Mutator = new GaussianMutator(0.1, 0.1),
            MutationRate = 0.5,
            Selector = new RandomSelector<RealVector>().CombinedWithElites(0),
            Elites = 0
        };

        algorithm.Validate(problem).IsValid.ShouldBeTrue();
        algorithm.RunToCompletion(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken)
            .Population.EvaluatedCandidates.Count.ShouldBe(4);
    }

    // elites as a share of the 10 members: none for NaN or share <= 0; rounded up for share > 0, capped at the population
    [Theory]
    [InlineData(double.NaN, 0)]
    [InlineData(-0.5, 0)]
    [InlineData(0.0, 0)]
    [InlineData(0.01, 1)]
    [InlineData(0.2, 2)]
    [InlineData(0.25, 3)]
    [InlineData(1.0, 10)]
    [InlineData(double.PositiveInfinity, 10)]
    public void AShareOfElites_KeepsThatShareOfThePopulation(double share, int kept)
    {
        KeptMembers(share).ShouldBe(Enumerable.Range(0, kept));
    }

    [Fact]
    public void AnIntegerNumberOfElites_IsACount()
    {
        KeptMembers(1).ShouldBe([0]);
        KeptMembers(3).ShouldBe([0, 1, 2]);
    }

    private static IProblem<int, DummySearchSpace<int>> IdentityProblem { get; } =
        FuncProblem.Create(static (int candidate) => candidate, DummySearchSpace<int>.Instance, SingleObjective.Minimize);

    // The first population holds the qualities 0 to 9, and every offspring has the given quality.
    private static GeneticAlgorithm<int> CreateConstant(int quality)
    {
        return GeneticAlgorithm.Create(new PredefinedCandidatesCreator<int>([.. Enumerable.Range(0, 10)], new ConstantCreator(quality)),
            SelectFirstParentCrossover<int>.Instance, new ConstantMutator(quality), populationSize: 10, maximumGenerations: 2, mutationRate: 1.0);
    }

    // Every offspring is worse than the whole first population.
    private static IEnumerable<int> KeptMembers(CountOrFraction elites)
    {
        const int worst = 100;
        var algorithm = CreateConstant(worst) with { Elites = elites };

        var population = algorithm.RunToCompletion(IdentityProblem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken).Population;

        population.EvaluatedCandidates.Count.ShouldBe(10);
        return population.Candidates.Where(candidate => candidate < worst);
    }

    // numberOfOffspring: null fills the places of the 10 that the elites leave, with at least one offspring.
    [Theory]
    [InlineData(0, null, 10)]
    [InlineData(1, null, 9)]
    [InlineData(3, null, 7)]
    [InlineData(10, null, 1)]
    [InlineData(int.MaxValue, null, 1)]
    [InlineData(1, 1.0, 10)]
    [InlineData(1, 1.25, 13)]
    [InlineData(3, 0.7, 7)]
    [InlineData(3, 0.71, 8)]
    public void NumberOfOffspring_SetsTheEvaluationsOfAGeneration(int elites, double? numberOfOffspring, int expected)
    {
        var algorithm = CreateConstant(quality: 100) with { Elites = elites, NumberOfOffspring = numberOfOffspring };
        var evaluations = new Counter();
        var run = algorithm.CreateRun(IdentityProblem, RandomNumberGenerator.Create(42), [algorithm.Evaluator.Invocations.CountingCandidates(evaluations)],
            cancellationToken: TestContext.Current.CancellationToken);

        run.Complete();

        run.Result(evaluations).CurrentCount.ShouldBe(10 + expected);
    }

    // The first population holds the qualities 0 to 9.
    [Theory]
    [InlineData(100, new[] { 0, 100, 100, 100, 100, 100, 100, 100, 100, 100 })]
    [InlineData(-1, new[] { -1, -1, -1, -1, -1, -1, -1, -1, -1, -1 })]
    public void WithAsManyOffspringAsPlaces_AnEliteSurvivesUnlessAllOffspringAreBetter(int quality, int[] expected)
    {
        var algorithm = CreateConstant(quality) with { Elites = 1, NumberOfOffspring = 1.0 };

        var population = algorithm.RunToCompletion(IdentityProblem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken).Population;

        population.Candidates.ShouldBe(expected);
    }

    // The single offspring takes the place of the worst elite, 9, only if it is better.
    [Theory]
    [InlineData(-1, new[] { -1, 0, 1, 2, 3, 4, 5, 6, 7, 8 })]
    [InlineData(100, new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9 })]
    public void WithElitesInEveryPlace_OneOffspringCompetesWithThem(int quality, int[] expected)
    {
        var algorithm = CreateConstant(quality) with { Elites = 1.0 };

        var population = algorithm.RunToCompletion(IdentityProblem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken).Population;

        population.Candidates.ShouldBe(expected);
    }

    [Fact]
    public void WithoutElites_AsManyOffspringAsPlacesNeedNoTotalOrder()
    {
        var problem = FuncProblem.Create(static (int candidate) => new ObjectiveVector(candidate, -candidate), DummySearchSpace<int>.Instance, MultiObjective.Minimize(2));
        var algorithm = CreateConstant(quality: 100) with { Elites = 0, NumberOfOffspring = 1.0, Selector = new RandomSelector<int>() };

        var population = algorithm.RunToCompletion(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken).Population;

        population.Candidates.ShouldBe(Enumerable.Repeat(100, 10));
    }

    [Fact]
    public void APopulationWithFewerMembersThanElites_IsFilledWithOffspring()
    {
        var algorithm = CreateConstant(quality: 100) with { Elites = 3, MaximumGenerations = 1 };
        var state = Population.From([EvaluatedCandidate.From(1, new ObjectiveVector(1)), EvaluatedCandidate.From(2, new ObjectiveVector(2))]).ToPopulationState();

        var population = algorithm.RunToCompletion(IdentityProblem, RandomNumberGenerator.Create(42), state, TestContext.Current.CancellationToken).Population;

        population.Candidates.ShouldBe([1, 2, 100, 100, 100, 100, 100, 100, 100, 100]);
    }

    private sealed record ConstantCreator(int Value) : StatelessCreator<int>
    {
        public override IReadOnlyList<int> Create(int count, IRandomNumberGenerator random)
        {
            return [.. Enumerable.Repeat(Value, count)];
        }
    }

    private sealed record ConstantMutator(int Value) : StatelessMutator<int>
    {
        public override IReadOnlyList<int> Mutate(IReadOnlyList<int> parents, IRandomNumberGenerator random)
        {
            return [.. Enumerable.Repeat(Value, parents.Count)];
        }
    }
}
