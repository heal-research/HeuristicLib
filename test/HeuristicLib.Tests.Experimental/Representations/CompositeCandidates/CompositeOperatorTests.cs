using HEAL.HeuristicLib.BoolVectors;
using HEAL.HeuristicLib.Permutations;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;
using Thief = HEAL.HeuristicLib.CompositeCandidates.CompositeCandidate<HEAL.HeuristicLib.Permutations.Permutation, HEAL.HeuristicLib.BoolVectors.BoolVector>;
using ThiefSpace = HEAL.HeuristicLib.CompositeCandidates.CompositeSearchSpace<HEAL.HeuristicLib.Permutations.Permutation, HEAL.HeuristicLib.Permutations.PermutationSearchSpace, HEAL.HeuristicLib.BoolVectors.BoolVector, HEAL.HeuristicLib.BoolVectors.BoolVectorSearchSpace>;
using Triplet = HEAL.HeuristicLib.CompositeCandidates.CompositeCandidate<HEAL.HeuristicLib.Permutations.Permutation, HEAL.HeuristicLib.BoolVectors.BoolVector, HEAL.HeuristicLib.Permutations.Permutation>;
using TripletSpace = HEAL.HeuristicLib.CompositeCandidates.CompositeSearchSpace<HEAL.HeuristicLib.Permutations.Permutation, HEAL.HeuristicLib.Permutations.PermutationSearchSpace, HEAL.HeuristicLib.BoolVectors.BoolVector, HEAL.HeuristicLib.BoolVectors.BoolVectorSearchSpace, HEAL.HeuristicLib.Permutations.Permutation, HEAL.HeuristicLib.Permutations.PermutationSearchSpace>;
using Twins = HEAL.HeuristicLib.CompositeCandidates.CompositeCandidate<HEAL.HeuristicLib.BoolVectors.BoolVector, HEAL.HeuristicLib.BoolVectors.BoolVector>;
using TwinsSpace = HEAL.HeuristicLib.CompositeCandidates.CompositeSearchSpace<HEAL.HeuristicLib.BoolVectors.BoolVector, HEAL.HeuristicLib.BoolVectors.BoolVectorSearchSpace, HEAL.HeuristicLib.BoolVectors.BoolVector, HEAL.HeuristicLib.BoolVectors.BoolVectorSearchSpace>;

namespace HEAL.HeuristicLib.Tests.Experimental.CompositeCandidates;

public class CompositeOperatorTests
{
    private static readonly ICandidateComponent<Thief, ThiefSpace, Permutation, PermutationSearchSpace> Tour = ThiefSpace.Part1;
    private static readonly ICandidateComponent<Thief, ThiefSpace, BoolVector, BoolVectorSearchSpace> Packing = ThiefSpace.Part2;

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

    // The search space of a plain vector lists no components, so nothing shows whether the slots cover the whole vector.
    [Fact]
    public void CompositeOperators_OfAPlainVectorNeedAnOperatorForTheOthers()
    {
        var searchSpace = new BoolVectorSearchSpace(3);
        var mutator = CompositeMutator.Create(new Flipping().On(new LeadingBits(2)));
        var crossover = CompositeCrossover.Create(new TakeSecondParent<BoolVector>().On(new LeadingBits(2)));

        SearchConfigurationValidation.Validate(mutator, searchSpace).Diagnostics.ShouldHaveSingleItem().ToString().ShouldContain("Others");
        SearchConfigurationValidation.Validate(crossover, searchSpace).Diagnostics.ShouldHaveSingleItem().ToString().ShouldContain("Others");
        SearchConfigurationValidation.Validate(mutator.KeepOthers(), searchSpace).Diagnostics.ShouldBeEmpty();
        SearchConfigurationValidation.Validate(crossover.OthersFromFirstParent(), searchSpace).Diagnostics.ShouldBeEmpty();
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
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken);
        var mutator = scope.Resolve<Thief, ThiefSpace, IProblem<Thief, ThiefSpace>>(Space.CombineMutators(new Reversing(), new Flipping()), Problem);
        var crossover = scope.Resolve<Thief, ThiefSpace, IProblem<Thief, ThiefSpace>>(Space.CombineCrossovers(new TakeSecondParent<Permutation>(), new TakeSecondParent<BoolVector>()), Problem);
        var creator = scope.Resolve<Thief, ThiefSpace, IProblem<Thief, ThiefSpace>>(
            Space.CombineCreators(new Listing<Permutation>([.. candidates.Select(Tour.Get)]), new Listing<BoolVector>([.. candidates.Select(Packing.Get)])), Problem);

