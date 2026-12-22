using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Operators.Terminators;

public class TargetTerminatorTests
{
    // best: worse than the target 5, equal to it and better than it, for each direction. The other candidate always
    // misses the target.
    [Theory]
    [InlineData(ObjectiveDirection.Minimize, 6, 9, false)]
    [InlineData(ObjectiveDirection.Minimize, 5, 9, true)]
    [InlineData(ObjectiveDirection.Minimize, 4, 9, true)]
    [InlineData(ObjectiveDirection.Maximize, 4, 1, false)]
    [InlineData(ObjectiveDirection.Maximize, 5, 1, true)]
    [InlineData(ObjectiveDirection.Maximize, 6, 1, true)]
    public void TerminatesOnceACandidateIsAtLeastAsGoodAsTheTarget(ObjectiveDirection direction, int best, int other, bool expected)
    {
        var problem = FuncProblem.Create(static (int candidate) => candidate, DummySearchSpace<int>.Instance, SingleObjective.Create(direction));
        var state = Population.From(new[] { other, best }.Select(value => EvaluatedCandidate.From(value, new ObjectiveVector(value)))).ToPopulationState();

        TargetTerminator.IsTerminalState(state, problem, new ObjectiveVector(5)).ShouldBe(expected);
    }
}
