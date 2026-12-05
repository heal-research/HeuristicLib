using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Inspection;
using HEAL.HeuristicLib.Problems.TestFunctions;

namespace HEAL.HeuristicLib.Tests.Algorithms.Evolutionary;

public class NSGA2Tests
{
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
        var run = algorithm.CreateRun(problem, RandomNumberGenerator.Create(42), [algorithm.Evaluator.Invocations.Counting(calls)]);
        IEnumerable<PopulationState<RealVector>> states = run.Stream(cancellationToken: TestContext.Current.CancellationToken);

        var generations = states.Take(expectedGenerations + 1).ToArray();

        generations.Length.ShouldBe(expectedGenerations);
        run.Result(calls).CurrentCount.ShouldBe(expectedGenerations);
        generations.SelectMany(state => state.Population.EvaluatedCandidates)
            .ShouldAllBe(candidate => candidate.ObjectiveVector.Count == 2);
    }
}
