using HEAL.HeuristicLib.Encodings.BoolVectors;
using HEAL.HeuristicLib.Encodings.Composite;
using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Operators.Creators;
using HEAL.HeuristicLib.Operators.Crossovers;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.SearchSpaces;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;
using Thief = HEAL.HeuristicLib.Encodings.Composite.CompositeCandidate<HEAL.HeuristicLib.Encodings.Permutations.Permutation, HEAL.HeuristicLib.Encodings.BoolVectors.BoolVector>;
using ThiefSpace = HEAL.HeuristicLib.Encodings.Composite.CompositeSearchSpace<HEAL.HeuristicLib.Encodings.Permutations.Permutation, HEAL.HeuristicLib.Encodings.Permutations.PermutationSearchSpace, HEAL.HeuristicLib.Encodings.BoolVectors.BoolVector, HEAL.HeuristicLib.Encodings.BoolVectors.BoolVectorSearchSpace>;
using Twins = HEAL.HeuristicLib.Encodings.Composite.CompositeCandidate<HEAL.HeuristicLib.Encodings.BoolVectors.BoolVector, HEAL.HeuristicLib.Encodings.BoolVectors.BoolVector>;
using TwinsSpace = HEAL.HeuristicLib.Encodings.Composite.CompositeSearchSpace<HEAL.HeuristicLib.Encodings.BoolVectors.BoolVector, HEAL.HeuristicLib.Encodings.BoolVectors.BoolVectorSearchSpace, HEAL.HeuristicLib.Encodings.BoolVectors.BoolVector, HEAL.HeuristicLib.Encodings.BoolVectors.BoolVectorSearchSpace>;

namespace HEAL.HeuristicLib.Tests.Experimental.Encodings.Composite;

public class CompositeOperatorTests
{
    private static readonly ThiefSpace.FirstComponent Tour = ThiefSpace.Part1;
    private static readonly ThiefSpace.SecondComponent Packing = ThiefSpace.Part2;

    private static readonly ThiefSpace Space = new(new PermutationSearchSpace(3), new BoolVectorSearchSpace(2));
    private static readonly UnevaluatedProblem<Thief, ThiefSpace> Problem = new(Space);
    private static readonly Thief First = new([0, 1, 2], [true, true]);

    // Two components of one type, long enough that independent random bits coincide with negligible probability.
    private static readonly TwinsSpace TwinsSearchSpace = new(new BoolVectorSearchSpace(64), new BoolVectorSearchSpace(64));
    private static readonly UnevaluatedProblem<Twins, TwinsSpace> TwinsProblem = new(TwinsSearchSpace);
    private static readonly BoolVector NoBits = new(Enumerable.Repeat(false, 64));
    private static readonly Thief Second = new([2, 1, 0], [false, false]);

    [Fact]
    public void CompositeCrossover_CrossesEveryComponentOfTheParents()
    {
        var crossover = CompositeCrossover.Create(new TakeSecondParent<Permutation>().On(Tour), new TakeSecondParent<BoolVector>().On(Packing));

        CrossFirstWithSecond(crossover).ShouldBe(Second);
    }

    [Fact]
    public void CompositeCrossover_KeepsTheFirstParentsComponentWithAFirstParentCrossoverOnIt()
    {
        var crossover = CompositeCrossover.Create(SelectFirstParentCrossover<Permutation>.Instance.On(Tour), new TakeSecondParent<BoolVector>().On(Packing));

        var child = CrossFirstWithSecond(crossover);

        Tour.Get(child).ShouldBe(Tour.Get(First));
        Packing.Get(child).ShouldBe(Packing.Get(Second));
    }

    [Fact]
    public void CompositeCrossover_RejectsAComponentWithoutACrossoverWhenBuilt()
    {
        var crossover = CompositeCrossover.Create(new TakeSecondParent<BoolVector>().On(Packing));

        Should.Throw<InvalidOperationException>(() => CrossFirstWithSecond(crossover)).Message.ShouldContain(Tour.Name);
    }

    [Fact]
    public void CompositeCrossover_RejectsTwoCrossoversOfOneComponentWhenBuilt()
    {
        var crossover = CompositeCrossover.Create(new TakeSecondParent<Permutation>().On(Tour), new TakeSecondParent<Permutation>().On(Tour));

        Should.Throw<InvalidOperationException>(() => CrossFirstWithSecond(crossover)).Message.ShouldContain(Tour.Name);
    }

