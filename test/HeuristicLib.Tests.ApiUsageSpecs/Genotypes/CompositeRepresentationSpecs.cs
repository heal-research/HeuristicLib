using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Encodings.BoolVectors;
using HEAL.HeuristicLib.Encodings.Composite;
using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;
using ThiefCandidate = HEAL.HeuristicLib.Encodings.Composite.CompositeCandidate<HEAL.HeuristicLib.Encodings.Permutations.Permutation, HEAL.HeuristicLib.Encodings.BoolVectors.BoolVector>;
using ThiefSpace = HEAL.HeuristicLib.Encodings.Composite.CompositeSearchSpace<HEAL.HeuristicLib.Encodings.Permutations.Permutation, HEAL.HeuristicLib.Encodings.Permutations.PermutationSearchSpace, HEAL.HeuristicLib.Encodings.BoolVectors.BoolVector, HEAL.HeuristicLib.Encodings.BoolVectors.BoolVectorSearchSpace>;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.Genotypes;

public sealed class CompositeRepresentationSpecs
{
    // A composite of two encodings. Each component keeps the operators of its encoding, lifted to the composite with
    // On(component).
    [Fact]
    public void MixedRepresentation_EachComponentIsCreatedCrossedAndMutatedByOperatorsOfItsOwnEncoding()
    {
        var problem = new ThiefProblem(cities: 6, items: 4);
        var searchSpace = problem.SearchSpace;

        var algorithm = GeneticAlgorithm.Create(
            creator: searchSpace.CombineCreators(new RandomPermutationCreator(), new RandomBoolVectorCreator()),
            crossover: CompositeCrossover.Create(
                new OrderCrossover().On(ThiefSpace.Part1),
                new BitUniformCrossover().On(ThiefSpace.Part2)),
            mutator: ChoosePerItem.Create(
                new SwapMutator().On(ThiefSpace.Part1),
                new BitFlipMutator().On(ThiefSpace.Part2)),
            populationSize: 20,
            maximumGenerations: 15);

        var state = algorithm.RunToCompletion(problem, RandomNumberGenerator.Create(3), ct: TestContext.Current.CancellationToken);

        state.Population.Candidates.ShouldAllBe(candidate => searchSpace.Contains(candidate));
    }

    // An operator lifted onto a component runs over the component's search space, so validation checks it against that
    // space and reports it just as it would report the operator on the component alone.
    [Fact]
    public void MixedRepresentation_ValidationChecksEachComponentOperatorAgainstTheSpaceOfItsComponent()
    {
        var searchSpace = new ThiefSpace(new PermutationSearchSpace(6), new BoolVectorSearchSpace(4));
        var lengthChangingMutator = new AppendBitMutator().On(ThiefSpace.Part2);

        var diagnostic = SearchConfigurationValidation.Validate(lengthChangingMutator, searchSpace).Diagnostics.ShouldHaveSingleItem();

        diagnostic.Path.ShouldEndWith($".{nameof(lengthChangingMutator.Mutator)}");
        diagnostic.Message.ShouldContain($"{nameof(AppendBitMutator)} does not ensure Length(4), which {nameof(BoolVectorSearchSpace)} requires");
    }

