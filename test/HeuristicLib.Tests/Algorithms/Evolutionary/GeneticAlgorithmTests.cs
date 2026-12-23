using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Operators.Creators;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Problems.TestFunctions;
using HEAL.HeuristicLib.Tests.Algorithms;
using HEAL.HeuristicLib.Tests.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;
using SinglePointCrossover = HEAL.HeuristicLib.Encodings.RealVectors.SinglePointCrossover;
using UniformDistributedCreator = HEAL.HeuristicLib.Encodings.RealVectors.UniformDistributedCreator;

namespace HEAL.HeuristicLib.Tests;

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

    // The first population holds the qualities 0 to 9, and every offspring is worse than all of them.
    private static IEnumerable<int> KeptMembers(CountOrFraction elites)
    {
        const int worst = 100;
        var problem = FuncProblem.Create(static (int candidate) => candidate, DummySearchSpace<int>.Instance, SingleObjective.Minimize);
        var algorithm = GeneticAlgorithm.Create(new PredefinedCandidatesCreator<int>([.. Enumerable.Range(0, 10)], new ConstantCreator(worst)),
            SelectFirstParentCrossover<int>.Instance, new ConstantMutator(worst), populationSize: 10, maximumGenerations: 2, mutationRate: 1.0, elites: elites);

        var population = algorithm.RunToCompletion(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken).Population;

        population.EvaluatedCandidates.Count.ShouldBe(10);
        return population.Candidates.Where(candidate => candidate < worst);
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
