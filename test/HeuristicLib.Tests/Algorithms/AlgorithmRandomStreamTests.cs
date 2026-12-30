using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Algorithms;

/// <summary>No two operator calls of a run share a random stream.</summary>
public sealed class AlgorithmRandomStreamTests
{
    private readonly StreamRecorder recorder = new();

    [Fact]
    public void GeneticAlgorithm_GivesEveryOperatorCallItsOwnStream()
    {
        var algorithm = new GeneticAlgorithm<RealVector>
        {
            Creator = recorder.Record(new UniformDistributedCreator()),
            Selector = recorder.Record(new RandomSelector<RealVector>()),
            Crossover = recorder.Record(new SinglePointCrossover()),
            Mutator = recorder.Record(new GaussianMutator(1.0, 0.1)),
            Refiner = recorder.Record(NoChangeRefiner<RealVector>.Instance),
            Evaluator = recorder.Record(new ProblemEvaluator<RealVector>()),
            Terminator = recorder.Record(new NeverTerminator<RealVector>()),
            Interceptor = recorder.Record(new IdentityInterceptor<RealVector, PopulationState<RealVector>>()),
            PopulationSize = 4,
            MutationRate = 1,
            MaximumGenerations = 3
        };

        Run(algorithm, new TestFunctionProblem(new SphereFunction(3)));

        // Initialization: create, refine, evaluate. Each of the two generations: select, cross, mutate, refine, evaluate.
        // Each of the three iterations: intercept, terminate.
        recorder.ShouldHaveSeparateStreams(expectedCalls: 3 + (2 * 5) + (3 * 2));
    }

    // Comparing before mutation adds a second refinement and evaluation to every batch.
    [Theory]
    [InlineData(false, 5)]
    [InlineData(true, 7)]
    public void OffspringSelectionGeneticAlgorithm_GivesEveryOperatorCallOfEveryBatchItsOwnStream(bool compareBeforeMutation, int callsPerBatch)
    {
        var algorithm = new OffspringSelectionGeneticAlgorithm<RealVector>
        {
            Creator = recorder.Record(new UniformDistributedCreator()),
            Selector = recorder.Record(new RandomSelector<RealVector>()),
            Crossover = recorder.Record(new SinglePointCrossover()),
            Mutator = recorder.Record(new GaussianMutator(1.0, 0.1)),
            Refiner = recorder.Record(NoChangeRefiner<RealVector>.Instance),
            Evaluator = recorder.Record(new ProblemEvaluator<RealVector>()),
            Terminator = recorder.Record(new NeverTerminator<RealVector>()),
            Interceptor = recorder.Record(new IdentityInterceptor<RealVector, OffspringSelectionState<RealVector>>()),
            PopulationSize = 4,
            OffspringBatchSize = 2,
            SuccessRatio = 0,
            MutationRate = 1,
            MaximumGenerations = 3,
            CompareBeforeMutation = compareBeforeMutation
        };

        Run(algorithm, new TestFunctionProblem(new SphereFunction(3)));

        // Initialization: create, refine, evaluate. Each of the two generations fills the population with two batches:
        // select, cross, mutate, refine, evaluate. Each of the three iterations: intercept, terminate.
        recorder.ShouldHaveSeparateStreams(expectedCalls: 3 + (2 * 2 * callsPerBatch) + (3 * 2));
    }

    [Fact]
    public void AlpsGeneticAlgorithm_GivesEveryOperatorCallItsOwnStream()
    {
        var algorithm = new AlpsGeneticAlgorithm<RealVector>
        {
            Creator = recorder.Record(new UniformDistributedCreator()),
            Selector = recorder.Record(new RandomSelector<AgedCandidate<RealVector>>()),
            Crossover = recorder.Record(new SinglePointCrossover()),
            Mutator = recorder.Record(new GaussianMutator(1.0, 0.1)),
            Refiner = recorder.Record(NoChangeRefiner<RealVector>.Instance),
            Evaluator = recorder.Record(new ProblemEvaluator<RealVector>()),
            Interceptor = recorder.Record(new IdentityInterceptor<RealVector, AlpsState<RealVector>>()),
            LayerSize = 4,
            AgeGap = 1,
            MutationRate = 1,
            MaximumGenerations = 3
        };

        Run(algorithm, new TestFunctionProblem(new SphereFunction(3)));

        // Every generation reseeds the bottom layer and opens a layer. Reseeding calls create, refine and evaluate, and each
        // other layer calls select, cross, mutate, refine and evaluate. Each of the three iterations: intercept.
        recorder.ShouldHaveSeparateStreams(expectedCalls: 3 + (3 + 5) + (3 + 5 + 5) + 3);
    }

