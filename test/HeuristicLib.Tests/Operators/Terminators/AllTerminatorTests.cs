using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Operators.Terminators;

public sealed class AllTerminatorTests
{
    // Every state scores the same, so stagnation is reached at state 4 and the iteration limit at state 6.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EveryChildCountsEveryState_InEitherOrder(bool stagnationFirst)
    {
        var problem = FuncProblem.Create(static (int candidate) => candidate, DummySearchSpace<int>.Instance, SingleObjective.Minimize);
        var iterations = AfterIterationsTerminator.For(problem, 6);
        var stagnation = StagnationTerminator.For(problem, stagnationThreshold: 3);
        var terminator = stagnationFirst ? stagnation.And(iterations) : iterations.And(stagnation);
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken)
            .Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>, PopulationState<int>>(terminator, problem);
        var state = Population.From([EvaluatedCandidate.From(0, new ObjectiveVector(1.0))]).ToPopulationState();

        Enumerable.Range(1, 20).First(_ => executor.IsTerminalState(state, RandomNumberGenerator.Create(0))).ShouldBe(6);
    }
}
