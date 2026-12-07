using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Encodings.BoolVectors;
using HEAL.HeuristicLib.Encodings.Composite;
using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.Genotypes;

public sealed class KeyedCompositeSpecs
{
    private static readonly ComponentKey<Permutation, PermutationSearchSpace> Tour = new("Tour");
    private static readonly ComponentKey<BoolVector, BoolVectorSearchSpace> Packing = new("Packing");
    private static readonly ComponentKey<Permutation, PermutationSearchSpace> Order = new("Order");
    private static readonly ComponentKey<KeyedComposite, KeyedCompositeSpace> Machine = new("Machine");
    private static readonly ComponentKey<BoolVector, BoolVectorSearchSpace> Enabled = new("Enabled");
    private static readonly ComponentKey<RealVector, BoundedRealVectorSearchSpace> Speeds = new("Speeds");

    // A mixed composite with no candidate type of its own: keys name the components, and the problem reads them by key.
    [Fact]
    public void KeyedComposite_MixesEncodingsWithoutOwnTypes()
    {
        var problem = new KeyedThiefProblem(KeyedCompositeSpace.Empty.With(Tour, new PermutationSearchSpace(6)).With(Packing, new BoolVectorSearchSpace(4)));

        var algorithm = GeneticAlgorithm.Create(
            creator: ComponentwiseCreator.Create(new RandomPermutationCreator().On(Tour), new RandomBoolVectorCreator().On(Packing)),
            crossover: ComponentwiseCrossover.Create(new OrderCrossover().On(Tour), new BitUniformCrossover().On(Packing)),
            mutator: ChoosePerItem.Create(new SwapMutator().On(Tour), new BitFlipMutator().On(Packing)),
            populationSize: 20,
            maximumGenerations: 15);

        var state = algorithm.RunToCompletion(problem, RandomNumberGenerator.Create(3), ct: TestContext.Current.CancellationToken);

        state.Population.Candidates.ShouldAllBe(candidate => problem.SearchSpace.Contains(candidate));
    }

    // Keyed composites nest, and keys compose like any other component.
    [Fact]
    public void KeyedComposite_Nests()
    {
        var machineSpace = KeyedCompositeSpace.Empty.With(Enabled, new BoolVectorSearchSpace(3)).With(Speeds, new BoundedRealVectorSearchSpace(3, 0.1, 2.0));
        var searchSpace = KeyedCompositeSpace.Empty.With(Order, new PermutationSearchSpace(5)).With(Machine, machineSpace);
        var problem = new KeyedPlanProblem(searchSpace);

        var algorithm = GeneticAlgorithm.Create(
            creator: ComponentwiseCreator.Create(
                new RandomPermutationCreator().On(Order),
                ComponentwiseCreator.Create(new RandomBoolVectorCreator().On(Enabled), new UniformDistributedCreator().On(Speeds)).On(Machine)),
            crossover: ComponentwiseCrossover.Create(
                new OrderCrossover().On(Order),
                new BitUniformCrossover().On(Machine.Then(Enabled)),
                new SinglePointCrossover().On(Machine.Then(Speeds))),
            mutator: ChoosePerItem.Create(
                new SwapMutator().On(Order),
                new BitFlipMutator().On(Machine.Then(Enabled)),
                new GaussianMutator(1.0, 0.2).On(Machine.Then(Speeds))),
            populationSize: 20,
            maximumGenerations: 15);

        var state = algorithm.RunToCompletion(problem, RandomNumberGenerator.Create(5), ct: TestContext.Current.CancellationToken);

        state.Population.Candidates.ShouldAllBe(plan => searchSpace.Contains(plan));
    }

    private sealed class KeyedThiefProblem(KeyedCompositeSpace searchSpace)
        : Problem<KeyedThiefProblem, KeyedComposite, KeyedCompositeSpace>(SingleObjective.Maximize, searchSpace)
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<KeyedComposite> candidates, IRandomNumberGenerator random)
        {
            return [.. candidates.Select(candidate => new ObjectiveVector(Score(candidate)))];
        }

        private static double Score(KeyedComposite candidate)
        {
            var tour = candidate.Get(Tour);
            var weight = candidate.Get(Packing).Count(isPacked => isPacked);
            var distance = tour.Select((city, position) => Math.Abs(city - tour[(position + 1) % tour.Count])).Sum();
            return 3.0 * weight - distance * (1 + 0.1 * weight);
        }
    }

    private sealed class KeyedPlanProblem(KeyedCompositeSpace searchSpace)
        : Problem<KeyedPlanProblem, KeyedComposite, KeyedCompositeSpace>(SingleObjective.Minimize, searchSpace)
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<KeyedComposite> candidates, IRandomNumberGenerator random)
        {
            return [.. candidates.Select(candidate => new ObjectiveVector(Cost(candidate)))];
        }

        private static double Cost(KeyedComposite plan)
        {
            var machine = plan.Get(Machine);
            var enabled = machine.Get(Enabled);
            var speed = machine.Get(Speeds).Where((_, index) => enabled[index]).Sum();
            var lateness = plan.Get(Order).Select((job, position) => job * position).Sum();
            return (1 + lateness) / (0.1 + speed) + enabled.Count(isEnabled => isEnabled);
        }
    }
}