    [Fact]
    public void CompositeMutator_MutatesEveryComponentOfTheParents()
    {
        var mutator = CompositeMutator.Create(new Replacing<Permutation>([2, 1, 0]).On(Tour), new Replacing<BoolVector>([false, false]).On(Packing));

        MutateFirst(mutator).ShouldBe(Second);
    }

    // Each operator works on its own component only, so the order of the operators does not matter.
    [Fact]
    public void CompositeOperators_GiveTheSameResultInAnyOrder()
    {
        var mutator = CompositeMutator.Create(new Replacing<BoolVector>([false, false]).On(Packing), new Replacing<Permutation>([2, 1, 0]).On(Tour));
        var crossover = CompositeCrossover.Create(new TakeSecondParent<BoolVector>().On(Packing), new TakeSecondParent<Permutation>().On(Tour));

        MutateFirst(mutator).ShouldBe(Second);
        CrossFirstWithSecond(crossover).ShouldBe(Second);
    }

    // Reversed results or one value for the whole batch would go unnoticed with a single candidate.
    [Fact]
    public void CompositeOperators_KeepTheResultsOfABatchWithTheirCandidates()
    {
        Thief[] candidates = [new([0, 1, 2], [true, false]), new([1, 2, 0], [false, false]), new([2, 0, 1], [true, true])];
        Thief[] mutated = [new([2, 1, 0], [false, true]), new([0, 2, 1], [true, true]), new([1, 0, 2], [false, false])];
        var scope = ResolutionScope.Create();
        var mutator = scope.Resolve<Thief, ThiefSpace, IProblem<Thief, ThiefSpace>>(Space.CombineMutators(new Reversing(), new Flipping()), Problem);
        var crossover = scope.Resolve<Thief, ThiefSpace, IProblem<Thief, ThiefSpace>>(Space.CombineCrossovers(new TakeSecondParent<Permutation>(), new TakeSecondParent<BoolVector>()), Problem);
        var creator = scope.Resolve<Thief, ThiefSpace, IProblem<Thief, ThiefSpace>>(
            Space.CombineCreators(new Listing<Permutation>([.. candidates.Select(Tour.Get)]), new Listing<BoolVector>([.. candidates.Select(Packing.Get)])), Problem);

        mutator.Mutate(candidates, RandomNumberGenerator.Create(0)).ShouldBe(mutated);
        crossover.Cross([.. candidates.Zip(mutated, Parents.From)], RandomNumberGenerator.Create(0)).ShouldBe(mutated);
        creator.Create(3, RandomNumberGenerator.Create(0)).ShouldBe(candidates);
    }

    // The bases of the component operators are open: an author's own component operators work beside those from On.
    [Fact]
    public void CompositeOperators_AcceptComponentOperatorsOfAnotherAuthor()
    {
        MutateFirst(CompositeMutator.Create(new ClearPacking(), new Replacing<Permutation>([2, 1, 0]).On(Tour))).ShouldBe(Second);
        CrossFirstWithSecond(CompositeCrossover.Create(new TakeSecondPacking(), new TakeSecondParent<Permutation>().On(Tour))).ShouldBe(Second);
    }

    [Fact]
    public void CompositeOperators_AcceptAWrappedOperatorOnAComponent()
    {
        var mutator = CompositeMutator.Create(new Replacing<Permutation>([2, 1, 0]).Named("tour").On(Tour), new Replacing<BoolVector>([false, false]).On(Packing));
        var crossover = CompositeCrossover.Create(new TakeSecondParent<Permutation>().Named("tour").On(Tour), new TakeSecondParent<BoolVector>().On(Packing));

        MutateFirst(mutator).ShouldBe(Second);
        CrossFirstWithSecond(crossover).ShouldBe(Second);
    }

    [Fact]
    public void CompositeMutator_LeavesAComponentWithANoChangeMutatorOnItUnchanged()
    {
        var mutator = CompositeMutator.Create(NoChangeMutator<Permutation>.Instance.On(Tour), new Replacing<BoolVector>([false, false]).On(Packing));

        MutateFirst(mutator).ShouldBe(First with { Part2 = Second.Part2 });
    }

