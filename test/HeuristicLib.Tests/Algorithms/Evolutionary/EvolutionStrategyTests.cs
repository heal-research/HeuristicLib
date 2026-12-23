using System.Collections.Concurrent;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Operators.Creators;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Tests.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Algorithms.Evolutionary;

public class EvolutionStrategyTests
{
    [Theory]
    [InlineData(EvolutionStrategyType.Plus)]
    [InlineData(EvolutionStrategyType.Comma)]
    public void ReevaluationRefreshesParentSelectionAndSurvivors(EvolutionStrategyType strategy)
    {
        var problem = FuncProblem.Create(static (int candidate) => -candidate, DummySearchSpace<int>.Instance, SingleObjective.Minimize);
        var algorithm = EvolutionStrategy.Create(new RandomCreator(), NoChangeMutator<int>.Instance,
            selector: new BestSelector<int>(), populationSize: 1, numberOfChildren: 1,
            strategy: strategy, maximumGenerations: 1, reevaluation: Trigger.EveryIteration());
        var initial = Population.From([1, 2], [new ObjectiveVector(-10), new ObjectiveVector(-5)]).ToPopulationState();

        var result = algorithm.RunToCompletion(problem, RandomNumberGenerator.Create(1), initialState: initial, cancellationToken: TestContext.Current.CancellationToken);

        var survivor = result.Population.EvaluatedCandidates.ShouldHaveSingleItem();
        survivor.Candidate.ShouldBe(2);
        survivor.ObjectiveVector[0].ShouldBe(-2);
        initial.Population.EvaluatedCandidates[0].ObjectiveVector[0].ShouldBe(-10);
    }

    private const int PopulationSize = 4;

    // populationSize: rejected for size <= 0; built for size >= 1.
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    public void CreateExecutor_RequiresAPositivePopulationSize(int populationSize, bool builds)
    {
        var algorithm = AlgorithmTrial.Strategy(ExecutorConstruction.RealVectorSpace, EvolutionStrategyType.Plus) with { PopulationSize = populationSize };

        ExecutorConstruction.ShouldBuildOnlyWhen(builds, () => Build(algorithm), nameof(EvolutionStrategy<>.PopulationSize));
    }

    // numberOfChildren: rejected for count <= 0; built for count >= 1.
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    public void CreateExecutor_RequiresAPositiveNumberOfChildren(int numberOfChildren, bool builds)
    {
        var algorithm = AlgorithmTrial.Strategy(ExecutorConstruction.RealVectorSpace, EvolutionStrategyType.Plus) with { NumberOfChildren = numberOfChildren };

        ExecutorConstruction.ShouldBuildOnlyWhen(builds, () => Build(algorithm), nameof(EvolutionStrategy<>.NumberOfChildren));
    }

    // numberOfChildren as a multiple of the population size: rejected for NaN, fraction <= 0 and infinity; built for finite
    // positive fractions, also above one.
    [Theory]
    [InlineData(double.NaN, false)]
    [InlineData(double.NegativeInfinity, false)]
    [InlineData(-1.0, false)]
    [InlineData(0.0, false)]
    [InlineData(Boundaries.JustAboveZero, true)]
    [InlineData(double.MaxValue, true)]
    [InlineData(double.PositiveInfinity, false)]
    public void CreateExecutor_RequiresAPositiveFiniteFractionOfChildren(double fraction, bool builds)
    {
        var algorithm = AlgorithmTrial.Strategy(ExecutorConstruction.RealVectorSpace, EvolutionStrategyType.Plus) with { NumberOfChildren = fraction };

        ExecutorConstruction.ShouldBuildOnlyWhen(builds, () => Build(algorithm), nameof(EvolutionStrategy<>.NumberOfChildren));
    }

    // A fraction is a multiple of the 15 parents, rounded up. An integer is a count, so 1 and 1.0 differ.
    [Theory]
    [InlineData(0.01, false, 1)]
    [InlineData(0.01, true, 1)]
    [InlineData(1.0, false, 15)]
    [InlineData(2.5, false, 38)]
    [InlineData(2.5, true, 38)]
    [InlineData(1, false, 1)]
    [InlineData(38, true, 38)]
    public void RunStreaming_ProducesTheNumberOfChildrenEachGeneration(object numberOfChildren, bool withCrossover, int expected)
    {
        var problem = FuncProblem.Create((int candidate) => candidate, DummySearchSpace<int>.Instance, SingleObjective.Minimize);
        var algorithm = EvolutionStrategy.Create(new RandomCreator(), new RandomStepMutator(),
            crossover: withCrossover ? SelectFirstParentCrossover<int>.Instance : null, populationSize: 15,
            numberOfChildren: numberOfChildren is int count ? CountOrFraction.FromCount(count) : CountOrFraction.FromFraction((double)numberOfChildren),
            maximumGenerations: 3);
        var evaluated = new List<int>();

        algorithm.Substitute(algorithm.Evaluator.Invocations.Observing(call => evaluated.Add(call.Candidates.Count)))
            .RunToCompletion(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);

        evaluated.ShouldBe([15, expected, expected]);
    }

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

        var states = algorithm.RunStreaming(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken).ToList();

        // The initial population is evaluated in the first step and the children in the second.
        var parents = evaluated.Take(PopulationSize).ToArray();
        var children = evaluated.Skip(PopulationSize).ToArray();
        children.Length.ShouldBe(numberOfChildren);
        var expected = (strategy == EvolutionStrategyType.Plus ? parents.Concat(children) : children).Order().Take(PopulationSize);
        states[1].Population.Candidates.Order().ShouldBe(expected);
    }

    // Beyer and Schwefel (2002), Section 2.3, ask for λ/μ ≥ 1/P; at the 1/5th rule's success probability, λ ≥ 5μ.
    [Fact]
    public void RunStreaming_WithDefaultSizes_CommaSelectsTheSurvivorsAmongAtLeastFiveChildrenPerSurvivor()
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
            Strategy = EvolutionStrategyType.Comma,
            MaximumGenerations = 2
        };

        var states = algorithm.RunStreaming(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken).ToList();

        var survivors = states[1].Population.Candidates;
        var children = evaluated.Skip(states[0].Population.Candidates.Count).ToArray();
        children.Length.ShouldBeGreaterThanOrEqualTo(5 * survivors.Count);
        survivors.Order().ShouldBe(children.Order().Take(survivors.Count));
    }

    private static void Build(EvolutionStrategy<RealVector> algorithm)
    {
        ExecutorConstruction.BuildAlgorithm<PopulationState<RealVector>>(algorithm, SingleObjective.Minimize);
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
