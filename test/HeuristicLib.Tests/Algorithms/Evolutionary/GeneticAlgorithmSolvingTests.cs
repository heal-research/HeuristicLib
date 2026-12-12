using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Operators.Terminators;
using HEAL.HeuristicLib.Problems.TestFunctions;
using SinglePointCrossover = HEAL.HeuristicLib.Encodings.RealVectors.SinglePointCrossover;
using UniformDistributedCreator = HEAL.HeuristicLib.Encodings.RealVectors.UniformDistributedCreator;

namespace HEAL.HeuristicLib.Tests.Algorithms.Evolutionary;

public class GeneticAlgorithmSolvingTests
{
    [Fact]
    public void RunToCompletion_ReturnsPopulationWithinProblemSearchSpace()
    {
        var problem = CreateProblem();
        var algorithm = CreateAlgorithm(problem);

        var result = algorithm.RunToCompletion(
          problem,
          RandomNumberGenerator.Create(42),
          cancellationToken: TestContext.Current.CancellationToken);

        result.Population.EvaluatedCandidates.Count.ShouldBe(5);
        result.Population.EvaluatedCandidates.All(solution => problem.SearchSpace.Contains(solution.Candidate)).ShouldBeTrue();
    }

    [Fact]
    public void RunStreaming_WithMaximumGenerationsAndInitialState_CountsOnlyNewlyProducedStates()
    {
        var problem = CreateProblem();
        var initialState = (CreateUnwrappedAlgorithm(problem) with
        {
            MaximumGenerations = 1
        }).RunStreaming(
          problem,
          RandomNumberGenerator.Create(42),
          cancellationToken: TestContext.Current.CancellationToken).Single();
        var algorithm = CreateUnwrappedAlgorithm(problem) with
        {
            MaximumGenerations = 2
        };

        var results = algorithm.RunStreaming(
          problem,
          RandomNumberGenerator.Create(43),
          initialState,
          TestContext.Current.CancellationToken).ToList();

        results.Count.ShouldBe(2);
        results.All(result => result.Population.EvaluatedCandidates.Count == 5).ShouldBeTrue();
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(3, 3)]
    public void RunStreaming_RespectsTheGenerationLimit(int maximumGenerations, int expectedStates)
    {
        var problem = CreateProblem();
        var algorithm = CreateUnwrappedAlgorithm(problem) with { MaximumGenerations = maximumGenerations };

        IEnumerable<PopulationState<RealVector>> stream = algorithm.RunStreaming(
            problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);

        var states = stream.Take(expectedStates + 1).ToArray();

        states.Length.ShouldBe(expectedStates);
        foreach (var state in states)
        {
            state.Population.EvaluatedCandidates.Count.ShouldBe(5);
            state.Population.EvaluatedCandidates.ShouldAllBe(solution => problem.SearchSpace.Contains(solution.Candidate));
        }
    }

    [Fact]
    public void RunStreaming_WithInternalTerminatorAndInitialState_DoesNotCheckSuppliedInitialState()
    {
        var problem = CreateProblem();
        var initialState = (CreateUnwrappedAlgorithm(problem) with
        {
            MaximumGenerations = 1
        }).RunStreaming(
          problem,
          RandomNumberGenerator.Create(42),
          cancellationToken: TestContext.Current.CancellationToken).Single();
        var checkedStates = new List<PopulationState<RealVector>>();
        var terminator = new RecordingPopulationTerminator(checkedStates.Add, () => checkedStates.Count >= 1);
        var algorithm = CreateUnwrappedAlgorithm(problem) with
        {
            Terminator = terminator
        };

        var results = algorithm.RunStreaming(
          problem,
          RandomNumberGenerator.Create(43),
          initialState,
          TestContext.Current.CancellationToken).ToList();

        results.Count.ShouldBe(1);
        checkedStates.Count.ShouldBe(1);
        ReferenceEquals(checkedStates.Single(), initialState).ShouldBeFalse();
        checkedStates.Single().ShouldBe(results.Single());
    }

    [Theory]
    [InlineData(null, 2, 2)]
    [InlineData(10, 2, 2)]
    [InlineData(2, 3, 2)]
    public void RunStreaming_YieldsEveryStateCheckedByTheTerminatorUntilEitherLimitStopsIt(
        int? maximumGenerations, int stopAfter, int expectedStates)
    {
        var problem = CreateProblem();
        var checkedStates = new List<PopulationState<RealVector>>();
        var terminator = new RecordingPopulationTerminator(checkedStates.Add, () => checkedStates.Count >= stopAfter);
        var algorithm = CreateUnwrappedAlgorithm(problem) with { MaximumGenerations = maximumGenerations, Terminator = terminator };

        IEnumerable<PopulationState<RealVector>> stream = algorithm.RunStreaming(
            problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);

        var states = stream.Take(expectedStates + 1).ToArray();

        states.Length.ShouldBe(expectedStates);
        checkedStates.ShouldBe(states);
    }

    [Fact]
    public void RunToCompletion_ReturnsSameFinalStateAsRunStreamingLastState()
    {
        var problem = CreateProblem();
        var algorithm = CreateAlgorithm(problem);

        var result = algorithm.RunToCompletion(
          problem,
          RandomNumberGenerator.Create(42),
          cancellationToken: TestContext.Current.CancellationToken);
        var streamingResult = algorithm.RunStreaming(
          problem,
          RandomNumberGenerator.Create(42),
          cancellationToken: TestContext.Current.CancellationToken).Last();

        result.Population.Candidates.ShouldBe(streamingResult.Population.Candidates);
        result.Population.EvaluatedCandidates.Select(solution => solution.ObjectiveVector)
            .ShouldBe(streamingResult.Population.EvaluatedCandidates.Select(solution => solution.ObjectiveVector));
    }

    private static TestFunctionProblem CreateProblem()
    {
        return new TestFunctionProblem(new SphereFunction(dimension: 3));
    }

    private static GeneticAlgorithm<RealVector> CreateAlgorithm(
      TestFunctionProblem problem)
    {
        return CreateUnwrappedAlgorithm(problem) with
        {
            MaximumGenerations = 5
        };
    }

    private static GeneticAlgorithm<RealVector> CreateUnwrappedAlgorithm(
      TestFunctionProblem problem)
    {
        return new GeneticAlgorithm<RealVector>
        {
            PopulationSize = 5,
            Creator = new UniformDistributedCreator(problem.SearchSpace),
            Crossover = new SinglePointCrossover(),
            Mutator = new GaussianMutator(0.1, 0.1),
            MutationRate = 0.5,
            Selector = RandomSelector.For(problem),
            Elites = 0
        };
    }

    private sealed record RecordingPopulationTerminator(Action<PopulationState<RealVector>> RecordState, Func<bool> ShouldStop)
        : StatelessTerminator<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem, PopulationState<RealVector>>
    {
        public override bool IsTerminalState(
            PopulationState<RealVector> state,
            IRandomNumberGenerator random,
            BoundedRealVectorSearchSpace searchSpace,
            TestFunctionProblem problem)
        {
            RecordState(state);
            return ShouldStop();
        }
    }
}
