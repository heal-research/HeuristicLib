using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Problems;

public class FuncProblemTests
{
    [Fact]
    public void Create_UsesTheGivenObjectiveAndSearchSpace()
    {
        var searchSpace = DummySearchSpace<int>.Instance;

        var problem = FuncProblem.Create((int x) => x, searchSpace, SingleObjective.Maximize);

        problem.Objective.ShouldBe(SingleObjective.Maximize);
        problem.SearchSpace.ShouldBeSameAs(searchSpace);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    public void AnInvalidMaxDegreeOfParallelism_IsRejectedWhenTheProblemIsCreated(int maxDegreeOfParallelism)
    {
        Should.Throw<ArgumentOutOfRangeException>(() => new FuncProblem<int, DummySearchSpace<int>>((int x) => (double)x, DummySearchSpace<int>.Instance, SingleObjective.Minimize) { MaxDegreeOfParallelism = maxDegreeOfParallelism })
            .ActualValue.ShouldBe(maxDegreeOfParallelism);
    }

    [Fact]
    public void Evaluate_CallsTheFunctionForEveryRequestIncludingRepeatedSolutions()
    {
        var calls = new List<int>();
        var problem = FuncProblem.Create((int x) =>
        {
            calls.Add(x);
            return x * 2.5;
        }, DummySearchSpace<int>.Instance, SingleObjective.Minimize);

        var random = DummyRandomNumberGenerator.Instance;
        problem.Evaluate(4, random, TestContext.Current.CancellationToken).ShouldBe((ObjectiveVector)10.0);
        problem.Evaluate(4, random, TestContext.Current.CancellationToken).ShouldBe((ObjectiveVector)10.0);
        problem.Evaluate(-2, random, TestContext.Current.CancellationToken).ShouldBe((ObjectiveVector)(-5.0));
        calls.ShouldBe([4, 4, -2]);
    }
}