    // A composite of the user's own records reads naturally in the problem. Composites nest, and so do the composite
    // operators, with one operator for every component at each level. An operator lifted onto a nested component reaches
    // into it directly.
    [Fact]
    public void UserDefinedComposite_NamesItsComponentsAndNestsAnotherComposite()
    {
        var problem = new PlanProblem(jobs: 5, machines: 3);

        var algorithm = GeneticAlgorithm.Create(
            creator: CompositeCreator.Create(
                PlanSpace.Order.CreatedBy(new RandomPermutationCreator()),
                PlanSpace.Machine.CreatedBy(CompositeCreator.Create(
                    MachineSpace.Enabled.CreatedBy(new RandomBoolVectorCreator()),
                    MachineSpace.Speeds.CreatedBy(new UniformDistributedCreator())))),
            crossover: CompositeCrossover.Create(
                new OrderCrossover().On(PlanSpace.Order),
                CompositeCrossover.Create(
                    new BitUniformCrossover().On(MachineSpace.Enabled),
                    new SinglePointCrossover().On(MachineSpace.Speeds)).On(PlanSpace.Machine)),
            mutator: ChoosePerItem.Create(
                new SwapMutator().On(PlanSpace.Order),
                new BitFlipMutator().On(PlanSpace.Machine.Then(MachineSpace.Enabled)),
                new GaussianMutator(1.0, 0.2).On(PlanSpace.Machine.Then(MachineSpace.Speeds))),
            populationSize: 20,
            maximumGenerations: 15);

        var state = algorithm.RunToCompletion(problem, RandomNumberGenerator.Create(5), ct: TestContext.Current.CancellationToken);

        state.Population.Candidates.ShouldAllBe(plan => problem.SearchSpace.Contains(plan));
    }

    // The composite problem viewed through one component, with its collaborators fixed, is an ordinary problem over
    // that component.
    [Fact]
    public void ComponentInContext_OptimizesOneComponentWhileItsCollaboratorsStayFixed()
    {
        var problem = new ThiefProblem(cities: 6, items: 4);
        var start = new ThiefCandidate([0, 1, 2, 3, 4, 5], [true, true, true, true]);

        var packingProblem = problem.Component(ThiefSpace.Part2).InContext(start);
        var packings = GeneticAlgorithm.Create(
            creator: new RandomBoolVectorCreator(),
            crossover: new BitUniformCrossover(),
            mutator: new BitFlipMutator(),
            populationSize: 16,
            maximumGenerations: 10);
        var bestPacking = Best(packings.RunToCompletion(packingProblem, RandomNumberGenerator.Create(7), ct: TestContext.Current.CancellationToken).Population, problem.Objective);

        var improved = start with { Part2 = bestPacking.Candidate };
        ThiefProblem.Score(improved).ShouldBeGreaterThanOrEqualTo(ThiefProblem.Score(start));
        bestPacking.ObjectiveVector[0].ShouldBe(ThiefProblem.Score(improved));
    }

    private static EvaluatedCandidate<TCandidate> Best<TCandidate>(Population<TCandidate> population, ObjectiveDirections objective)
    {
        return population.EvaluatedCandidates.MinBy(candidate => candidate.ObjectiveVector, objective.TotalOrderComparer)!;
    }

