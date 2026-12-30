using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Evolutionary;

// The population changes its size during a run, so the elites have to come from the configured population size of 4.
public sealed class OpenEndedGeneticAlgorithmElitesTests
{
    private const int PopulationSize = 4;
    private const int Offspring = 3;

    // The offspring of the shift by 1000 never succeed, so the next population holds the elites only.
    [Theory]
    [InlineData(0.5, 6, 2)]
    [InlineData(0.5, 3, 2)]
    [InlineData(0.5, 1, 1)]
    [InlineData(0.05, 6, 1)]
    [InlineData(1.0, 6, 4)]
    [InlineData(double.PositiveInfinity, 6, 6)]
    [InlineData(0.0, 6, 0)]
    [InlineData(double.NaN, 6, 0)]
    public void AShare_RefersToTheConfiguredPopulationSize(double share, int previousSize, int kept)
    {
        Next(share, previousSize, new ShiftMutator(1000)).ShouldBe(Enumerable.Range(0, kept));
    }

    // elites: none for count <= 0; capped at the previous population
    [Theory]
    [InlineData(int.MinValue, 0)]
    [InlineData(-1, 0)]
    [InlineData(0, 0)]
    [InlineData(2, 2)]
    [InlineData(int.MaxValue, 6)]
    public void ACount_KeepsAllSuccessfulOffspringBesideTheElites(int elites, int kept)
    {
        Next(elites, previousSize: 6, new ShiftMutator(1000)).ShouldBe(Enumerable.Range(0, kept));
        Next(elites, previousSize: 6, new ShiftMutator(-1000)).Length.ShouldBe(kept + Offspring);
    }

    // The empty population is created anew, which leaves no elites to keep.
    [Fact]
    public void AnEmptyPopulation_HasNoElites()
    {
        Next(0.5, previousSize: 0, new ShiftMutator(1000)).ShouldBe([-1, -1, -1, -1]);
    }

    // The fallback of -100 would rank the last members best. The limit covers the first four of six, and no offspring.
    [Fact]
    public void Reevaluation_WithoutAnEvaluationLeft_KeepsTheOldQuality()
    {
        var evaluator = new ProblemEvaluator<int>().LimitEvaluations(4, fallbackObjectiveVector: -100, enforceLimitWithinBatch: true);

        Next(elites: 2, previousSize: 6, new ShiftMutator(1000), evaluator, Trigger.EveryIteration()).ShouldNotContain(5);
    }

    // Advances a population of the candidates 0, 1, 2 and so on, which are their own quality to minimize, by one generation.
    private static int[] Next(
        CountOrFraction elites, int previousSize, ShiftMutator mutator, IOperator<Evaluation, int>? evaluator = null,
        ITrigger? reevaluation = null)
    {
        var problem = FuncProblem.Create(static (int candidate) => candidate, UnrestrictedSearchSpace<int>.Instance, SingleObjective.Minimize);
        var algorithm = new OpenEndedRelevantAllelesPreservingGeneticAlgorithm<int>
        {
            PopulationSize = PopulationSize,
            Creator = new ConstantCreator(),
            Crossover = SelectFirstParentCrossover<int>.Instance,
            Mutator = mutator,
            Evaluator = evaluator ?? new ProblemEvaluator<int>(),
            Reevaluation = reevaluation,
            Selector = new RandomSelector<int>(),
            Elites = elites,
            MaxEffort = Offspring,
            MaximumGenerations = 1
        };
        var initial = new PopulationState<int>
        {
            Population = Population.From(Enumerable.Range(0, previousSize).Select(candidate => EvaluatedCandidate.From(candidate, new ObjectiveVector(candidate))))
        };

        return [.. algorithm.RunToCompletion(problem, RandomNumberGenerator.Create(42), initialState: initial, cancellationToken: TestContext.Current.CancellationToken).Population.Candidates];
    }

    private sealed record ConstantCreator : StatelessCreator<int>
    {
        public override IReadOnlyList<int> Create(int count, IRandomNumberGenerator random)
        {
            return [.. Enumerable.Repeat(-1, count)];
        }
    }

    private sealed record ShiftMutator(int Shift) : StatelessMutator<int>
    {
        public override IReadOnlyList<int> Mutate(IReadOnlyList<int> parents, IRandomNumberGenerator random)
        {
            return [.. parents.Select(parent => parent + Shift)];
        }
    }
}
