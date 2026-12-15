using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Inspection;
using HEAL.HeuristicLib.Problems.TestFunctions;
using HEAL.HeuristicLib.Tests.TestSupport;

namespace HEAL.HeuristicLib.Tests.Algorithms.Evolutionary;

public class NSGA2Tests
{
    [Fact]
    public void ReevaluationSuppliesTheSameRefreshedParentsToSelectionAndReplacement()
    {
        var problem = new MultiObjectiveTestFunctionProblem(new Zdt1(dimension: 3));
        var algorithm = AlgorithmTrial.Nsga2(problem.SearchSpace) with { MaximumGenerations = 2, Reevaluation = Trigger.EveryIteration() };
        var calls = new Counter();
        var selectedFrom = new List<EvaluatedCandidate<RealVector>>();
        var replacedFrom = new List<EvaluatedCandidate<RealVector>>();
        var run = algorithm.CreateRun(problem, RandomNumberGenerator.Create(42),
            [algorithm.Evaluator.Invocations.Counting(calls),
             algorithm.Selector.Invocations.Observing(call => selectedFrom.AddRange(call.Population)),
             algorithm.Replacer.Invocations.Observing(call => replacedFrom.AddRange(call.PreviousPopulation))], cancellationToken: TestContext.Current.CancellationToken);

        var states = run.Stream().ToList();

        run.Result(calls).CurrentCount.ShouldBe(3);
        selectedFrom.Count.ShouldBe(algorithm.PopulationSize);
        replacedFrom.Count.ShouldBe(selectedFrom.Count);
        for (var i = 0; i < selectedFrom.Count; i++)
        {
            selectedFrom[i].ShouldNotBeSameAs(states[0].Population.EvaluatedCandidates[i]);
            replacedFrom[i].ShouldBeSameAs(selectedFrom[i]);
        }
    }

    // A nonpositive limit produces no generations. A positive limit includes the initial population.
    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(3, 3)]
    public void RunStreaming_StopsAtTheGenerationLimit(int limit, int expectedGenerations)
    {
        var problem = new MultiObjectiveTestFunctionProblem(new Zdt1(dimension: 3));
        var algorithm = AlgorithmTrial.Nsga2(problem.SearchSpace) with { MaximumGenerations = limit };
        var calls = new Counter();
        var run = algorithm.CreateRun(problem, RandomNumberGenerator.Create(42), [algorithm.Evaluator.Invocations.Counting(calls)], cancellationToken: TestContext.Current.CancellationToken);
        IEnumerable<PopulationState<RealVector>> states = run.Stream();

        var generations = states.Take(expectedGenerations + 1).ToArray();

        generations.Length.ShouldBe(expectedGenerations);
        run.Result(calls).CurrentCount.ShouldBe(expectedGenerations);
        generations.SelectMany(state => state.Population.EvaluatedCandidates)
            .ShouldAllBe(candidate => candidate.ObjectiveVector.Count == 2);
    }

    // populationSize: rejected for size <= 0; built for size >= 1.
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    public void CreateExecutor_RequiresAPositivePopulationSize(int populationSize, bool builds)
    {
        var algorithm = AlgorithmTrial.Nsga2(ExecutorConstruction.RealVectorSpace) with { PopulationSize = populationSize };

        ExecutorConstruction.ShouldBuildOnlyWhen(builds,
            () => ExecutorConstruction.BuildAlgorithm<PopulationState<RealVector>>(algorithm, MultiObjective.Minimize(2)),
            nameof(NSGA2<>.PopulationSize));
    }
}
