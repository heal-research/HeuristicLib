using HEAL.HeuristicLib.Encodings.BoolVectors;
using HEAL.HeuristicLib.Encodings.Composite;
using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Experimental.Encodings.Composite;

public class KeyedCompositeTests
{
    private static readonly ComponentKey<Permutation, PermutationSearchSpace> Tour = new("Tour");
    private static readonly ComponentKey<BoolVector, BoolVectorSearchSpace> Packing = new("Packing");
    private static readonly ComponentKey<Permutation, PermutationSearchSpace> Order = new("Order");

    private static readonly KeyedCompositeSpace SearchSpace = KeyedCompositeSpace.Empty.With(Tour, new PermutationSearchSpace(3)).With(Packing, new BoolVectorSearchSpace(2));
    private static readonly KeyedComposite Candidate = KeyedComposite.Empty.With(Tour, [0, 1, 2]).With(Packing, [true, false]);

    [Fact]
    public void Keys_AreLawfulAndIndependentComponents()
    {
        Permutation otherTour = [2, 1, 0];
        BoolVector otherPacking = [false, false];

        Tour.With(Candidate, Tour.Get(Candidate)).ShouldBe(Candidate);
        Tour.Get(Tour.With(Candidate, otherTour)).ShouldBe(otherTour);
        Tour.With(Tour.With(Candidate, [1, 0, 2]), otherTour).ShouldBe(Tour.With(Candidate, otherTour));
        Packing.Get(Tour.With(Candidate, otherTour)).ShouldBe(Packing.Get(Candidate));
        Tour.With(Packing.With(Candidate, otherPacking), otherTour).ShouldBe(Packing.With(Tour.With(Candidate, otherTour), otherPacking));
    }

    [Fact]
    public void Equality_DoesNotDependOnTheOrderComponentsWereAdded()
    {
        var reordered = KeyedComposite.Empty.With(Packing, [true, false]).With(Tour, [0, 1, 2]);
        var reorderedSpace = KeyedCompositeSpace.Empty.With(Packing, new BoolVectorSearchSpace(2)).With(Tour, new PermutationSearchSpace(3));

        reordered.ShouldBe(Candidate);
        reordered.GetHashCode().ShouldBe(Candidate.GetHashCode());
        reorderedSpace.ShouldBe(SearchSpace);
        reorderedSpace.GetHashCode().ShouldBe(SearchSpace.GetHashCode());
    }

    [Fact]
    public void Contains_RequiresExactlyTheSpacesComponentsEachInItsSpace()
    {
        SearchSpace.Contains(Candidate).ShouldBeTrue();
        SearchSpace.Contains(KeyedComposite.Empty.With(Tour, [0, 1, 2])).ShouldBeFalse();
        SearchSpace.Contains(Candidate.With(Order, [0, 1, 2])).ShouldBeFalse();
        SearchSpace.Contains(Candidate.With(Packing, [true])).ShouldBeFalse();
    }

    [Fact]
    public void Get_ReadsBackANullComponent()
    {
        var note = new ComponentKey<string?, UnrestrictedSearchSpace<string?>>("Note");
        var composite = Candidate.With(note, null);

        composite.TryGet(note, out var value).ShouldBeTrue();
        value.ShouldBeNull();
        note.Get(composite).ShouldBeNull();
        SearchSpace.With(note, UnrestrictedSearchSpace<string?>.Instance).Contains(composite).ShouldBeTrue();
    }

    [Fact]
    public void With_RejectsAKeyOfOtherTypesUnderAnExistingName()
    {
        var otherTour = new ComponentKey<BoolVector, BoolVectorSearchSpace>("Tour");

        Should.Throw<ArgumentException>(() => SearchSpace.With(otherTour, new BoolVectorSearchSpace(3)));
    }

    [Fact]
    public void AnOperatorOnAKeyTheSpaceLacks_FailsWhenResolvedAndNamesTheKey()
    {
        var problem = new UnevaluatedProblem<KeyedComposite, KeyedCompositeSpace>(SearchSpace);

        var exception = Should.Throw<Exception>(() => ResolutionScope.Create().Resolve<KeyedComposite, KeyedCompositeSpace, IProblem<KeyedComposite, KeyedCompositeSpace>>(
            new SwapMutator().On(Order), problem));

        exception.ToString().ShouldContain("Order");
    }
}
