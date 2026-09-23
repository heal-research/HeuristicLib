using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Operators.Mutators.PermutationMutators;

public class InsertionMutatorTests
{
    [Fact]
    public void Mutate_MatchesReferenceExampleWithoutChangingParent()
    {
        var parent = Permutation.Range(8);
        var result = InsertionMutator.Mutate(parent, new SequenceRandomNumberGenerator(3.0 / 8, 6.0 / 8));
        result.ShouldBe(Permutation.Create(0, 1, 2, 4, 5, 6, 3, 7));
        parent.ShouldBe(Permutation.Range(8));
    }

    [Fact]
    public void Mutate_MovesLeftAndAllowsEqualPositions()
    {
        var parent = Permutation.Range(4);
        InsertionMutator.Mutate(parent, new SequenceRandomNumberGenerator(0.99, 0))
            .ShouldBe(Permutation.Create(3, 0, 1, 2));
        InsertionMutator.Mutate(parent, new SequenceRandomNumberGenerator(0.5, 0.5)).ShouldBeSameAs(parent);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Mutate_ShortCandidatesDoNotDrawRandomness(int length)
    {
        var parent = Permutation.Range(length);
        InsertionMutator.Mutate(parent, new SequenceRandomNumberGenerator()).ShouldBeSameAs(parent);
    }

    [Fact]
    public void Mutate_AllIndexPairsPreservePermutation()
    {
        var parent = Permutation.Range(8);
        for (var source = 0; source < 8; source++)
        {
            for (var destination = 0; destination < 8; destination++)
            {
                var result = InsertionMutator.Mutate(parent, new SequenceRandomNumberGenerator(source / 8.0, destination / 8.0));
                result[destination].ShouldBe(source);
                result.Order().ShouldBe(Enumerable.Range(0, 8));
                result.Where(value => value != source).ShouldBe(parent.Where(value => value != source));
            }
        }
    }
}
