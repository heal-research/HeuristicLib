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

    // The first objective is minimized and the second maximized. Target (5, 5).
    [Theory]
    [InlineData("equal in both", 5, 5, true)]
    [InlineData("better in one, equal in the other", 4, 5, true)]
    [InlineData("better in both", 4, 6, true)]
    [InlineData("better in one, worse in the other", 4, 4, false)]
    [InlineData("equal in one, worse in the other", 5, 4, false)]
    [InlineData("worse in both", 6, 4, false)]
    public void WithSeveralObjectives_ACandidateMustReachTheTargetInAllOfThem(string relation, double minimized, double maximized, bool expected)
    {
        IsTerminalState(new ObjectiveVector(5, 5), new ObjectiveVector(minimized, maximized)).ShouldBe(expected, relation);
    }

    [Fact]
    public void WithSeveralObjectives_CandidatesDoNotReachTheTargetTogether()
    {
        IsTerminalState(new ObjectiveVector(5, 5), new ObjectiveVector(5, 4), new ObjectiveVector(6, 5)).ShouldBeFalse();
    }

    // second: every number reaches the worst value of a maximized objective, and NaN is worse than that value.
    [Theory]
    [InlineData(5, double.MinValue, true)]
    [InlineData(5, double.NegativeInfinity, true)]
    [InlineData(5, double.NaN, false)]
    [InlineData(6, double.PositiveInfinity, false)]
    public void TheWorstValueInTheTargetLeavesAnObjectiveOut(double first, double second, bool expected)
    {
        IsTerminalState(new ObjectiveVector(5, double.NegativeInfinity), new ObjectiveVector(first, second)).ShouldBe(expected);
    }

    // The composition that the operator reference shows for stopping when any objective reaches its value.
    [Theory]
    [InlineData(5, 4, true)]
    [InlineData(6, 5, true)]
    [InlineData(6, 4, false)]
    public void OneTerminatorPerObjectiveStopsWhenAnyObjectiveReachesItsValue(double minimized, double maximized, bool expected)
    {
        var problem = CreateProblem();
        var terminator = TargetTerminator.For(problem, new ObjectiveVector(5, double.NegativeInfinity))
            .Or(TargetTerminator.For(problem, new ObjectiveVector(double.PositiveInfinity, 5)));
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken)
            .Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>, PopulationState<int>>(terminator, problem);

        executor.IsTerminalState(CreateState(new ObjectiveVector(minimized, maximized)), RandomNumberGenerator.Create(0)).ShouldBe(expected);
    }

    private static bool IsTerminalState(ObjectiveVector target, params ObjectiveVector[] candidates)
    {
        return TargetTerminator.IsTerminalState(CreateState(candidates), CreateProblem(), target);
    }

    private static PopulationState<int> CreateState(params ObjectiveVector[] candidates)
    {
        return Population.From(candidates.Select((objectives, index) => EvaluatedCandidate.From(index, objectives))).ToPopulationState();
    }

    // The function is never called, because the states hold evaluated candidates.
    private static FuncProblem<int, DummySearchSpace<int>> CreateProblem()
    {
        return FuncProblem.Create(static (int candidate) => candidate, DummySearchSpace<int>.Instance, MultiObjective.Create(ObjectiveDirection.Minimize, ObjectiveDirection.Maximize));
    }
}