    [Fact]
    public void CompositeMutator_RejectsAComponentWithoutAMutatorWhenBuilt()
    {
        var mutator = CompositeMutator.Create(new Replacing<BoolVector>([false, false]).On(Packing));

        Should.Throw<InvalidOperationException>(() => MutateFirst(mutator)).Message.ShouldContain(Tour.Name);
    }

    [Fact]
    public void CompositeMutator_RejectsAMutatorOfAComponentTheSearchSpaceDoesNotComposeWhenBuilt()
    {
        var mutator = CompositeMutator.Create(new Replacing<Permutation>([2, 1, 0]).On(Tour), new Replacing<BoolVector>([false, false]).On(Packing), new Replacing<Permutation>([1, 0, 2]).On(new Order()));

        Should.Throw<InvalidOperationException>(() => MutateFirst(mutator)).Message.ShouldContain(nameof(Order));
    }

    [Fact]
    public void CompositeMutator_RejectsTwoMutatorsOfOneComponentWhenBuilt()
    {
        var mutator = CompositeMutator.Create(new Replacing<Permutation>([2, 1, 0]).On(Tour), new Replacing<Permutation>([1, 0, 2]).On(Tour));

        Should.Throw<InvalidOperationException>(() => MutateFirst(mutator)).Message.ShouldContain(Tour.Name);
    }

    [Fact]
    public void CombineMutators_IsACompositeMutatorOfBothComponents()
    {
        var mutator = Space.CombineMutators(new Replacing<Permutation>([2, 1, 0]), new Replacing<BoolVector>([false, false]));

        mutator.ShouldBe(CompositeMutator.Create(new Replacing<Permutation>([2, 1, 0]).On(Tour), new Replacing<BoolVector>([false, false]).On(Packing)));
        MutateFirst(mutator).ShouldBe(Second);
    }

    [Fact]
    public void Validation_ChecksEachComponentCrossoverAgainstTheSearchSpaceOfItsComponent()
    {
        var crossover = CompositeCrossover.Create(new TakeSecondParent<Permutation>().On(Tour), new LengthChanging().On(Packing));

        var diagnostic = SearchConfigurationValidation.Validate(crossover, Space).Diagnostics.ShouldHaveSingleItem();

        diagnostic.Path.ShouldEndWith(nameof(ComponentCrossover<,,,>.Crossover));
        diagnostic.Message.ShouldContain(nameof(LengthChanging));
        diagnostic.Message.ShouldContain(nameof(BoolVectorSearchSpace));
    }

    [Fact]
    public void CompositeCreator_RejectsTwoCreatorsOfOneComponentWhenBuilt()
    {
        var creator = CompositeCreator.Create(new RandomPermutationCreator().On(Tour), new RandomPermutationCreator().On(Tour), new RandomBoolVectorCreator().On(Packing));

        Should.Throw<InvalidOperationException>(() => Build(creator)).Message.ShouldContain(Tour.Name);
    }

    [Fact]
    public void CompositeCreator_RejectsAComponentWithoutACreatorBeforeCreating()
    {
        var creator = CompositeCreator.Create(new RandomPermutationCreator().On(Tour));

        Should.Throw<InvalidOperationException>(() => Build(creator)).Message.ShouldContain(Packing.Name);
    }

    [Fact]
    public void CompositeCreator_RejectsACreatorOfAComponentTheSearchSpaceDoesNotCompose()
    {
        var creator = CompositeCreator.Create(new RandomPermutationCreator().On(Tour), new RandomBoolVectorCreator().On(Packing), new RandomPermutationCreator().On(new Order()));

        Should.Throw<InvalidOperationException>(() => Build(creator)).Message.ShouldContain(nameof(Order));
    }

