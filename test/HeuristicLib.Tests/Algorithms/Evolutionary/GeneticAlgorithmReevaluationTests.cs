using HEAL.HeuristicLib.Operators.Creators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Tests.Algorithms.Evolutionary;

public sealed class GeneticAlgorithmReevaluationTests
{
    [Fact]
    public void ChangedVersionRefreshesSelectionAndElitismWithoutChangingThePublishedPopulation()
    {
        var version = new Counter();
        var algorithm = GeneticAlgorithm.Create(new PairCreator(), SelectFirstParentCrossover<int>.Instance,
            NoChangeMutator<int>.Instance, selector: new BestSelector<int>(), populationSize: 2, elites: 1,
            maximumGenerations: 2, reevaluation: Trigger.OnChange(version.Clock));
        var sign = 1;
        var problem = FuncProblem.Create((int candidate) => sign * candidate, new Space(), SingleObjective.Minimize);
        var run = algorithm.CreateRun(problem, RandomNumberGenerator.Create(1), cancellationToken: TestContext.Current.CancellationToken);
        using var states = run.Stream().GetEnumerator();
        states.MoveNext().ShouldBeTrue();
        var initial = states.Current;
        sign = -1;
        run.Result(version).IncrementBy(1);
        states.MoveNext().ShouldBeTrue();

        states.Current.Population.Candidates.ShouldBe([2, 2]);
        states.Current.Population.EvaluatedCandidates.Select(member => member.ObjectiveVector[0]).ShouldBe([-2.0, -2.0]);
        initial.Population.EvaluatedCandidates.Select(member => member.ObjectiveVector[0]).ShouldBe([1.0, 2.0]);
    }

    [Fact]
    public void PeriodicReevaluationSkipsInitializationAndCountsOnlyEvolutionarySteps()
    {
        var algorithm = GeneticAlgorithm.Create(new PairCreator(), SelectFirstParentCrossover<int>.Instance,
            NoChangeMutator<int>.Instance, populationSize: 2, maximumGenerations: 5, reevaluation: Trigger.EveryNthIteration(2));
        var problem = FuncProblem.Create(static (int candidate) => candidate, new Space(), SingleObjective.Minimize);
        var calls = new Counter();
        var run = algorithm.Substitute(algorithm.Evaluator.Invocations.Counting(calls)).CreateRun(problem, RandomNumberGenerator.Create(1), cancellationToken: TestContext.Current.CancellationToken);

        run.Stream().AsEnumerable().Select(_ => run.Result(calls).CurrentCount).ToArray().ShouldBe([1L, 2L, 4L, 5L, 7L]);
    }

    private sealed class Space : ISearchSpace<int>
    {
        public bool Contains(int candidate) => true;
    }

    private sealed record PairCreator : StatelessCreator<int>
    {
        public override IReadOnlyList<int> Create(int count, IRandomNumberGenerator random) => [1, 2];
    }
}
