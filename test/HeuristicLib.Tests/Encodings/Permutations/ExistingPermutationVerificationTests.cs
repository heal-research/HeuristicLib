using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Operators.Permutations;

public class ExistingPermutationVerificationTests
{
    [Fact]
    public void EdgeRecombination_MatchesReferenceTieBreaking()
    {
        var first = Permutation.Range(9);
        Permutation second = [8, 2, 6, 7, 1, 5, 4, 0, 3];
        var result = EdgeRecombinationCrossover.Cross(first, second, new SequenceRandomNumberGenerator(0, 0.5, 0, 0, 0));
        result.ShouldBe(Permutation.Create(0, 4, 5, 1, 7, 6, 2, 8, 3));
        first.ShouldBe(Permutation.Range(9));
        second.ShouldBe(Permutation.Create(8, 2, 6, 7, 1, 5, 4, 0, 3));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ShortInputs_AreNoOpsWithoutRandomness(int length)
    {
        var parent = Permutation.Range(length);
        var random = new SequenceRandomNumberGenerator();
        EdgeRecombinationCrossover.Cross(parent, parent, random).ShouldBeSameAs(parent);
        OrderCrossover.Cross(parent, parent, random).ShouldBeSameAs(parent);
        new SwapMutator().MutateCandidate(parent, random).ShouldBeSameAs(parent);
        new InversionMutator().MutateCandidate(parent, random).ShouldBeSameAs(parent);
    }

    [Fact]
    public void ExistingOperators_PreserveMembersAndParentsAcrossSeeds()
    {
        for (var length = 2; length < 16; length++)
        {
            for (var seed = 0; seed < 30; seed++)
            {
                var random = RandomNumberGenerator.Create(seed);
                var first = Permutation.CreateRandom(length, random);
                var second = Permutation.CreateRandom(length, random);
                var snapshot = first.ToArray();
                EdgeRecombinationCrossover.Cross(first, second, random).Order().ShouldBe(Enumerable.Range(0, length));
                OrderCrossover.Cross(first, second, random).Order().ShouldBe(Enumerable.Range(0, length));
                new SwapMutator().MutateCandidate(first, random).Order().ShouldBe(Enumerable.Range(0, length));
                new InversionMutator().MutateCandidate(first, random).Order().ShouldBe(Enumerable.Range(0, length));
                first.ToArray().ShouldBe(snapshot);
            }
        }
    }

    [Fact]
    public void Equality_IsPositionalRatherThanTourEquivalence()
    {
        Permutation first = [0, 1, 2, 3];
        Permutation copy = [0, 1, 2, 3];
        first.Equals(copy).ShouldBeTrue();
        first.GetHashCode().ShouldBe(copy.GetHashCode());
        first.Equals(Permutation.Create(1, 2, 3, 0)).ShouldBeFalse();
        first.Equals(Permutation.Create(3, 2, 1, 0)).ShouldBeFalse();
        first.Swap(0, 3).Swap(0, 3).ShouldBe(first);
        first.Invert(0, 3).Invert(0, 3).ShouldBe(first);
    }
}
