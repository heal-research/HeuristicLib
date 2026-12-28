using HEAL.HeuristicLib.Composition;
using HEAL.HeuristicLib.LocalSearch;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;
using HEAL.HeuristicLib.TravelingSalesman;
using UniformDistributedCreator = HEAL.HeuristicLib.RealVectors.UniformDistributedCreator;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.Composition.Algorithms;

public class CompositionSpecs
{
    [Fact]
    public async Task PipelineAlgorithm_CompositionExample_RunsTwoStages()
    {
        var problem = CreateRastriginProblem(dimension: 4);

        var firstStage = CreateSimpleHillClimber(problem, batchSize: 4, maxNeighbors: 8).TerminatedAfterIterations(2);
        var secondStage = CreateSimpleHillClimber(problem, batchSize: 6, maxNeighbors: 10).TerminatedAfterIterations(3);
        var pipeline = firstStage.Then(secondStage);

        var finalState = await pipeline.RunToCompletionAsync(
          problem,
          RandomNumberGenerator.Create(111),
          cancellationToken: TestContext.Current.CancellationToken);

        problem.SearchSpace.Contains(finalState.EvaluatedCandidate.Candidate).ShouldBeTrue();
    }

    [Fact]
    public async Task CycleAlgorithm_CompositionExample_RunsFiniteCycles()
    {
        var problem = CreateRastriginProblem(dimension: 4);

        var firstStage = CreateSimpleHillClimber(problem, batchSize: 4, maxNeighbors: 8).TerminatedAfterIterations(2);
        var secondStage = CreateSimpleHillClimber(problem, batchSize: 6, maxNeighbors: 10).TerminatedAfterIterations(2);
        var cycle = firstStage.CycleWith(secondStage, maximumCycles: 2);

        var finalState = await cycle.RunToCompletionAsync(
          problem,
          RandomNumberGenerator.Create(222),
          cancellationToken: TestContext.Current.CancellationToken);

        problem.SearchSpace.Contains(finalState.EvaluatedCandidate.Candidate).ShouldBeTrue();
    }

    // Random search as the first stage gives the hill climber a better start than a single random candidate.
    [Fact]
    public void RandomSearch_CanSupplyTheStartOfAHillClimber()
    {
        var problem = new TravelingSalesmanProblem();
        var search = RandomSearch.For(problem, maximumCandidates: 200, batchSize: 50);

        var states = search.Then(HillClimber.For(problem)).RunStreaming(
            problem,
            RandomNumberGenerator.Create(333),
            cancellationToken: TestContext.Current.CancellationToken).ToList();

        states.Count.ShouldBeGreaterThan(4, "The hill climber improves the best of the four random batches.");
        states.Select(state => state.EvaluatedCandidate.ObjectiveVector[0]).ShouldBeInOrder(SortDirection.Descending);
    }

    private static TestFunctionProblem CreateRastriginProblem(int dimension)
    {
        return new TestFunctionProblem(new RastriginFunction(dimension));
    }

    private static HillClimber<RealVector> CreateSimpleHillClimber(
      TestFunctionProblem problem,
      int batchSize,
      int maxNeighbors)
    {
        return new HillClimber<RealVector>
        {
            Creator = new UniformDistributedCreator(problem.SearchSpace),
            Mutator = new GaussianMutator(positions: 0.2, mutationStrength: 0.15),
            Direction = LocalSearchDirection.FirstImprovement,
            BatchSize = batchSize,
            MaxNeighbors = maxNeighbors
        };
    }
}
