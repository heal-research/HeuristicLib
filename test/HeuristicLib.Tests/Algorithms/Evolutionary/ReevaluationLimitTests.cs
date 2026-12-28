using HEAL.HeuristicLib.Permutations;
using HEAL.HeuristicLib.TravelingSalesman;

namespace HEAL.HeuristicLib.Tests.Evolutionary;

public class ReevaluationLimitTests
{
    private static readonly RandomPermutationCreator Creator = new();
    private static readonly OrderCrossover Crossover = new();
    private static readonly InversionMutator Mutator = new();
    private static readonly TravelingSalesmanProblem Tour = CreateTour(cities: 12);

    public static TheoryData<string> AlgorithmNames => [.. Algorithms.Keys];

    // Each entry returns the qualities of the last population. The limit of 400 evaluations ends before the
    // run, but after the ALPS genetic algorithm opened its second layer: until then a reseeding discards all members.
    private static readonly Dictionary<string, Func<IOperator<Evaluation, Permutation>, ITrigger?, IEnumerable<ObjectiveVector>>>
        Algorithms = new()
        {
            ["genetic algorithm"] = static (evaluator, reevaluation) => Qualities(Run(new GeneticAlgorithm<Permutation>
            {
                Creator = Creator,
                Crossover = Crossover,
                Mutator = Mutator,
                Evaluator = evaluator,
                Reevaluation = reevaluation,
                PopulationSize = 10,
                MaximumGenerations = 40
            }).Population),
            ["evolution strategy"] = static (evaluator, reevaluation) => Qualities(Run(new EvolutionStrategy<Permutation>
            {
                Creator = Creator,
                Mutator = Mutator,
                Evaluator = evaluator,
                Reevaluation = reevaluation,
                PopulationSize = 10,
                NumberOfOffspring = 20,
                Strategy = EvolutionStrategyType.Plus,
                MaximumGenerations = 40
            }).Population),
            ["island genetic algorithm"] = static (evaluator, reevaluation) => Run(new IslandGeneticAlgorithm<Permutation>
            {
                Creator = Creator,
                Crossover = Crossover,
                Mutator = Mutator,
                Evaluator = evaluator,
                Reevaluation = reevaluation,
                NumberOfIslands = 2,
                IslandSize = 10,
                MaximumGenerations = 40
            }).Islands.SelectMany(Qualities),
            ["ALPS genetic algorithm"] = static (evaluator, reevaluation) => Run(new AlpsGeneticAlgorithm<Permutation>
            {
                Creator = Creator,
                Crossover = Crossover,
                Mutator = Mutator,
                Evaluator = evaluator,
                Reevaluation = reevaluation,
                LayerSize = 10,
                NumberOfLayers = 2,
                MaximumGenerations = 40
            }).Layers.SelectMany(static layer => layer.EvaluatedCandidates.Select(static member => member.ObjectiveVector)),
            ["NSGA-II"] = static (evaluator, reevaluation) => Qualities(Run(new NSGA2<Permutation>
            {
                Creator = Creator,
                Crossover = Crossover,
                Mutator = Mutator,
                Evaluator = evaluator,
                Reevaluation = reevaluation,
                PopulationSize = 10,
                MaximumGenerations = 40
            }).Population)
        };

    [Theory]
    [MemberData(nameof(AlgorithmNames))]
    public void AUsedUpLimit_LeavesMembersTheirOldQuality(string algorithm)
    {
        BestQuality(reevaluation: null).ShouldBeLessThan(double.PositiveInfinity, "Elites survive the limit without a reevaluation.");

        BestQuality(Trigger.EveryIteration()).ShouldBeLessThan(double.PositiveInfinity);

        double BestQuality(ITrigger? reevaluation)
        {
            var evaluator = new ProblemEvaluator<Permutation>().LimitEvaluations(400, enforceLimitWithinBatch: true);
            return Algorithms[algorithm](evaluator, reevaluation).Min(static quality => quality[0]);
        }
    }

    // Selection pressure ends this algorithm soon after the limit, so its limit is the size of the first population.
    [Fact]
    public void AUsedUpLimit_LeavesOffspringSelectionItsQualities()
    {
        var algorithm = new OffspringSelectionGeneticAlgorithm<Permutation>
        {
            Creator = Creator,
            Crossover = Crossover,
            Mutator = Mutator,
            Evaluator = new ProblemEvaluator<Permutation>().LimitEvaluations(10, enforceLimitWithinBatch: true),
            Reevaluation = Trigger.EveryIteration(),
            PopulationSize = 10,
            MaximumSelectionPressure = 5
        };

        var final = Run(algorithm);

        Qualities(final.Population).Min(static quality => quality[0]).ShouldBeLessThan(double.PositiveInfinity);
    }

    private static TSearchState Run<TSearchState>(IAlgorithm<Permutation, TSearchState> algorithm)
        where TSearchState : class, ISearchState
    {
        return algorithm.RunToCompletion(Tour, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);
    }

    private static IEnumerable<ObjectiveVector> Qualities(Population<Permutation> population)
    {
        return population.EvaluatedCandidates.Select(static member => member.ObjectiveVector);
    }

    private static TravelingSalesmanProblem CreateTour(int cities)
    {
        var random = RandomNumberGenerator.Create(7);
        return new(new TravelingSalesmanCoordinatesData([
            .. Enumerable.Range(0, cities).Select(_ => (random.NextDouble(), random.NextDouble()))
        ]));
    }
}
