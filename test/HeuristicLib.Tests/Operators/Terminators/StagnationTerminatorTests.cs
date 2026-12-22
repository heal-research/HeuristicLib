using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Operators.Terminators;

public class StagnationTerminatorTests
{
    [Fact]
    public void TerminatesWhenConsecutiveNonImprovingStatesReachThreshold()
    {
        var problem = CreateProblem();
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>, PopulationState<int>>(StagnationTerminator.For(problem, stagnationThreshold: 2), problem);

        executor.IsTerminalState(CreateState(3), RandomNumberGenerator.Create(0)).ShouldBeFalse();
        executor.IsTerminalState(CreateState(3), RandomNumberGenerator.Create(0)).ShouldBeFalse();
        executor.IsTerminalState(CreateState(3), RandomNumberGenerator.Create(0)).ShouldBeTrue();
    }

    [Fact]
    public void StrictImprovementResetsConsecutiveNonImprovingStateCount()
    {
        var problem = CreateProblem();
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>, PopulationState<int>>(StagnationTerminator.For(problem, stagnationThreshold: 2), problem);

        executor.IsTerminalState(CreateState(3), RandomNumberGenerator.Create(0)).ShouldBeFalse();
        executor.IsTerminalState(CreateState(3), RandomNumberGenerator.Create(0)).ShouldBeFalse();
        executor.IsTerminalState(CreateState(2), RandomNumberGenerator.Create(0)).ShouldBeFalse();
        executor.IsTerminalState(CreateState(2), RandomNumberGenerator.Create(0)).ShouldBeFalse();
        executor.IsTerminalState(CreateState(2), RandomNumberGenerator.Create(0)).ShouldBeTrue();
    }

    // Nonpositive class: zero and a negative threshold. The facts above cover positive thresholds.
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void NonPositiveThresholdTerminatesOnFirstCheckedProducedState(int threshold)
    {
        var problem = CreateProblem();
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>, PopulationState<int>>(StagnationTerminator.For(problem, threshold), problem);

        executor.IsTerminalState(CreateState(3), RandomNumberGenerator.Create(0)).ShouldBeTrue();
    }

    // Under a negative weight, the infinite worst value of a minimized objective ranks best, so it is no baseline to improve on.
    [Fact]
    public void ImprovementUnderANegativeWeightResetsTheCount()
    {
        var objective = MultiObjective.WeightedSum([ObjectiveDirection.Minimize, ObjectiveDirection.Minimize], [0.0, -1.0]);

        ObjectiveVector[] states = [.. new[] { 1.0, 2.0, 3.0, 3.0, 3.0 }.Select(second => new ObjectiveVector(0.0, second))];

        CheckStates(objective, states).ShouldBe([false, false, false, false, true]);
    }

    // No earlier state exists that the first one could fail to improve on, whatever its value.
    [Theory]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NaN)]
    public void FirstStateIsTheBaseline(double objectiveValue)
    {
        CheckStates(SingleObjective.Minimize, objectiveValue, objectiveValue, objectiveValue).ShouldBe([false, false, true]);
    }

    private static FuncProblem<int, DummySearchSpace<int>> CreateProblem() =>
        FuncProblem.Create(static (int candidate) => candidate, DummySearchSpace<int>.Instance, SingleObjective.Minimize);

    private static PopulationState<int> CreateState(double objective) =>
        Population.From([EvaluatedCandidate.From(0, new ObjectiveVector(objective))]).ToPopulationState();

    private static bool[] CheckStates(ObjectiveDirections objective, params ObjectiveVector[] states)
    {
        var problem = new FuncProblem<int, DummySearchSpace<int>>(static _ => new ObjectiveVector(0.0), DummySearchSpace<int>.Instance, objective);
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken)
            .Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>, PopulationState<int>>(StagnationTerminator.For(problem, stagnationThreshold: 2), problem);

        return [.. states.Select(state => executor.IsTerminalState(
            Population.From([EvaluatedCandidate.From(0, state)]).ToPopulationState(), RandomNumberGenerator.Create(0)))];
    }
}
