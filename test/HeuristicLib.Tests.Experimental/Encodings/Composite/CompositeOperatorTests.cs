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

namespace HEAL.HeuristicLib.Tests.Experimental.Encodings.Composite;

public class CompositeOperatorTests
{
    private static readonly ThiefSpace.FirstComponent Tour = ThiefSpace.Part1;
    private static readonly ThiefSpace.SecondComponent Packing = ThiefSpace.Part2;

    private static readonly ThiefSpace Space = new(new PermutationSearchSpace(3), new BoolVectorSearchSpace(2));
    private static readonly UnevaluatedProblem<Thief, ThiefSpace> Problem = new(Space);
    private static readonly Thief First = new([0, 1, 2], [true, true]);
    private static readonly Thief Second = new([2, 1, 0], [false, false]);

    [Fact]
    public void CompositeCrossover_CrossesEveryComponentOfTheParents()
    {
        var crossover = CompositeCrossover.Create(new TakeSecondParent<Permutation>().On(Tour), new TakeSecondParent<BoolVector>().On(Packing));

        Cross(crossover).ShouldBe(Second);
    }

    [Fact]
    public void CompositeCrossover_KeepsTheFirstParentsComponentWithAFirstParentCrossoverOnIt()
    {
        var crossover = CompositeCrossover.Create(SelectFirstParentCrossover<Permutation>.Instance.On(Tour), new TakeSecondParent<BoolVector>().On(Packing));

        var child = Cross(crossover);

        Tour.Get(child).ShouldBe(Tour.Get(First));
        Packing.Get(child).ShouldBe(Packing.Get(Second));
    }

    [Fact]
    public void CompositeCrossover_RejectsAComponentWithoutACrossoverWhenBuilt()
    {
        var crossover = CompositeCrossover.Create(new TakeSecondParent<BoolVector>().On(Packing));

        Should.Throw<InvalidOperationException>(() => Cross(crossover)).Message.ShouldContain(Tour.Name);
    }

    [Fact]
    public void CompositeCrossover_RejectsTwoCrossoversOfOneComponentWhenBuilt()
    {
        var crossover = CompositeCrossover.Create(new TakeSecondParent<Permutation>().On(Tour), new TakeSecondParent<Permutation>().On(Tour));

        Should.Throw<InvalidOperationException>(() => Cross(crossover)).Message.ShouldContain(Tour.Name);
    }

    [Fact]
    public void CompositeMutator_MutatesEveryComponentOfTheParents()
    {
        var mutator = CompositeMutator.Create(new Replacing<Permutation>([2, 1, 0]).On(Tour), new Replacing<BoolVector>([false, false]).On(Packing));

        Mutate(mutator).ShouldBe(Second);
    }

    [Fact]
    public void CompositeMutator_LeavesAComponentWithANoChangeMutatorOnItUnchanged()
    {
        var mutator = CompositeMutator.Create(NoChangeMutator<Permutation>.Instance.On(Tour), new Replacing<BoolVector>([false, false]).On(Packing));

        Mutate(mutator).ShouldBe(First with { Part2 = Second.Part2 });
    }

    [Fact]
    public void CompositeMutator_RejectsAComponentWithoutAMutatorWhenBuilt()
    {
        var mutator = CompositeMutator.Create(new Replacing<BoolVector>([false, false]).On(Packing));

        Should.Throw<InvalidOperationException>(() => Mutate(mutator)).Message.ShouldContain(Tour.Name);
    }

    [Fact]
    public void CompositeMutator_RejectsAMutatorOfAComponentTheSearchSpaceDoesNotComposeWhenBuilt()
    {
        var mutator = CompositeMutator.Create(new Replacing<Permutation>([2, 1, 0]).On(Tour), new Replacing<BoolVector>([false, false]).On(Packing), new Replacing<Permutation>([1, 0, 2]).On(new Order()));

        Should.Throw<InvalidOperationException>(() => Mutate(mutator)).Message.ShouldContain(nameof(Order));
    }

    [Fact]
    public void CompositeMutator_RejectsTwoMutatorsOfOneComponentWhenBuilt()
    {
        var mutator = CompositeMutator.Create(new Replacing<Permutation>([2, 1, 0]).On(Tour), new Replacing<Permutation>([1, 0, 2]).On(Tour));

        Should.Throw<InvalidOperationException>(() => Mutate(mutator)).Message.ShouldContain(Tour.Name);
    }

    [Fact]
    public void CombineMutator_IsACompositeMutatorOfBothComponents()
    {
        var mutator = Space.CombineMutator(new Replacing<Permutation>([2, 1, 0]), new Replacing<BoolVector>([false, false]));

        mutator.ShouldBe(CompositeMutator.Create(new Replacing<Permutation>([2, 1, 0]).On(Tour), new Replacing<BoolVector>([false, false]).On(Packing)));
        Mutate(mutator).ShouldBe(Second);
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

    private static Thief Cross(IOperator<Crossover, Thief> crossover)
    {
        var executor = ResolutionScope.Create().Resolve<Thief, ThiefSpace, IProblem<Thief, ThiefSpace>>(crossover, Problem);
        return executor.Cross([Parents.From(First, Second)], RandomNumberGenerator.Create(0)).ShouldHaveSingleItem();
    }

    private static Thief Mutate(IOperator<Mutation, Thief> mutator)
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

    private sealed record Replacing<TCandidate>(TCandidate Replacement) : SingleCandidateMutator<TCandidate>
    {
        public override TCandidate MutateCandidate(TCandidate parent, IRandomNumberGenerator random) => Replacement;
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
