using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Problems.TestFunctions;
using SinglePointCrossover = HEAL.HeuristicLib.Encodings.RealVectors.SinglePointCrossover;
using UniformDistributedCreator = HEAL.HeuristicLib.Encodings.RealVectors.UniformDistributedCreator;

namespace HEAL.HeuristicLib.Tests.Algorithms.Evolutionary;

public class EvolutionaryGenerationBudgetTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OpenEndedReevaluatesOnlyNonemptyParents(bool empty)
    {
        var problem = CreateSingleObjectiveProblem();
        var algorithm = CreateOpenEndedRelevantAllelesPreservingGeneticAlgorithm(problem) with
        {
            MaximumGenerations = 1,
            Reevaluation = Trigger.EveryIteration()
        };
        var initial = algorithm.RunToCompletion(problem, RandomNumberGenerator.Create(1), cancellationToken: TestContext.Current.CancellationToken);
        if (empty)
            initial = initial with { Population = new Population<RealVector>() };
        var batches = new List<int>();
        var observed = algorithm.Substitute(algorithm.Evaluator.Invocations.Observing(call => batches.Add(call.Candidates.Count)));

        observed.RunToCompletion(problem, RandomNumberGenerator.Create(2), initialState: initial, cancellationToken: TestContext.Current.CancellationToken);

        batches.Count.ShouldBe(empty ? 1 : 2);
        batches[0].ShouldBe(algorithm.PopulationSize);
    }

    [Fact]
    public void EvolutionStrategy_RunStreaming_WithMaximumGenerations_YieldsConfiguredNumberOfStates()
    {
        var problem = CreateSingleObjectiveProblem();
        var algorithm = CreateEvolutionStrategy(problem) with
        {
            MaximumGenerations = 3
        };

        var states = algorithm.RunStreaming(
          problem,
          RandomNumberGenerator.Create(42),
          cancellationToken: TestContext.Current.CancellationToken).ToList();

        states.Count.ShouldBe(3);
        states.All(state => state.Population.EvaluatedCandidates.Count == 6).ShouldBeTrue();
    }

    [Fact]
    public void NSGA2_RunStreaming_WithMaximumGenerations_YieldsConfiguredNumberOfStates()
    {
        var problem = CreateMultiObjectiveProblem();
        var algorithm = CreateNSGA2(problem) with
        {
            MaximumGenerations = 3
        };

        var states = algorithm.RunStreaming(
          problem,
          RandomNumberGenerator.Create(42),
          cancellationToken: TestContext.Current.CancellationToken).ToList();

        states.Count.ShouldBe(3);
        states.All(state => state.Population.EvaluatedCandidates.Count == 6).ShouldBeTrue();
        states.SelectMany(state => state.Population.EvaluatedCandidates)
            .All(solution => solution.ObjectiveVector.Count == 2)
            .ShouldBeTrue();
    }

    [Fact]
    public void AlpsGeneticAlgorithm_RunStreaming_WithMaximumGenerations_YieldsConfiguredNumberOfStates()
    {
        var problem = CreateSingleObjectiveProblem();
        var algorithm = CreateAlpsGeneticAlgorithm(problem) with
        {
            MaximumGenerations = 3
        };

        var states = algorithm.RunStreaming(
          problem,
          RandomNumberGenerator.Create(42),
          cancellationToken: TestContext.Current.CancellationToken).ToList();

        states.Count.ShouldBe(3);
        states.All(state => state.Population.EvaluatedCandidates.Count == 6).ShouldBeTrue();
        states.Select(state => state.Generation).ShouldBe([0, 1, 2]);
    }

    [Fact]
    public void OpenEndedRelevantAllelesPreservingGeneticAlgorithm_RunStreaming_WithMaximumGenerations_YieldsConfiguredNumberOfStates()
    {
        var problem = CreateSingleObjectiveProblem();
        var algorithm = CreateOpenEndedRelevantAllelesPreservingGeneticAlgorithm(problem) with
        {
            MaximumGenerations = 3
        };

        var states = algorithm.RunStreaming(
          problem,
          RandomNumberGenerator.Create(42),
          cancellationToken: TestContext.Current.CancellationToken).ToList();

        states.Count.ShouldBe(3);
        states.All(state => state.Population.EvaluatedCandidates.Count > 0).ShouldBeTrue();
    }

    /// <summary>
    /// A nonpositive generation limit is a stable value rather than a rejected one: it completes before the first
    /// generation is produced, matching how the terminators treat nonpositive limits.
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void RunStreaming_WithNonpositiveMaximumGenerations_YieldsNoStates(int maximumGenerations)
    {
        var singleObjectiveProblem = CreateSingleObjectiveProblem();
        var multiObjectiveProblem = CreateMultiObjectiveProblem();
        var ct = TestContext.Current.CancellationToken;

        (CreateEvolutionStrategy(singleObjectiveProblem) with { MaximumGenerations = maximumGenerations })
            .RunStreaming(singleObjectiveProblem, RandomNumberGenerator.Create(42), cancellationToken: ct).ShouldBeEmpty();
        (CreateNSGA2(multiObjectiveProblem) with { MaximumGenerations = maximumGenerations })
            .RunStreaming(multiObjectiveProblem, RandomNumberGenerator.Create(42), cancellationToken: ct).ShouldBeEmpty();
        (CreateAlpsGeneticAlgorithm(singleObjectiveProblem) with { MaximumGenerations = maximumGenerations })
            .RunStreaming(singleObjectiveProblem, RandomNumberGenerator.Create(42), cancellationToken: ct).ShouldBeEmpty();
        (CreateOpenEndedRelevantAllelesPreservingGeneticAlgorithm(singleObjectiveProblem) with { MaximumGenerations = maximumGenerations })
            .RunStreaming(singleObjectiveProblem, RandomNumberGenerator.Create(42), cancellationToken: ct).ShouldBeEmpty();
    }

    private static TestFunctionProblem CreateSingleObjectiveProblem()
    {
        return new TestFunctionProblem(new SphereFunction(dimension: 3));
    }

    private static MultiObjectiveTestFunctionProblem CreateMultiObjectiveProblem()
    {
        return new MultiObjectiveTestFunctionProblem(new Zdt1(dimension: 3));
    }

    private static EvolutionStrategy<RealVector> CreateEvolutionStrategy(
      TestFunctionProblem problem)
    {
        return new EvolutionStrategy<RealVector>
        {
            PopulationSize = 6,
            NumberOfChildren = 6,
            Strategy = EvolutionStrategyType.Plus,
            Creator = new UniformDistributedCreator(problem.SearchSpace),
            Mutator = new GaussianMutator(0.1, 0.1),
            Crossover = null,
            Selector = RandomSelector.For(problem)
        };
    }

    private static NSGA2<RealVector> CreateNSGA2(
      MultiObjectiveTestFunctionProblem problem)
    {
        return new NSGA2<RealVector>
        {
            PopulationSize = 6,
            Creator = new UniformDistributedCreator(problem.SearchSpace),
            Crossover = new SinglePointCrossover(),
            Mutator = new GaussianMutator(0.1, 0.1),
            Selector = ParetoCrowdingTournamentSelector.For(problem, dominateOnEqualities: false, tournamentSize: 2),
            Replacer = ParetoCrowdingReplacer.For(problem, dominateOnEqualities: true)
        };
    }

    private static AlpsGeneticAlgorithm<RealVector> CreateAlpsGeneticAlgorithm(
      TestFunctionProblem problem)
    {
        return new AlpsGeneticAlgorithm<RealVector>
        {
            LayerSize = 6,
            Creator = new UniformDistributedCreator(problem.SearchSpace),
            Crossover = new SinglePointCrossover(),
            Mutator = new GaussianMutator(0.1, 0.1),
            MutationRate = 0.5,
            Selector = new RandomSelector<AgedCandidate<RealVector>>(),
            Elites = 0
        };
    }

    private static OpenEndedRelevantAllelesPreservingGeneticAlgorithm<RealVector> CreateOpenEndedRelevantAllelesPreservingGeneticAlgorithm(
      TestFunctionProblem problem)
    {
        return new OpenEndedRelevantAllelesPreservingGeneticAlgorithm<RealVector>
        {
            PopulationSize = 6,
            Creator = new UniformDistributedCreator(problem.SearchSpace),
            Crossover = new SinglePointCrossover(),
            Mutator = new GaussianMutator(0.1, 0.1),
            Selector = RandomSelector.For(problem),
            Elites = 1,
            MaxEffort = 6
        };
    }
}