    // Validation lists everything wrong with the composite operators, so nothing needs to be built to find it.
    [Fact]
    public void Validation_ReportsComponentsThatDoNotHaveExactlyOneOperator()
    {
        var tourMutator = new Replacing<Permutation>([2, 1, 0]);
        var mutator = CompositeMutator.Create(tourMutator.On(Tour), tourMutator.On(Tour), tourMutator.On(new Order()));

        Messages(mutator).ShouldBe([
            "ComponentMutators: must hold only one mutator per component, but holds several for Part1",
            "ComponentMutators: must hold a mutator for every component of the search space, but holds none for Part2",
            "ComponentMutators: must hold a mutator only for components the search space lists, but holds one for Order"
        ]);
        Messages(CompositeCrossover.Create(new TakeSecondParent<Permutation>().On(Tour))).ShouldHaveSingleItem().ShouldStartWith("ComponentCrossovers: must hold a crossover for every component");
        Messages(CompositeCreator.Create(new RandomPermutationCreator().On(Tour))).ShouldHaveSingleItem().ShouldStartWith("ComponentCreators: must hold a creator for every component");

        static IEnumerable<string> Messages(IConfigurationNode configuration)
        {
            return SearchConfigurationValidation.Validate(configuration, Space).Diagnostics.Select(diagnostic => diagnostic.ToString());
        }
    }

    // Two operators for one component are wrong in every search space, so they are reported where none is known.
    [Fact]
    public void Validation_ReportsARepeatedComponentWithoutASearchSpace()
    {
        var tourMutator = new Replacing<Permutation>([2, 1, 0]);

        var report = SearchConfigurationValidation.Validate(new OnAnotherProblem(CompositeMutator.Create(tourMutator.On(Tour), tourMutator.On(Tour))), Space);

        report.Diagnostics.ShouldHaveSingleItem().ToString().ShouldBe("Child.ComponentMutators: must hold only one mutator per component, but holds several for Part1");
    }

    // Two components of one type with equal operators draw from separate streams. With one shared stream, every operator
    // that forks its items by position would give both components the same values.
    [Fact]
    public void CompositeCreator_GivesEachComponentItsOwnRandomStream()
    {
        var creator = TwinsSearchSpace.CombineCreators(new RandomBoolVectorCreator(), new RandomBoolVectorCreator());

        var executor = ResolutionScope.Create().Resolve<Twins, TwinsSpace, IProblem<Twins, TwinsSpace>>(creator, TwinsProblem);

        var twins = executor.Create(1, RandomNumberGenerator.Create(0)).ShouldHaveSingleItem();

        twins.Part1.ShouldNotBe(twins.Part2);
    }

    [Fact]
    public void CompositeCrossover_GivesEachComponentItsOwnRandomStream()
    {
        var crossover = TwinsSearchSpace.CombineCrossovers(new RandomBitsCrossover(), new RandomBitsCrossover());
        var executor = ResolutionScope.Create().Resolve<Twins, TwinsSpace, IProblem<Twins, TwinsSpace>>(crossover, TwinsProblem);
        var parent = new Twins(NoBits, NoBits);

        var twins = executor.Cross([Parents.From(parent, parent)], RandomNumberGenerator.Create(0)).ShouldHaveSingleItem();

        twins.Part1.ShouldNotBe(twins.Part2);
    }

    [Fact]
    public void CompositeMutator_GivesEachComponentItsOwnRandomStream()
    {
        var mutator = TwinsSearchSpace.CombineMutators(new RandomBitsMutator(), new RandomBitsMutator());

        var executor = ResolutionScope.Create().Resolve<Twins, TwinsSpace, IProblem<Twins, TwinsSpace>>(mutator, TwinsProblem);

        var twins = executor.Mutate([new Twins(NoBits, NoBits)], RandomNumberGenerator.Create(0)).ShouldHaveSingleItem();

        twins.Part1.ShouldNotBe(twins.Part2);
    }

    [Fact]
    public void ComponentMutator_RejectsAMutatorThatReturnsAnotherNumberOfCandidates()
    {
        var mutator = new DroppingMutator<BoolVector>().On(Packing);

        Should.Throw<InvalidOperationException>(() => MutateFirst(mutator)).Message.ShouldContain(Packing.Name);
    }

    [Fact]
    public void ComponentCrossover_RejectsACrossoverThatReturnsAnotherNumberOfChildren()
    {
        var crossover = new DroppingCrossover<BoolVector>().On(Packing);

        Should.Throw<InvalidOperationException>(() => CrossFirstWithSecond(crossover)).Message.ShouldContain(Packing.Name);
    }