        mutator.Mutate(candidates, RandomNumberGenerator.Create(0)).ShouldBe(mutated);
        crossover.Cross([.. candidates.Zip(mutated, Parents.From)], RandomNumberGenerator.Create(0)).ShouldBe(mutated);
        creator.Create(3, RandomNumberGenerator.Create(0)).ShouldBe(candidates);
    }

    [Fact]
    public void CompositeOperators_AcceptAWrappedOperatorOnAComponent()
    {
        var mutator = CompositeMutator.Create(new Replacing<Permutation>([2, 1, 0]).Named("tour").On(Tour), new Replacing<BoolVector>([false, false]).On(Packing));
        var crossover = CompositeCrossover.Create(new TakeSecondParent<Permutation>().Named("tour").On(Tour), new TakeSecondParent<BoolVector>().On(Packing));

        MutateFirst(mutator).ShouldBe(Second);
        CrossFirstWithSecond(crossover).ShouldBe(Second);
    }

    // A slot is no mutator, so wrapping every mutator of whole candidates leaves the slots in place.
    [Fact]
    public void Substitution_WrapsTheCompositeMutatorAndTheMutatorsInItsSlots()
    {
        var mutator = CompositeMutator.Create(new Replacing<Permutation>([2, 1, 0]).On(Tour), new Replacing<BoolVector>([false, false]).On(Packing));

        var wrapped = ((IOperator<Mutation, Thief>)mutator).Substitute(
            Substitution.Of<IOperator<Mutation, Thief>>(static whole => whole.Named("whole")),
            Substitution.Of<IOperator<Mutation, Permutation>>(static tour => tour.Named("tour")));

        wrapped.ShouldBe(CompositeMutator.Create(new Replacing<Permutation>([2, 1, 0]).Named("tour").On(Tour), new Replacing<BoolVector>([false, false]).On(Packing)).Named("whole"));
        MutateFirst(wrapped).ShouldBe(Second);
    }

    [Fact]
    public void CompositeMutator_LeavesAComponentWithANoChangeOperatorOnItUnchanged()
    {
        var mutator = CompositeMutator.Create(NoChangeOperator<Mutation, Permutation>.Instance.On(Tour), new Replacing<BoolVector>([false, false]).On(Packing));

        MutateFirst(mutator).ShouldBe(First with { Part2 = Second.Part2 });
    }

    [Fact]
    public void KeepOthers_LeavesTheComponentsWithoutASlotUnchanged()
    {
        var mutator = new Replacing<BoolVector>([false, false]).On(Packing).KeepOthers();

        MutateFirst(mutator).ShouldBe(First with { Part2 = Second.Part2 });
    }

    [Fact]
    public void OthersFromFirstParent_TakesTheComponentsWithoutASlotFromTheFirstParent()
    {
        var crossover = new TakeSecondParent<BoolVector>().On(Packing).OthersFromFirstParent();

        CrossFirstWithSecond(crossover).ShouldBe(First with { Part2 = Second.Part2 });
    }

    [Fact]
    public void OthersFromSecondParent_TakesTheComponentsWithoutASlotFromTheSecondParent()
    {
        var crossover = SelectFirstParentCrossover<BoolVector>.Instance.On(Packing).OthersFromSecondParent();

        CrossFirstWithSecond(crossover).ShouldBe(Second with { Part2 = First.Part2 });
    }

    // A batch long enough that only one of the two parents is chosen with negligible probability.
    [Fact]
    public void OthersFromRandomParent_TakesTheComponentsWithoutASlotFromEitherParent()
    {
        var crossover = new TakeSecondParent<BoolVector>().On(Packing).OthersFromRandomParent();
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<Thief, ThiefSpace, IProblem<Thief, ThiefSpace>>(crossover, Problem);

        var children = executor.Cross([.. Enumerable.Repeat(Parents.From(First, Second), 64)], RandomNumberGenerator.Create(0));

        children.ShouldAllBe(child => child.Part2.Equals(Second.Part2));
        children.Select(Tour.Get).Distinct().ShouldBe([First.Part1, Second.Part1], ignoreOrder: true);
    }

    // The operator that supplies the others is an ordinary operator of whole candidates, and the slot wins on its component.
    [Fact]
    public void Others_TakesTheComponentsWithoutASlotFromTheResultOfAWholeCandidateOperator()
    {
        var whole = new Thief([1, 0, 2], [true, false]);
        var mutator = new Replacing<BoolVector>([false, false]).On(Packing).Others(new Replacing<Thief>(whole));
        var crossover = new TakeSecondParent<BoolVector>().On(Packing).Others(new TakeSecondParent<Thief>());

        MutateFirst(mutator).ShouldBe(whole with { Part2 = [false, false] });
        CrossFirstWithSecond(crossover).ShouldBe(Second);
    }

    // The slot and the operator that supplies the others choose a parent independently. With one shared stream they would
    // always choose the same one, and only copies of whole parents would come out.
    [Fact]
    public void CompositeCrossover_GivesTheOthersCrossoverItsOwnRandomStream()
    {
        var crossover = new RandomCrossover<Permutation>().On(Tour).OthersFromRandomParent();
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<Thief, ThiefSpace, IProblem<Thief, ThiefSpace>>(crossover, Problem);

        var children = executor.Cross([.. Enumerable.Repeat(Parents.From(First, Second), 64)], RandomNumberGenerator.Create(0));

        children.Distinct().ShouldBe([First, Second, First with { Part2 = Second.Part2 }, Second with { Part2 = First.Part2 }], ignoreOrder: true);
    }

    [Fact]
    public void CompositeMutator_GivesTheOthersMutatorItsOwnRandomStream()
    {
        var mutator = new RandomBitsMutator().On(TwinsSpace.Part1).Others(new RandomTwinsMutator());
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<Twins, TwinsSpace, IProblem<Twins, TwinsSpace>>(mutator, TwinsProblem);

        var twins = executor.Mutate([new Twins(NoBits, NoBits)], RandomNumberGenerator.Create(0)).ShouldHaveSingleItem();

        twins.Part1.ShouldNotBe(twins.Part2);
    }

    // The mutator in the slot still sees the parent's packing, not the one the whole-candidate mutator wrote.
    [Fact]
    public void CompositeMutator_GivesEachSlotTheOriginalParents()
    {
        var mutator = new Flipping().On(Packing).Others(new Replacing<Thief>(new Thief([1, 0, 2], [true, false])));

        MutateFirst(mutator).Part2.ShouldBe([false, false]);
    }

    // With the others supplied, a slot may hold any component, such as one the search space does not list.
    [Fact]
    public void CompositeOperators_WithOthersSupplied_AcceptAComponentTheSearchSpaceDoesNotList()
    {
        MutateFirst(new Replacing<Permutation>([2, 1, 0]).On(new Order()).KeepOthers()).ShouldBe(First with { Part1 = Second.Part1 });
        CrossFirstWithSecond(new TakeSecondParent<Permutation>().On(new Order()).OthersFromFirstParent()).ShouldBe(First with { Part1 = Second.Part1 });
    }

    [Fact]
    public void CompositeOperators_WithOthersSupplied_StillRejectTwoSlotsOfOneComponent()
    {
        var tourMutator = new Replacing<Permutation>([2, 1, 0]);

        var report = SearchConfigurationValidation.Validate(CompositeMutator.Create(tourMutator.On(Tour), tourMutator.On(Tour)).KeepOthers(), Space);

        report.Diagnostics.ShouldHaveSingleItem().ToString().ShouldBe("Slots: must hold only one mutator per component, but holds several for Part1");
    }

    [Fact]
    public void Others_RejectsAnOperatorThatReturnsAnotherNumberOfCandidates()
    {
        var mutator = new Replacing<BoolVector>([false, false]).On(Packing).Others(new DroppingMutator<Thief>());
        var crossover = new TakeSecondParent<BoolVector>().On(Packing).Others(new DroppingCrossover<Thief>());

        Should.Throw<InvalidOperationException>(() => MutateFirst(mutator)).Message.ShouldContain("other components");
        Should.Throw<InvalidOperationException>(() => CrossFirstWithSecond(crossover)).Message.ShouldContain("other components");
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
    public void CombineOperators_OfThreeParts_WorkOnThePartAtTheirPosition()
    {
        var searchSpace = new TripletSpace(new PermutationSearchSpace(3), new BoolVectorSearchSpace(2), new PermutationSearchSpace(2));
        var problem = new UnevaluatedProblem<Triplet, TripletSpace>(searchSpace);
        var first = new Triplet([0, 1, 2], [true, false], [0, 1]);
        var second = new Triplet([2, 1, 0], [false, true], [1, 0]);
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken);
        var creator = scope.Resolve<Triplet, TripletSpace, IProblem<Triplet, TripletSpace>>(
            searchSpace.CombineCreators(new Listing<Permutation>([first.Part1]), new Listing<BoolVector>([first.Part2]), new Listing<Permutation>([first.Part3])), problem);
        var mutator = scope.Resolve<Triplet, TripletSpace, IProblem<Triplet, TripletSpace>>(
            searchSpace.CombineMutators(new Reversing(), new Flipping(), new Reversing()), problem);
        var crossover = scope.Resolve<Triplet, TripletSpace, IProblem<Triplet, TripletSpace>>(
            searchSpace.CombineCrossovers(SelectFirstParentCrossover<Permutation>.Instance, new TakeSecondParent<BoolVector>(), new TakeSecondParent<Permutation>()), problem);

        creator.Create(1, RandomNumberGenerator.Create(0)).ShouldBe([first]);
        mutator.Mutate([first], RandomNumberGenerator.Create(0)).ShouldBe([second]);
        crossover.Cross([Parents.From(first, second)], RandomNumberGenerator.Create(0)).ShouldBe([second with { Part1 = first.Part1 }]);
        searchSpace.Contains(second).ShouldBeTrue();
        searchSpace.Contains(second with { Part3 = [0, 1, 2] }).ShouldBeFalse();
    }

    // Reaching the same nested component twice gives equal components, so configurations holding them compare by value.
    [Fact]
    public void Then_GivesEqualComponentsForTheSamePath()
    {
        var whole = WholeCandidate<Thief, ThiefSpace>.Instance;

        whole.Then(Tour).ShouldBe(whole.Then(Tour));
        whole.Then(Tour).ShouldNotBe(whole.Then(new Order()));
    }

    [Fact]
    public void Validation_ChecksTheCrossoverInEachSlotAgainstTheSearchSpaceOfItsComponent()
    {
        var crossover = CompositeCrossover.Create(new TakeSecondParent<Permutation>().On(Tour), new LengthChanging().On(Packing));

        var diagnostic = SearchConfigurationValidation.Validate(crossover, Space).Diagnostics.ShouldHaveSingleItem();

        diagnostic.Path.ShouldBe("Slots[1].Operator");
        diagnostic.Message.ShouldContain(nameof(LengthChanging));
        diagnostic.Message.ShouldContain(nameof(BoolVectorSearchSpace));
    }

    [Fact]
    public void ComponentOfASlot_IsAParameterThatAPathCanReplace()
    {
        var mutator = new Flipping().On(TwinsSpace.Part1).KeepOthers();

        var moved = mutator.WithParameterValue("Slots[0].Component", TwinsSpace.Part2);

        mutator.GetParameterValue("Slots[0].Component").ShouldBe(TwinsSpace.Part1);
        moved.ShouldBe(new Flipping().On(TwinsSpace.Part2).KeepOthers());
    }

    // The type of the component fixes the type of the operator that works on it.
    [Fact]
    public void ComponentOfASlot_RejectsAComponentOfAnotherType()
    {
        var mutator = new Flipping().On(Packing).KeepOthers();

        Should.Throw<ArgumentException>(() => mutator.WithParameterValue("Slots[0].Component", Tour));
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
            "Slots: must hold only one mutator per component, but holds several for Part1",
            "Slots: must hold a mutator for every component of the search space, but holds none for Part2",
            "Slots: must hold a mutator only for components the search space lists, but holds one for Order"
        ]);
        Messages(CompositeCrossover.Create(new TakeSecondParent<Permutation>().On(Tour))).ShouldHaveSingleItem().ShouldStartWith("Slots: must hold a crossover for every component");
        Messages(CompositeCreator.Create(new RandomPermutationCreator().On(Tour))).ShouldHaveSingleItem().ShouldStartWith("Slots: must hold a creator for every component");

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

        report.Diagnostics.ShouldHaveSingleItem().ToString().ShouldBe("Child.Slots: must hold only one mutator per component, but holds several for Part1");
    }

    // Two components of one type with equal operators draw from separate streams. With one shared stream, every operator
    // that forks its items by position would give both components the same values.
    [Fact]
    public void CompositeCreator_GivesEachComponentItsOwnRandomStream()
    {
        var creator = TwinsSearchSpace.CombineCreators(new RandomBoolVectorCreator(), new RandomBoolVectorCreator());

        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<Twins, TwinsSpace, IProblem<Twins, TwinsSpace>>(creator, TwinsProblem);

        var twins = executor.Create(1, RandomNumberGenerator.Create(0)).ShouldHaveSingleItem();

        twins.Part1.ShouldNotBe(twins.Part2);
    }

    [Fact]
    public void CompositeCrossover_GivesEachComponentItsOwnRandomStream()
    {
        var crossover = TwinsSearchSpace.CombineCrossovers(new RandomBitsCrossover(), new RandomBitsCrossover());
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<Twins, TwinsSpace, IProblem<Twins, TwinsSpace>>(crossover, TwinsProblem);
        var parent = new Twins(NoBits, NoBits);

        var twins = executor.Cross([Parents.From(parent, parent)], RandomNumberGenerator.Create(0)).ShouldHaveSingleItem();

        twins.Part1.ShouldNotBe(twins.Part2);
    }

    [Fact]
    public void CompositeMutator_GivesEachComponentItsOwnRandomStream()
    {
        var mutator = TwinsSearchSpace.CombineMutators(new RandomBitsMutator(), new RandomBitsMutator());

        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<Twins, TwinsSpace, IProblem<Twins, TwinsSpace>>(mutator, TwinsProblem);

        var twins = executor.Mutate([new Twins(NoBits, NoBits)], RandomNumberGenerator.Create(0)).ShouldHaveSingleItem();

        twins.Part1.ShouldNotBe(twins.Part2);
    }

    [Fact]
    public void CompositeMutator_RejectsAMutatorThatReturnsAnotherNumberOfCandidates()
    {
        var mutator = CompositeMutator.Create(new Replacing<Permutation>([2, 1, 0]).On(Tour), new DroppingMutator<BoolVector>().On(Packing));

        Should.Throw<InvalidOperationException>(() => MutateFirst(mutator)).Message.ShouldContain(Packing.Name);
    }

    [Fact]
    public void CompositeCrossover_RejectsACrossoverThatReturnsAnotherNumberOfChildren()
    {
        var crossover = CompositeCrossover.Create(new TakeSecondParent<Permutation>().On(Tour), new DroppingCrossover<BoolVector>().On(Packing));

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

        public PermutationSearchSpace DeriveSearchSpace(ThiefSpace searchSpace) => searchSpace.SearchSpace1;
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

    private sealed record LeadingBits(int Count) : ICandidateComponent<BoolVector, BoolVectorSearchSpace, BoolVector, BoolVectorSearchSpace>
    {
        public BoolVector Get(BoolVector vector) => [.. vector.Take(Count)];

        public BoolVector With(BoolVector vector, BoolVector bits) => [.. bits, .. vector.Skip(Count)];

        public BoolVectorSearchSpace DeriveSearchSpace(BoolVectorSearchSpace searchSpace) => new(Count);
    }

    // Gives both parts the bits that a random bits mutator draws from the same stream.
    private sealed record RandomTwinsMutator : SingleCandidateMutator<Twins>
    {
        public override Twins MutateCandidate(Twins parent, IRandomNumberGenerator random)
        {
            var bits = RandomBits(parent.Part1.Count, random);
            return new Twins(bits, bits);
        }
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
