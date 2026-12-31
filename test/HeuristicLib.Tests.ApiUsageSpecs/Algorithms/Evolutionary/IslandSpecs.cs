using HEAL.HeuristicLib.Composition;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.Permutations;
using HEAL.HeuristicLib.TravelingSalesman;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.Evolutionary;

public class IslandSpecs
{
    [Fact]
    public void EveryConstructionForm_TakesTheSameDefaults()
    {
        var problem = new TravelingSalesmanProblem();

        var recommended = IslandGeneticAlgorithm.For(problem);
        var fromSearchSpace = IslandGeneticAlgorithm.For(problem.SearchSpace, crossover: recommended.Crossover);
        var created = IslandGeneticAlgorithm.Create(recommended.Creator, recommended.Crossover, recommended.Mutator);
        var constructed = new IslandGeneticAlgorithm<Permutation>
        {
            Creator = recommended.Creator,
            Crossover = recommended.Crossover,
            Mutator = recommended.Mutator
        };

        recommended.ShouldBe(constructed);
        fromSearchSpace.ShouldBe(constructed);
        created.ShouldBe(constructed);
    }

    [Fact]
    public void EveryConstructionForm_TakesEverySetting()
    {
        var problem = new TravelingSalesmanProblem();
        var creator = new RandomPermutationCreator();
        var crossover = new OrderCrossover();
        var mutator = new SwapMutator();
        var selector = new TournamentSelector<Permutation>(tournamentSize: 4);
        var evaluator = new ProblemEvaluator<Permutation>().Cached();
        var refiner = NoChangeOperator<Refinement, Permutation>.Instance;
        var terminator = StagnationTerminator.For(problem, stagnationThreshold: 50);
        var interceptor = new NoChangeOperator<Interception<IslandState<Permutation>>, Permutation>();
        var emigrantSelector = new RandomSelector<Permutation>();
        var immigrantReplacer = new ElitismReplacer<Permutation>(elites: 4);
        var reevaluation = Trigger.EveryNthIteration(5);

        var recommended = IslandGeneticAlgorithm.For(problem, creator, crossover, mutator,
            selector: selector, evaluator: evaluator, refiner: refiner, terminator: terminator, interceptor: interceptor,
            numberOfIslands: 4, islandSize: 10, migrationInterval: 5, migrants: 0.2, topology: MigrationTopology.FullyConnected,
            emigrantSelector: emigrantSelector, immigrantReplacer: immigrantReplacer,
            maximumGenerations: 20, mutationRate: 0.3, elites: 2, reevaluation: reevaluation);
        var fromSearchSpace = IslandGeneticAlgorithm.For(problem.SearchSpace, creator, crossover, mutator,
            selector: selector, evaluator: evaluator, refiner: refiner, terminator: terminator, interceptor: interceptor,
            numberOfIslands: 4, islandSize: 10, migrationInterval: 5, migrants: 0.2, topology: MigrationTopology.FullyConnected,
            emigrantSelector: emigrantSelector, immigrantReplacer: immigrantReplacer,
            maximumGenerations: 20, mutationRate: 0.3, elites: 2, reevaluation: reevaluation);
        var created = IslandGeneticAlgorithm.Create(creator, crossover, mutator,
            selector: selector, evaluator: evaluator, refiner: refiner, terminator: terminator, interceptor: interceptor,
            numberOfIslands: 4, islandSize: 10, migrationInterval: 5, migrants: 0.2, topology: MigrationTopology.FullyConnected,
            emigrantSelector: emigrantSelector, immigrantReplacer: immigrantReplacer,
            maximumGenerations: 20, mutationRate: 0.3, elites: 2, reevaluation: reevaluation);
        var constructed = new IslandGeneticAlgorithm<Permutation>
        {
            Creator = creator,
            Crossover = crossover,
            Mutator = mutator,
            Selector = selector,
            Evaluator = evaluator,
            Refiner = refiner,
            Terminator = terminator,
            Interceptor = interceptor,
            NumberOfIslands = 4,
            IslandSize = 10,
            MigrationInterval = 5,
            Migrants = 0.2,
            Topology = MigrationTopology.FullyConnected,
            EmigrantSelector = emigrantSelector,
            ImmigrantReplacer = immigrantReplacer,
            MaximumGenerations = 20,
            MutationRate = 0.3,
            Elites = 2,
            Reevaluation = reevaluation
        };

        recommended.ShouldBe(constructed);
        fromSearchSpace.ShouldBe(constructed);
        created.ShouldBe(constructed);
    }

