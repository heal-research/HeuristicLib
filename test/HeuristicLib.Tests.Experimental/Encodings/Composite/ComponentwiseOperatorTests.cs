using HEAL.HeuristicLib.Encodings.BoolVectors;
using HEAL.HeuristicLib.Encodings.Composite;
using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Operators.Crossovers;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Problems.MetaOptimization;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Tests.Experimental.Encodings.Composite;

public class ComponentwiseOperatorTests
{
    private static readonly ComponentKey<Permutation, PermutationSearchSpace> Tour = new("Tour");
    private static readonly ComponentKey<BoolVector, BoolVectorSearchSpace> Packing = new("Packing");

    private static readonly KeyedCompositeSpace SearchSpace = KeyedCompositeSpace.Empty.With(Tour, new PermutationSearchSpace(3)).With(Packing, new BoolVectorSearchSpace(2));
    private static readonly KeyedComposite First = KeyedComposite.Empty.With(Tour, [0, 1, 2]).With(Packing, [true, true]);
    private static readonly KeyedComposite Second = KeyedComposite.Empty.With(Tour, [2, 1, 0]).With(Packing, [false, false]);

    [Fact]
    public void ComponentwiseCrossover_CrossesEveryComponentOfTheParents()
    {
        var crossover = ComponentwiseCrossover.Create(new TakeSecondParent<Permutation>().On(Tour), new TakeSecondParent<BoolVector>().On(Packing));

        Cross(crossover).ShouldBe(Second);
    }

    [Fact]
    public void ComponentwiseCrossover_TakesAComponentWithoutACrossoverFromTheFirstParent()
    {
        var crossover = ComponentwiseCrossover.Create(new TakeSecondParent<BoolVector>().On(Packing));

        var child = Cross(crossover);

        Tour.Get(child).ShouldBe(Tour.Get(First));
        Packing.Get(child).ShouldBe(Packing.Get(Second));
    }

    [Fact]
    public void ComponentwiseCrossover_RejectsTwoCrossoversOfOneComponent()
    {
        var once = ComponentwiseCrossover.Create(new TakeSecondParent<Permutation>().On(Tour));

        Should.Throw<ArgumentException>(() => ComponentwiseCrossover.Create(new TakeSecondParent<Permutation>().On(Tour), new TakeSecondParent<Permutation>().On(Tour)))
            .Message.ShouldContain("Tour");
        Should.Throw<ArgumentException>(() => once with { ComponentCrossovers = [.. once.ComponentCrossovers, .. once.ComponentCrossovers] });
    }

    [Fact]
    public void ComponentwiseCrossover_AnswersForAComponentInvariantWithThatComponentsCrossover()
    {
        var crossover = ComponentwiseCrossover.Create(new TakeSecondParent<Permutation>().On(Tour), new LengthChanging().On(Packing));

        SearchSpace.Invariants.Where(invariant => crossover.Ensures(invariant) == false).Select(invariant => invariant.Name).ShouldBe(["Packing.Length(2)"]);
    }

    [Fact]
    public void ComponentwiseCreator_RejectsTwoCreatorsOfOneComponent()
    {
        Should.Throw<ArgumentException>(() => ComponentwiseCreator.Create(new RandomPermutationCreator().On(Tour), new RandomPermutationCreator().On(Tour)))
            .Message.ShouldContain("Tour");
    }

    private static KeyedComposite Cross(IOperator<Crossover, KeyedComposite> crossover)
    {
        var executor = ResolutionScope.Create().Resolve<KeyedComposite, KeyedCompositeSpace, IProblem<KeyedComposite, KeyedCompositeSpace>>(
            crossover, new NoProblem<KeyedComposite, KeyedCompositeSpace>(SearchSpace));
        return executor.Cross([Parents.From(First, Second)], RandomNumberGenerator.Create(0)).ShouldHaveSingleItem();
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