    // Cities lie on a line. Carrying items earns their profit, and each carried unit of weight makes every step dearer.
    private sealed class ThiefProblem(int cities, int items)
        : Problem<ThiefProblem, ThiefCandidate, ThiefSpace>(SingleObjective.Maximize, new ThiefSpace(new PermutationSearchSpace(cities), new BoolVectorSearchSpace(items)))
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<ThiefCandidate> candidates, IRandomNumberGenerator random)
        {
            return [.. candidates.Select(candidate => new ObjectiveVector(Score(candidate)))];
        }

        public static double Score(ThiefCandidate candidate)
        {
            var (tour, packing) = candidate;
            var weight = packing.Count(isPacked => isPacked);
            var profit = 3.0 * weight;
            var distance = 0.0;
            for (var i = 0; i < tour.Count; i++)
            {
                distance += Math.Abs(tour[i] - tour[(i + 1) % tour.Count]);
            }

            return profit - distance * (1 + 0.1 * weight);
        }
    }

    private sealed record Plan(Permutation Order, Machine Machine);

    private sealed record Machine(BoolVector Enabled, RealVector Speeds);

    private sealed record PlanSpace(PermutationSearchSpace Orders, MachineSpace Machines) : ICompositeSearchSpace<Plan>
    {
        public static OrderComponent Order { get; } = new();
        public static MachineComponent Machine { get; } = new();

        public bool Contains(Plan candidate) => Order.Contains(this, candidate) && Machine.Contains(this, candidate);
        public ValueArray<ICandidateInvariant<Plan>> Invariants => [.. Order.Invariants(this), .. Machine.Invariants(this)];
        public IReadOnlyList<ICandidateComponent> Components => [Order, Machine];
        public Plan Compose(ComponentValues<Plan> components) => new(components.Get(Order), components.Get(Machine));

        public sealed record OrderComponent : ICandidateComponent<Plan, PlanSpace, Permutation, PermutationSearchSpace>
        {
            public Permutation Get(Plan plan) => plan.Order;
            public Plan With(Plan plan, Permutation order) => plan with { Order = order };
            public PermutationSearchSpace SearchSpace(PlanSpace searchSpace) => searchSpace.Orders;
        }

        public sealed record MachineComponent : ICandidateComponent<Plan, PlanSpace, Machine, MachineSpace>
        {
            public Machine Get(Plan plan) => plan.Machine;
            public Plan With(Plan plan, Machine machine) => plan with { Machine = machine };
            public MachineSpace SearchSpace(PlanSpace searchSpace) => searchSpace.Machines;
        }
    }

    private sealed record MachineSpace(BoolVectorSearchSpace EnabledMachines, BoundedRealVectorSearchSpace MachineSpeeds) : ICompositeSearchSpace<Machine>
    {
        public static EnabledComponent Enabled { get; } = new();
        public static SpeedsComponent Speeds { get; } = new();

        public bool Contains(Machine candidate) => Enabled.Contains(this, candidate) && Speeds.Contains(this, candidate);
        public ValueArray<ICandidateInvariant<Machine>> Invariants => [.. Enabled.Invariants(this), .. Speeds.Invariants(this)];
        public IReadOnlyList<ICandidateComponent> Components => [Enabled, Speeds];
        public Machine Compose(ComponentValues<Machine> components) => new(components.Get(Enabled), components.Get(Speeds));

        public sealed record EnabledComponent : ICandidateComponent<Machine, MachineSpace, BoolVector, BoolVectorSearchSpace>
        {
            public BoolVector Get(Machine machine) => machine.Enabled;
            public Machine With(Machine machine, BoolVector enabled) => machine with { Enabled = enabled };
            public BoolVectorSearchSpace SearchSpace(MachineSpace searchSpace) => searchSpace.EnabledMachines;
        }

        public sealed record SpeedsComponent : ICandidateComponent<Machine, MachineSpace, RealVector, BoundedRealVectorSearchSpace>
        {
            public RealVector Get(Machine machine) => machine.Speeds;
            public Machine With(Machine machine, RealVector speeds) => machine with { Speeds = speeds };
            public BoundedRealVectorSearchSpace SearchSpace(MachineSpace searchSpace) => searchSpace.MachineSpeeds;
        }
    }

    // Jobs run in order on the enabled machines; faster machines finish sooner but each enabled machine costs.
    private sealed class PlanProblem(int jobs, int machines)
        : Problem<PlanProblem, Plan, PlanSpace>(SingleObjective.Minimize,
            new PlanSpace(new PermutationSearchSpace(jobs), new MachineSpace(new BoolVectorSearchSpace(machines), new BoundedRealVectorSearchSpace(machines, 0.1, 2.0))))
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<Plan> candidates, IRandomNumberGenerator random)
        {
            return [.. candidates.Select(plan => new ObjectiveVector(Cost(plan)))];
        }

        private static double Cost(Plan plan)
        {
            var speed = plan.Machine.Speeds.Where((_, machine) => plan.Machine.Enabled[machine]).Sum();
            var lateness = plan.Order.Select((job, position) => job * position).Sum();
            return (1 + lateness) / (0.1 + speed) + plan.Machine.Enabled.Count(enabled => enabled);
        }
    }

    // Appends one bit, so its output leaves a space of fixed-length bool vectors.
    private sealed record AppendBitMutator : SingleCandidateMutator<BoolVector>, IOperatorContract<BoolVector>
    {
        public bool? Ensures(ICandidateInvariant<BoolVector> invariant) => invariant is BoolVectorLength ? false : null;

        public override BoolVector MutateCandidate(BoolVector parent, IRandomNumberGenerator random) => [.. parent, false];
    }
}