    // Component operators are open to other implementations than the lifted ones, which check their own counts.
    [Fact]
    public void CompositeOperators_RejectAComponentOperatorThatReturnsAnotherNumberOfCandidates()
    {
        var mutator = CompositeMutator.Create(new Replacing<Permutation>([2, 1, 0]).On(Tour), new DroppingPackingMutator());
        var crossover = CompositeCrossover.Create(new DroppingPackingCrossover(), new TakeSecondParent<Permutation>().On(Tour));

        Should.Throw<InvalidOperationException>(() => MutateFirst(mutator)).Message.ShouldContain(Packing.Name);
        Should.Throw<InvalidOperationException>(() => CrossFirstWithSecond(crossover)).Message.ShouldContain(Packing.Name);
    }

    [Fact]
    public void CompositeCreator_RejectsACreatorThatReturnsAnotherNumberOfValues()
    {
        var creator = CompositeCreator.Create(new RandomPermutationCreator().On(Tour), new DroppingCreator<BoolVector>().On(Packing));

        Should.Throw<InvalidOperationException>(() => Build(creator).Create(1, RandomNumberGenerator.Create(0))).Message.ShouldContain(Packing.Name);
    }

    private static Thief CrossFirstWithSecond(IOperator<Crossover, Thief> crossover)
    {
        var executor = ResolutionScope.Create().Resolve<Thief, ThiefSpace, IProblem<Thief, ThiefSpace>>(crossover, Problem);
        return executor.Cross([Parents.From(First, Second)], RandomNumberGenerator.Create(0)).ShouldHaveSingleItem();
    }

    private static Thief MutateFirst(IOperator<Mutation, Thief> mutator)
    {
        var executor = ResolutionScope.Create().Resolve<Thief, ThiefSpace, IProblem<Thief, ThiefSpace>>(mutator, Problem);
        return executor.Mutate([First], RandomNumberGenerator.Create(0)).ShouldHaveSingleItem();
    }

    private static ICreationExecutor<Thief> Build(IOperator<Creation, Thief> creator)
    {
        return ResolutionScope.Create().Resolve<Thief, ThiefSpace, IProblem<Thief, ThiefSpace>>(creator, Problem);
    }

    // A second view of the tour, which the search space does not compose.
    private sealed record Order : ICandidateComponent<Thief, ThiefSpace, Permutation, PermutationSearchSpace>
    {
        public Permutation Get(Thief composite) => composite.Part1;

        public Thief With(Thief composite, Permutation component) => composite with { Part1 = component };

        public PermutationSearchSpace SearchSpace(ThiefSpace searchSpace) => searchSpace.SearchSpace1;
    }

    private sealed record OnAnotherProblem(IOperator<Mutation, Thief> Child) : IConfigurationNode
    {
        public static Parameter<OnAnotherProblem, IOperator<Mutation, Thief>> ChildParameter { get; } =
            new(nameof(Child), static owner => owner.Child, static (owner, value) => owner with { Child = value }) { ChildExecution = static execution => execution };

        public IReadOnlyList<IParameter> GetParameters() => [ChildParameter];
    }

    private sealed record Replacing<TCandidate>(TCandidate Replacement) : SingleCandidateMutator<TCandidate>
    {
        public override TCandidate MutateCandidate(TCandidate parent, IRandomNumberGenerator random) => Replacement;
    }

    // Replaces a vector with random bits from the stream its item receives.
    private sealed record RandomBitsMutator : SingleCandidateMutator<BoolVector>
    {
        public override BoolVector MutateCandidate(BoolVector parent, IRandomNumberGenerator random) => RandomBits(parent.Count, random);
    }

    private sealed record RandomBitsCrossover : SingleCandidateCrossover<BoolVector>
    {
        public override BoolVector CrossParents(Parents<BoolVector> parents, IRandomNumberGenerator random) => RandomBits(parents.Parent1.Count, random);
    }

    private static BoolVector RandomBits(int length, IRandomNumberGenerator random) => new(Enumerable.Range(0, length).Select(_ => random.NextDouble() < 0.5));

    // Returns no results, whatever it receives.
    private sealed record DroppingMutator<TCandidate> : StatelessMutator<TCandidate>
    {
        public override IReadOnlyList<TCandidate> Mutate(IReadOnlyList<TCandidate> parents, IRandomNumberGenerator random) => [];
    }

    private sealed record DroppingCrossover<TCandidate> : StatelessCrossover<TCandidate>
    {
        public override IReadOnlyList<TCandidate> Cross(IReadOnlyList<Parents<TCandidate>> parents, IRandomNumberGenerator random) => [];
    }

