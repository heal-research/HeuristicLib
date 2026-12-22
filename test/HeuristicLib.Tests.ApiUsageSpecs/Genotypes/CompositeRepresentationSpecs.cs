using System.Collections;
using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Encodings.BoolVectors;
using HEAL.HeuristicLib.Encodings.Composite;
using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Crossovers;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;
using ThiefCandidate = HEAL.HeuristicLib.Encodings.Composite.CompositeCandidate<HEAL.HeuristicLib.Encodings.Permutations.Permutation, HEAL.HeuristicLib.Encodings.BoolVectors.BoolVector>;
using ThiefSpace = HEAL.HeuristicLib.Encodings.Composite.CompositeSearchSpace<HEAL.HeuristicLib.Encodings.Permutations.Permutation, HEAL.HeuristicLib.Encodings.Permutations.PermutationSearchSpace, HEAL.HeuristicLib.Encodings.BoolVectors.BoolVector, HEAL.HeuristicLib.Encodings.BoolVectors.BoolVectorSearchSpace>;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.Genotypes;

public sealed class CompositeRepresentationSpecs
{
    // A composite of two encodings. Each component keeps the operators of its encoding. On(component) puts an operator in
    // the slot of its component, and the composite crossover fills every slot. The mutator changes one component per
    // candidate, so it chooses between two composite mutators that each set one slot and keep the others.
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
            mutator: ChoosePerItemOperator.Create(
                new SwapMutator().On(ThiefSpace.Part1).KeepOthers(),
                new BitFlipMutator().On(ThiefSpace.Part2).KeepOthers()),
            populationSize: 20,
            maximumGenerations: 15);

        var state = algorithm.RunToCompletion(problem, RandomNumberGenerator.Create(3), cancellationToken: TestContext.Current.CancellationToken);

        state.Population.Candidates.ShouldAllBe(candidate => searchSpace.Contains(candidate));
    }

    // One crossed component, with the parent of the others stated where it is used. Others takes a crossover of whole
    // candidates, and the named helpers fill in the common ones.
    [Fact]
    public void PartialCrossover_StatesWhichParentTheOtherComponentsComeFrom()
    {
        var problem = new ThiefProblem(cities: 4, items: 2);
        var mother = new ThiefCandidate([0, 1, 2, 3], [true, true]);
        var father = new ThiefCandidate([0, 1, 2, 3], [false, false]);
        var tours = new OrderCrossover().On(ThiefSpace.Part1);

        Cross(tours.OthersFromFirstParent()).Part2.ShouldBe(mother.Part2);
        Cross(tours.OthersFromSecondParent()).Part2.ShouldBe(father.Part2);
        Cross(tours.Others(new RandomCrossover<ThiefCandidate> { Bias = 1 })).Part2.ShouldBe(mother.Part2);

        ThiefCandidate Cross(IOperator<Crossover, ThiefCandidate> crossover)
        {
            var executor = ResolutionScope.Create().Resolve<ThiefCandidate, ThiefSpace, ThiefProblem>(crossover, problem);
            return executor.Cross([Parents.From(mother, father)], RandomNumberGenerator.Create(0)).Single();
        }
    }

    // An operator on a component runs over the component's search space, so validation checks it against that space and
    // reports it just as it would report the operator on the component alone.
    [Fact]
    public void MixedRepresentation_ValidationChecksEachComponentOperatorAgainstTheSpaceOfItsComponent()
    {
        var searchSpace = new ThiefSpace(new PermutationSearchSpace(6), new BoolVectorSearchSpace(4));
        var lengthChangingMutator = new AppendBitMutator().On(ThiefSpace.Part2).KeepOthers();

        var diagnostic = SearchConfigurationValidation.Validate(lengthChangingMutator, searchSpace).Diagnostics.ShouldHaveSingleItem();

        diagnostic.Path.ShouldBe("Slots[0].Operator");
        diagnostic.Message.ShouldContain($"{nameof(AppendBitMutator)} does not ensure Length(4), which {nameof(BoolVectorSearchSpace)} requires");
    }

    // A composite of the user's own records reads naturally in the problem. Composites nest, and so do the composite
    // operators, with one slot for every component at each level. A slot that keeps the others can also reach into a
    // nested component directly.
    [Fact]
    public void UserDefinedComposite_NamesItsComponentsAndNestsAnotherComposite()
    {
        var problem = new PlanProblem(jobs: 5, machines: 3);

        var algorithm = GeneticAlgorithm.Create(
            creator: CompositeCreator.Create(
                new RandomPermutationCreator().On(PlanSpace.Order),
                CompositeCreator.Create(
                    new RandomBoolVectorCreator().On(MachineSpace.Enabled),
                    new UniformDistributedCreator().On(MachineSpace.Speeds)).On(PlanSpace.Machine)),
            crossover: CompositeCrossover.Create(
                new OrderCrossover().On(PlanSpace.Order),
                CompositeCrossover.Create(
                    new BitUniformCrossover().On(MachineSpace.Enabled),
                    new SinglePointCrossover().On(MachineSpace.Speeds)).On(PlanSpace.Machine)),
            mutator: ChoosePerItemOperator.Create(
                new SwapMutator().On(PlanSpace.Order).KeepOthers(),
                new BitFlipMutator().On(PlanSpace.Machine.Then(MachineSpace.Enabled)).KeepOthers(),
                new GaussianMutator(1.0, 0.2).On(PlanSpace.Machine.Then(MachineSpace.Speeds)).KeepOthers()),
            populationSize: 20,
            maximumGenerations: 15);

        var state = algorithm.RunToCompletion(problem, RandomNumberGenerator.Create(5), cancellationToken: TestContext.Current.CancellationToken);

        state.Population.Candidates.ShouldAllBe(plan => problem.SearchSpace.Contains(plan));
    }

    // Compose is open to any creator, not only to the composite creator of the library. It reads one candidate of a batch
    // whose components were created as one list each.
    [Fact]
    public void UserDefinedComposite_AssemblesCandidatesFromListsOfCreatedComponents()
    {
        var searchSpace = new PlanProblem(jobs: 2, machines: 1).SearchSpace;
        var created = new Dictionary<ICandidateComponent<Plan>, IEnumerable>
        {
            [PlanSpace.Order] = new Permutation[] { [0, 1], [1, 0] },
            [PlanSpace.Machine] = new Machine[] { new([false], [0.5]), new([true], [1.5]) }
        };

        var plans = Enumerable.Range(0, 2).Select(index => searchSpace.Compose(new ComponentValues<Plan>(created, index)));

        plans.ShouldBe([new Plan([0, 1], new Machine([false], [0.5])), new Plan([1, 0], new Machine([true], [1.5]))]);
    }

    // Components are not limited to composites. Some positions of a plain vector are a component too, and the operators
    // on them state what happens to the other positions.
    [Fact]
    public void PlainVector_OperatorsWorkOnSomeOfItsPositions()
    {
        var problem = new PlanProblem(jobs: 2, machines: 4).Component(PlanSpace.Machine.Then(MachineSpace.Speeds));
        var firstTwo = new Positions(Start: 0, Count: 2);
        var mother = new RealVector(0.5, 0.5, 0.5, 0.5);
        var father = new RealVector(1.5, 1.5, 1.5, 1.5);
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken);
        var mutator = scope.Resolve<RealVector, BoundedRealVectorSearchSpace, IProblem<RealVector, BoundedRealVectorSearchSpace>>(new GaussianMutator(1.0, 0.1).On(firstTwo).KeepOthers(), problem);
        var crossover = scope.Resolve<RealVector, BoundedRealVectorSearchSpace, IProblem<RealVector, BoundedRealVectorSearchSpace>>(SelectSecondParentCrossover<RealVector>.Instance.On(firstTwo).OthersFromFirstParent(), problem);

        var mutated = mutator.Mutate([mother], RandomNumberGenerator.Create(0)).ShouldHaveSingleItem();
        var child = crossover.Cross([Parents.From(mother, father)], RandomNumberGenerator.Create(0)).ShouldHaveSingleItem();

        mutated.Take(2).ShouldNotContain(0.5);
        mutated.Skip(2).ShouldBe([0.5, 0.5]);
        child.ShouldBe(new RealVector(1.5, 1.5, 0.5, 0.5));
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
        var bestPacking = Best(packings.RunToCompletion(packingProblem, RandomNumberGenerator.Create(7), cancellationToken: TestContext.Current.CancellationToken).Population, problem.Objective);

        var improved = start with { Part2 = bestPacking.Candidate };
        ThiefProblem.Score(improved).ShouldBeGreaterThanOrEqualTo(ThiefProblem.Score(start));
        bestPacking.ObjectiveVector[0].ShouldBe(ThiefProblem.Score(improved));
    }

    private static EvaluatedCandidate<TCandidate> Best<TCandidate>(Population<TCandidate> population, ObjectiveDirections objective)
    {
        return population.EvaluatedCandidates.MinBy(candidate => candidate.ObjectiveVector, objective.GetRequiredTotalOrder())!;
    }

    // Cities lie on a line. Carrying items earns their profit, and each carried unit of weight makes every step dearer.
    private sealed class ThiefProblem(int cities, int items)
        : Problem<ThiefProblem, ThiefCandidate, ThiefSpace>(SingleObjective.Maximize, new ThiefSpace(new PermutationSearchSpace(cities), new BoolVectorSearchSpace(items)))
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<ThiefCandidate> candidates, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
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

    private sealed record Positions(int Start, int Count) : ICandidateComponent<RealVector, BoundedRealVectorSearchSpace, RealVector, BoundedRealVectorSearchSpace>
    {
        private IEnumerable<int> Indices => Enumerable.Range(Start, Count);

        public RealVector Get(RealVector vector) => new(Indices.Select(index => vector[index]));
        public RealVector With(RealVector vector, RealVector values) => new(vector.Select((value, index) => index >= Start && index < Start + Count ? values[index - Start] : value));
        public BoundedRealVectorSearchSpace SearchSpace(BoundedRealVectorSearchSpace searchSpace) => new(Count, new RealVector(Indices.Select(searchSpace.GetMinimum)), new RealVector(Indices.Select(searchSpace.GetMaximum)));
    }

    private sealed record Plan(Permutation Order, Machine Machine);

    private sealed record Machine(BoolVector Enabled, RealVector Speeds);

    private sealed record PlanSpace(PermutationSearchSpace Orders, MachineSpace Machines) : ICompositeSearchSpace<Plan>
    {
        public static OrderComponent Order { get; } = new();
        public static MachineComponent Machine { get; } = new();

        public bool Contains(Plan candidate) => Order.Contains(this, candidate) && Machine.Contains(this, candidate);
        public ValueArray<ICandidateInvariant<Plan>> Invariants => [.. Order.Invariants(this), .. Machine.Invariants(this)];
        public IReadOnlyList<ICandidateComponent<Plan>> Components => [Order, Machine];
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
        public IReadOnlyList<ICandidateComponent<Machine>> Components => [Enabled, Speeds];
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
        public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<Plan> candidates, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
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