    [Fact]
    public void IslandGeneticAlgorithm_GivesEveryOperatorCallItsOwnStream()
    {
        var algorithm = new IslandGeneticAlgorithm<RealVector>
        {
            Creator = recorder.Record(new UniformDistributedCreator()),
            Selector = recorder.Record(new RandomSelector<RealVector>()),
            Crossover = recorder.Record(new SinglePointCrossover()),
            Mutator = recorder.Record(new GaussianMutator(1.0, 0.1)),
            Refiner = recorder.Record(NoChangeRefiner<RealVector>.Instance),
            Evaluator = recorder.Record(new ProblemEvaluator<RealVector>()),
            Reevaluation = Trigger.EveryIteration(),
            EmigrantSelector = recorder.Record(new RandomSelector<RealVector>()),
            ImmigrantReplacer = recorder.Record(new PlusSelectionReplacer<RealVector>()),
            Terminator = recorder.Record(new NeverTerminator<RealVector>()),
            Interceptor = recorder.Record(new IdentityInterceptor<RealVector, IslandState<RealVector>>()),
            NumberOfIslands = 3,
            IslandSize = 4,
            MigrationInterval = 1,
            MutationRate = 1,
            MaximumGenerations = 3
        };

        Run(algorithm, new TestFunctionProblem(new SphereFunction(3)));

        // Initialization of each island: create, refine, evaluate. Each of the two generations, on each island: reevaluate,
        // select, cross, mutate, refine, evaluate, select emigrants, replace. Each of the three iterations: intercept, terminate.
        recorder.ShouldHaveSeparateStreams(expectedCalls: (3 * 3) + (2 * 3 * 8) + (3 * 2));
    }

    [Fact]
    public void Nsga2_GivesEveryOperatorCallItsOwnStream()
    {
        var algorithm = new NSGA2<RealVector>
        {
            Creator = recorder.Record(new UniformDistributedCreator()),
            Selector = recorder.Record(new RandomSelector<RealVector>()),
            Crossover = recorder.Record(new SinglePointCrossover()),
            Mutator = recorder.Record(new GaussianMutator(1.0, 0.1)),
            Refiner = recorder.Record(NoChangeRefiner<RealVector>.Instance),
            Evaluator = recorder.Record(new ProblemEvaluator<RealVector>()),
            Replacer = recorder.Record(new ParetoCrowdingReplacer<RealVector>(dominateOnEqualities: true)),
            Interceptor = recorder.Record(new IdentityInterceptor<RealVector, PopulationState<RealVector>>()),
            PopulationSize = 4,
            MutationRate = 1,
            MaximumGenerations = 3
        };

        Run(algorithm, new MultiObjectiveTestFunctionProblem(new Zdt1(3)));

        // Initialization: create, refine, evaluate. Each of the two generations: select, cross, mutate, refine, evaluate,
        // replace. Each of the three iterations: intercept.
        recorder.ShouldHaveSeparateStreams(expectedCalls: 3 + (2 * 6) + 3);
    }

    [Fact]
    public void EvolutionStrategy_GivesEveryOperatorCallItsOwnStream()
    {
        var algorithm = new EvolutionStrategy<RealVector>
        {
            Creator = recorder.Record(new UniformDistributedCreator()),
            Selector = recorder.Record(new RandomSelector<RealVector>()),
            Crossover = recorder.Record(new SinglePointCrossover()),
            Mutator = recorder.Record(new GaussianMutator(1.0, 0.1)),
            Refiner = recorder.Record(NoChangeRefiner<RealVector>.Instance),
            Evaluator = recorder.Record(new ProblemEvaluator<RealVector>()),
            Interceptor = recorder.Record(new IdentityInterceptor<RealVector, PopulationState<RealVector>>()),
            PopulationSize = 4,
            NumberOfOffspring = 4,
            MaximumGenerations = 3
        };

        Run(algorithm, new TestFunctionProblem(new SphereFunction(3)));

        // Initialization: create, refine, evaluate. Each of the two generations: select, cross, mutate, refine, evaluate.
        // Each of the three iterations: intercept.
        recorder.ShouldHaveSeparateStreams(expectedCalls: 3 + (2 * 5) + 3);
    }

    [Fact]
    public void CMAEvolutionStrategy_GivesEveryOperatorCallItsOwnStream()
    {
        var algorithm = new CMAEvolutionStrategy
        {
            Creator = recorder.Record(new UniformDistributedCreator()),
            Evaluator = recorder.Record(new ProblemEvaluator<RealVector>()),
            Interceptor = recorder.Record(new IdentityInterceptor<RealVector, CMAEvolutionStrategyState>()),
            MaximumGenerations = 3
        };

        Run(algorithm, new TestFunctionProblem(new SphereFunction(3)));

        // Initialization: create. Each of the three generations: evaluate, intercept.
        recorder.ShouldHaveSeparateStreams(expectedCalls: 1 + (3 * 2));
    }

    [Fact]
    public void ParticleSwarmOptimization_GivesEveryOperatorCallItsOwnStream()
    {
        var algorithm = new ParticleSwarmOptimization
        {
            Creator = recorder.Record(new UniformDistributedCreator()),
            Evaluator = recorder.Record(new ProblemEvaluator<RealVector>()),
            Reevaluation = Trigger.EveryIteration(),
            Interceptor = recorder.Record(new IdentityInterceptor<RealVector, ParticleSwarmState>()),
            MaximumIterations = 3
        };

        Run(algorithm, new TestFunctionProblem(new SphereFunction(3)));

        // Initialization: create, evaluate. Each of the two moves: evaluate twice. Each of the three iterations: intercept.
        recorder.ShouldHaveSeparateStreams(expectedCalls: 2 + (2 * 2) + 3);
    }

