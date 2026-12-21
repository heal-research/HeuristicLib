using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Operators.Terminators;

// The terminators read only the population, so they work with a state of its own that holds one, such as one with layers.
public class PopulationStateTerminatorTests
{
    // Only the second layer reaches the target.
    [Fact]
    public void TargetTerminator_ReadsAStateOfItsOwn()
    {
        var problem = CreateProblem();
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>, LayeredState>(TargetTerminator.For(problem, new ObjectiveVector(1)), problem);

        executor.IsTerminalState(State(3, 2), RandomNumberGenerator.Create(0)).ShouldBeFalse();
        executor.IsTerminalState(State(3, 1), RandomNumberGenerator.Create(0)).ShouldBeTrue();
    }

    [Fact]
    public void StagnationTerminator_ReadsAStateOfItsOwn()
    {
        var problem = CreateProblem();
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>, LayeredState>(StagnationTerminator.For(problem, stagnationThreshold: 1), problem);

        executor.IsTerminalState(State(3, 2), RandomNumberGenerator.Create(0)).ShouldBeFalse();
        executor.IsTerminalState(State(3, 2), RandomNumberGenerator.Create(0)).ShouldBeTrue();
    }

    private static FuncProblem<int, DummySearchSpace<int>> CreateProblem()
    {
        return FuncProblem.Create(static (int candidate) => candidate, DummySearchSpace<int>.Instance, SingleObjective.Minimize);
    }

    // One layer per candidate, each its own quality.
    private static LayeredState State(params int[] candidates)
    {
        return new([.. candidates.Select(candidate => Population.From([EvaluatedCandidate.From(candidate, new ObjectiveVector(candidate))]))]);
    }

    private sealed record LayeredState(ValueArray<Population<int>> Layers) : SearchState, IPopulationState<int>
    {
        public Population<int> Population => global::HEAL.HeuristicLib.Algorithms.Population.From(Layers.SelectMany(layer => layer.EvaluatedCandidates));
    }
}
