using System.Collections.Concurrent;
using HEAL.HeuristicLib.Operators.Creators;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Algorithms.Evolutionary;

public class EvolutionStrategyTests
{
    private const int PopulationSize = 4;

    // children: fewer than, as many as and more than PopulationSize. Plus keeps the best PopulationSize of parents and
    // children; comma keeps the best PopulationSize children, or all of them when there are not more.
    [Theory]
    [InlineData(EvolutionStrategyType.Plus, PopulationSize - 1)]
    [InlineData(EvolutionStrategyType.Plus, PopulationSize)]
    [InlineData(EvolutionStrategyType.Plus, PopulationSize + 1)]
    [InlineData(EvolutionStrategyType.Comma, PopulationSize - 1)]
    [InlineData(EvolutionStrategyType.Comma, PopulationSize)]
    [InlineData(EvolutionStrategyType.Comma, PopulationSize + 1)]
    public void RunStreaming_AfterOneGeneration_KeepsTheBestSurvivors(EvolutionStrategyType strategy, int numberOfChildren)
    {
        var evaluated = new ConcurrentQueue<int>();
        var problem = FuncProblem.Create(
            evaluateFunc: (int candidate) =>
            {
                evaluated.Enqueue(candidate);
                return candidate;
            },
            encoding: DummySearchSpace<int>.Instance,
            objective: SingleObjective.Minimize);
        var algorithm = new EvolutionStrategy<int>
        {
            Creator = new RandomCreator(),
            Mutator = new RandomStepMutator(),
            PopulationSize = PopulationSize,
            NumberOfChildren = numberOfChildren,
            Strategy = strategy,
            MaximumGenerations = 2
        };

        var states = algorithm.RunStreaming(problem, RandomNumberGenerator.Create(42), ct: TestContext.Current.CancellationToken).ToList();

        // The initial population is evaluated in the first step and the children in the second.
        var parents = evaluated.Take(PopulationSize).ToArray();
        var children = evaluated.Skip(PopulationSize).ToArray();
        children.Length.ShouldBe(numberOfChildren);
        var expected = (strategy == EvolutionStrategyType.Plus ? parents.Concat(children) : children).Order().Take(PopulationSize);
        states[1].Population.Candidates.Order().ShouldBe(expected);
    }

    private sealed record RandomCreator : StatelessCreator<int>
    {
        public override IReadOnlyList<int> Create(int count, IRandomNumberGenerator random) =>
            Enumerable.Range(0, count).Select(_ => random.NextInt(-100, 100)).ToArray();
    }

    private sealed record RandomStepMutator : SingleCandidateMutator<int>
    {
        public override int MutateCandidate(int parent, IRandomNumberGenerator random) => parent + random.NextInt(-50, 50);
    }
}