    private sealed record Reversing : SingleCandidateMutator<Permutation>
    {
        public override Permutation MutateCandidate(Permutation parent, IRandomNumberGenerator random) => new(parent.Reverse());
    }

    private sealed record Flipping : SingleCandidateMutator<BoolVector>
    {
        public override BoolVector MutateCandidate(BoolVector parent, IRandomNumberGenerator random) => new(parent.Select(bit => !bit));
    }

    private sealed record Listing<TCandidate>(ValueArray<TCandidate> Values) : StatelessCreator<TCandidate>
    {
        public override IReadOnlyList<TCandidate> Create(int count, IRandomNumberGenerator random) => [.. Values.Take(count)];
    }

    private sealed record ClearPacking : ComponentMutator<Thief, ThiefSpace>
    {
        public override ICandidateComponent MutatedComponent => Packing;

        protected override IMutationExecutor<Thief> CreateExecutor<TSearchState>(ResolutionScope<Thief, ThiefSpace, IProblem<Thief, ThiefSpace>, TSearchState> scope) => new Executor();

        private sealed class Executor : MutationExecutor<Thief>
        {
            public override IReadOnlyList<Thief> Mutate(IReadOnlyList<Thief> parents, IRandomNumberGenerator random) => [.. parents.Select(parent => parent with { Part2 = [false, false] })];
        }
    }

    private sealed record TakeSecondPacking : ComponentCrossover<Thief, ThiefSpace>
    {
        public override ICandidateComponent CrossedComponent => Packing;

        protected override ICrossoverExecutor<Thief> CreateExecutor<TSearchState>(ResolutionScope<Thief, ThiefSpace, IProblem<Thief, ThiefSpace>, TSearchState> scope) => new Executor();

        private sealed class Executor : CrossoverExecutor<Thief>
        {
            public override IReadOnlyList<Thief> Cross(IReadOnlyList<Parents<Thief>> parents, IRandomNumberGenerator random) => [.. parents.Select(pair => pair.Parent1 with { Part2 = pair.Parent2.Part2 })];
        }
    }

    private sealed record DroppingPackingMutator : ComponentMutator<Thief, ThiefSpace>
    {
        public override ICandidateComponent MutatedComponent => Packing;

        protected override IMutationExecutor<Thief> CreateExecutor<TSearchState>(ResolutionScope<Thief, ThiefSpace, IProblem<Thief, ThiefSpace>, TSearchState> scope) => new Executor();

        private sealed class Executor : MutationExecutor<Thief>
        {
            public override IReadOnlyList<Thief> Mutate(IReadOnlyList<Thief> parents, IRandomNumberGenerator random) => [];
        }
    }

    private sealed record DroppingPackingCrossover : ComponentCrossover<Thief, ThiefSpace>
    {
        public override ICandidateComponent CrossedComponent => Packing;

        protected override ICrossoverExecutor<Thief> CreateExecutor<TSearchState>(ResolutionScope<Thief, ThiefSpace, IProblem<Thief, ThiefSpace>, TSearchState> scope) => new Executor();

        private sealed class Executor : CrossoverExecutor<Thief>
        {
            public override IReadOnlyList<Thief> Cross(IReadOnlyList<Parents<Thief>> parents, IRandomNumberGenerator random) => [];
        }
    }

    private sealed record DroppingCreator<TCandidate> : StatelessCreator<TCandidate>
    {
        public override IReadOnlyList<TCandidate> Create(int count, IRandomNumberGenerator random) => [];
    }

    private sealed record TakeSecondParent<TCandidate> : SingleCandidateCrossover<TCandidate>
    {
        public override TCandidate CrossParents(Parents<TCandidate> parents, IRandomNumberGenerator random) => parents.Parent2;
    }

    // Promises nothing about the length of what it returns.
    private sealed record LengthChanging : SingleCandidateCrossover<BoolVector>, IOperatorContract<BoolVector>
    {
        public bool? Ensures(ICandidateInvariant<BoolVector> invariant)
        {
            return invariant is BoolVectorLength ? false : null;
        }

        public override BoolVector CrossParents(Parents<BoolVector> parents, IRandomNumberGenerator random) => parents.Parent1;
    }
}