    [Fact]
    public void HillClimber_GivesEveryOperatorCallOfEveryBatchItsOwnStream()
    {
        var algorithm = new HillClimber<RealVector>
        {
            Creator = recorder.Record(new UniformDistributedCreator()),
            Neighborhood = recorder.Record(new NoChangeMutator<RealVector>()).Sampled(6),
            Refiner = recorder.Record(NoChangeRefiner<RealVector>.Instance),
            Evaluator = recorder.Record(new ProblemEvaluator<RealVector>()),
            BatchSize = 2
        };

        Run(algorithm, new TestFunctionProblem(new SphereFunction(3)));

        // Initialization: create, refine, evaluate. The only step finds no improvement in three batches: mutate, refine,
        // ask for scores, evaluate.
        recorder.ShouldHaveSeparateStreams(expectedCalls: 3 + (3 * 4));
    }

    [Fact]
    public void HillClimberOverAListOfNeighbors_GivesTheExplorationAndEveryBatchTheirOwnStreams()
    {
        var algorithm = new HillClimber<RealVector>
        {
            Creator = recorder.Record(new UniformDistributedCreator()),
            Neighborhood = new RecordingNeighborhood(recorder, Count: 6),
            Evaluator = recorder.Record(new ProblemEvaluator<RealVector>()),
            BatchSize = 2
        };

        Run(algorithm, new TestFunctionProblem(new SphereFunction(3)));

        // Initialization: create, evaluate. The step: explore, and for each of the three batches ask for scores and evaluate.
        recorder.ShouldHaveSeparateStreams(expectedCalls: 2 + 1 + (3 * 2));
    }

    [Fact]
    public void RandomSearch_GivesEveryOperatorCallOfEveryBatchItsOwnStream()
    {
        var algorithm = new RandomSearch<RealVector>
        {
            Creator = recorder.Record(new UniformDistributedCreator()),
            Refiner = recorder.Record(NoChangeRefiner<RealVector>.Instance),
            Evaluator = recorder.Record(new ProblemEvaluator<RealVector>()),
            Interceptor = recorder.Record(new IdentityInterceptor<RealVector, SingleSolutionState<RealVector>>()),
            MaximumCandidates = 6,
            BatchSize = 2
        };

        Run(algorithm, new TestFunctionProblem(new SphereFunction(3)));

        // Each of the three batches: create, refine, evaluate, intercept.
        recorder.ShouldHaveSeparateStreams(expectedCalls: 3 * 4);
    }

    [Fact]
    public void TerminatedBy_GivesTheTerminatorItsOwnStream()
    {
        var algorithm = new GeneticAlgorithm<RealVector>
        {
            Creator = recorder.Record(new UniformDistributedCreator()),
            Crossover = new SinglePointCrossover(),
            Mutator = new GaussianMutator(1.0, 0.1),
            PopulationSize = 4,
            MaximumGenerations = 1
        };

        Run(algorithm.TerminatedBy(recorder.Record(new NeverTerminator<RealVector>())), new TestFunctionProblem(new SphereFunction(3)));

        recorder.ShouldHaveSeparateStreams(expectedCalls: 2);
    }

    private static void Run<TState>(IAlgorithm<RealVector, TState> algorithm, TestFunctionProblem problem) where TState : class, ISearchState =>
        algorithm.RunToCompletion(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);

    private static void Run<TState>(IAlgorithm<RealVector, TState> algorithm, MultiObjectiveTestFunctionProblem problem) where TState : class, ISearchState =>
        algorithm.RunToCompletion(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);

    // Leads to a neighbor that the sphere function scores like the candidate itself.
    private readonly record struct NegationMove : IMove<RealVector>
    {
        public RealVector Apply(RealVector candidate) => new(candidate.Select(static element => -element));
    }

    // A wrapper gets the same stream for every batch of an exploration, so this one records the exploration itself.
    private sealed record RecordingNeighborhood(StreamRecorder Recorder, int Count) : Neighborhood<RealVector>
    {
        protected override IExplorationExecutor<RealVector> CreateExecutor<TRunSearchState>(
            ResolutionScope<RealVector, ISearchSpace<RealVector>, IProblem<RealVector, ISearchSpace<RealVector>>, TRunSearchState> scope)
        {
            return new Executor(this);
        }

        private sealed class Executor(RecordingNeighborhood neighborhood) : ExplorationExecutor<RealVector>
        {
            public override IEnumerable<Neighbors<RealVector>> Explore(RealVector current, int batchSize, IRandomNumberGenerator random)
            {
                neighborhood.Recorder.Record(random);
                return Enumerable.Repeat(default(NegationMove), neighborhood.Count)
                    .Chunk(batchSize)
                    .Select(moves => Neighbors.FromMoves(current, moves));
            }
        }
    }
}