    [Fact]
    public async Task EverySettingOfTheMigration_CanBeChosen()
    {
        var problem = new TravelingSalesmanProblem();
        var algorithm = IslandGeneticAlgorithm.For(problem,
            numberOfIslands: 4,
            islandSize: 10,
            migrationInterval: 5,
            migrants: 0.2,
            topology: MigrationTopology.FullyConnected,
            emigrantSelector: new TournamentSelector<Permutation>(tournamentSize: 3),
            immigrantReplacer: new ElitismReplacer<Permutation>(elites: 4),
            maximumGenerations: 20);

        var state = await algorithm.RunToCompletionAsync(problem, RandomNumberGenerator.Create(seed: 42), cancellationToken: TestContext.Current.CancellationToken);

        state.Islands.Count.ShouldBe(4);
        state.Islands.ShouldAllBe(island => island.EvaluatedCandidates.Count == 10);
        state.Population.Candidates.ShouldAllBe(candidate => problem.SearchSpace.Contains(candidate));
    }

    // Global observation: the state gives the candidates of all islands as one population. Local observation: a trace reads
    // the islands of the state.
    [Fact]
    public async Task ATraceFollowsTheWholeSearchAndEachIsland()
    {
        var problem = new TravelingSalesmanProblem();
        var algorithm = IslandGeneticAlgorithm.For(problem, numberOfIslands: 3, islandSize: 10, migrationInterval: 5, maximumGenerations: 20,
            terminator: StagnationTerminator.For(problem, stagnationThreshold: 50));

        var quality = algorithm.Iterations.TracePopulationQuality();
        var bestOfEachIsland = algorithm.Iterations.Trace(observation => observation.State.Islands
            .Select(island => island.EvaluatedCandidates.BestMedianWorst(observation.Problem.Objective).Best.ObjectiveVector[0])
            .ToValueArray());

        var run = algorithm.CreateRun(problem, RandomNumberGenerator.Create(seed: 42), [quality, bestOfEachIsland], cancellationToken: TestContext.Current.CancellationToken);
        await run.CompleteAsync();

        var best = run.Result(quality).Snapshot();
        var islands = run.Result(bestOfEachIsland).Snapshot();
        islands.Count.ShouldBe(20);
        islands.Select(entry => entry.Value.Min()).ShouldBe(best.Select(entry => entry.Value.Best[0]));
    }

    // The migration operators are ordinary operators, so their observations show who moved where.
    [Fact]
    public async Task ObservingTheReplacer_ShowsTheImmigrantsOfEachMigration()
    {
        var problem = new TravelingSalesmanProblem();
        var algorithm = IslandGeneticAlgorithm.For(problem, numberOfIslands: 3, islandSize: 10, migrationInterval: 5, migrants: 2, maximumGenerations: 11);
        var accepted = algorithm.ImmigrantReplacer.Invocations.Trace(observation =>
            observation.OffspringPopulation.Count(immigrant => observation.Replaced.Any(member => ReferenceEquals(member, immigrant))));

        var run = algorithm.CreateRun(problem, RandomNumberGenerator.Create(seed: 42), [accepted], cancellationToken: TestContext.Current.CancellationToken);
        await run.CompleteAsync();

        // Three islands in generations 5 and 10.
        var trace = run.Result(accepted).Snapshot();
        trace.Count.ShouldBe(6);
        trace.ShouldContain(entry => entry.Value > 0);
    }

    [Fact]
    public async Task ATopologyOfYourOwn_IsARecord()
    {
        var problem = new TravelingSalesmanProblem();
        var algorithm = IslandGeneticAlgorithm.For(problem, numberOfIslands: 4, islandSize: 10, migrationInterval: 5, topology: new StarTopology(), maximumGenerations: 20);

        var state = await algorithm.RunToCompletionAsync(problem, RandomNumberGenerator.Create(seed: 42), cancellationToken: TestContext.Current.CancellationToken);

        state.Islands.Count.ShouldBe(4);
    }

    // The first island exchanges candidates with every other island, and the others only with the first.
    private sealed record StarTopology : MigrationTopology
    {
        public override IReadOnlyList<int> GetSources(int island, int numberOfIslands)
        {
            return island == 0 ? [.. Enumerable.Range(1, numberOfIslands - 1)] : [0];
        }
    }
}
