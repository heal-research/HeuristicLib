using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Crossovers;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Operators.Permutations;

public class PermutationOperatorTests
{
    private static readonly SingleCandidateCrossover<Permutation>[] crossovers =
    [
        new CyclicCrossover(), new CyclicCrossover2(), new PartiallyMatchedCrossover(), new OrderBasedCrossover(),
        new OrderCrossover2(), new PositionBasedCrossover(), new UniformLikeCrossover(), new CosaCrossover(),
        new MaximalPreservativeCrossover()
    ];

    private static readonly SingleCandidateMutator<Permutation>[] mutators =
    [new ScrambleMutator(), new Swap3Mutator(), new TranslocationMutator(), new TranslocationInversionMutator()];

    [Fact]
    public void CyclicVariants_MatchReferenceExamples()
    {
        CyclicCrossover.Cross(Permutation.Range(8), [1, 3, 5, 7, 6, 4, 2, 0], new SequenceRandomNumberGenerator(0.9))
            .ShouldBe(Permutation.Create(0, 1, 5, 3, 6, 4, 2, 7));
        CyclicCrossover2.Cross(Permutation.Range(10), [2, 5, 6, 0, 7, 1, 3, 8, 4, 9], new SequenceRandomNumberGenerator(0))
            .ShouldBe(Permutation.Create(0, 5, 2, 3, 7, 1, 6, 8, 4, 9));
    }

    [Fact]
    public void PartiallyMatched_MatchesReferenceExamples()
    {
        PartiallyMatchedCrossover.Cross(Permutation.Range(8), [2, 6, 4, 0, 5, 7, 1, 3], new SequenceRandomNumberGenerator(3.0 / 7, 0.25))
            .ShouldBe(Permutation.Create(2, 6, 7, 3, 4, 5, 1, 0));
        PartiallyMatchedCrossover.Cross(Permutation.Range(10), [2, 5, 6, 0, 9, 1, 3, 8, 4, 7], new SequenceRandomNumberGenerator(5.0 / 9, 0.25))
            .ShouldBe(Permutation.Create(2, 1, 3, 0, 9, 5, 6, 7, 4, 8));
    }

    [Fact]
    public void OrderAndPositionVariants_MatchReferenceExamples()
    {
        OrderBasedCrossover.Cross(Permutation.Range(8), [1, 3, 5, 7, 6, 4, 2, 0], new SequenceRandomNumberGenerator(3.0 / 9, 5.0 / 8, 2.0 / 7, 1.0 / 6))
            .ShouldBe(Permutation.Create(1, 3, 2, 7, 6, 4, 5, 0));
        OrderCrossover2.Cross(Permutation.Range(10), [2, 5, 6, 0, 9, 1, 3, 8, 4, 7], new SequenceRandomNumberGenerator(5.0 / 9, 0.25))
            .ShouldBe(Permutation.Create(2, 0, 9, 1, 3, 5, 6, 7, 8, 4));
        PositionBasedCrossover.Cross(Permutation.Range(8), [1, 3, 5, 7, 6, 4, 2, 0], new SequenceRandomNumberGenerator(3.0 / 8, 1.0 / 8, 2.0 / 8, 5.0 / 8))
            .ShouldBe(Permutation.Create(0, 3, 5, 1, 2, 4, 6, 7));
    }

    [Fact]
    public void UniformLike_MatchesReferenceExample()
    {
        UniformLikeCrossover.Cross([3, 2, 0, 7, 5, 4, 1, 6], [5, 0, 4, 7, 1, 3, 2, 6], new SequenceRandomNumberGenerator(0.2, 0.7, 0.2, 0.2, 0))
            .ShouldBe(Permutation.Create(3, 0, 4, 7, 5, 2, 1, 6));
    }

    [Fact]
    public void Cosa_MatchesLinearAndWrappingReferenceExamples()
    {
        CosaCrossover.Cross([0, 1, 5, 2, 4, 3], [3, 0, 2, 1, 4, 5], new SequenceRandomNumberGenerator(1.0 / 6))
            .ShouldBe(Permutation.Create(0, 1, 4, 2, 5, 3));
        CosaCrossover.Cross(Permutation.Range(8), [1, 3, 5, 7, 6, 4, 2, 0], new SequenceRandomNumberGenerator(4.0 / 8))
            .ShouldBe(Permutation.Create(7, 6, 5, 3, 4, 2, 1, 0));
        CosaCrossover.Cross(Permutation.Range(10), [4, 3, 5, 1, 0, 9, 7, 2, 8, 6], new SequenceRandomNumberGenerator(5.0 / 10))
            .ShouldBe(Permutation.Create(7, 6, 2, 3, 4, 5, 1, 0, 9, 8));
    }

    [Fact]
    public void MaximalPreservative_MatchesReferenceExample()
    {
        MaximalPreservativeCrossover.Cross(Permutation.Range(8), [1, 3, 5, 7, 6, 4, 2, 0], new SequenceRandomNumberGenerator(0, 2.0 / 8))
            .ShouldBe(Permutation.Create(1, 0, 2, 3, 4, 5, 7, 6));
    }

    [Fact]
    public void Mutations_ReproduceReferenceMovesWithBoundedSampling()
    {
        var parent = Permutation.Range(8);
        ScrambleMutator.Mutate(parent, new SequenceRandomNumberGenerator(3.0 / 7, 0.5, 0, 0, 0))
            .ShouldBe(Permutation.Create(0, 1, 2, 4, 5, 6, 3, 7));
        Swap3Mutator.Mutate(Permutation.Range(9), new SequenceRandomNumberGenerator(1.0 / 9, 2.0 / 8, 4.0 / 7))
            .ShouldBe(Permutation.Create(0, 3, 2, 6, 4, 5, 1, 7, 8));
        TranslocationMutator.Mutate(parent, new SequenceRandomNumberGenerator(2.0 / 7, 0.2, 4.0 / 6))
            .ShouldBe(Permutation.Create(0, 1, 5, 6, 2, 3, 4, 7));
        TranslocationInversionMutator.Mutate(parent, new SequenceRandomNumberGenerator(2.0 / 7, 0.2, 4.0 / 6))
            .ShouldBe(Permutation.Create(0, 1, 5, 6, 4, 3, 2, 7));
        parent.ShouldBe(Permutation.Range(8));
    }

    [Fact]
    public void Translocation_AllowsInsertionAtTheEndAndWholeSegmentInversion()
    {
        TranslocationMutator.Mutate(Permutation.Range(4), new SequenceRandomNumberGenerator(0, 0, 0.99))
            .ShouldBe(Permutation.Create(2, 3, 0, 1));
        TranslocationInversionMutator.Mutate(Permutation.Range(4), new SequenceRandomNumberGenerator(0, 0.99))
            .ShouldBe(Permutation.Create(3, 2, 1, 0));
    }

    [Fact]
    public void ShortInputs_DoNotDrawRandomness()
    {
        for (var length = 0; length < 2; length++)
        {
            var parent = Permutation.Range(length);
            foreach (var crossover in crossovers)
                crossover.CrossParents(new Parents<Permutation>(parent, parent), new SequenceRandomNumberGenerator()).ShouldBeSameAs(parent);
            foreach (var mutator in mutators)
                mutator.MutateCandidate(parent, new SequenceRandomNumberGenerator()).ShouldBeSameAs(parent);
        }
        Swap3Mutator.Mutate(Permutation.Range(2), new SequenceRandomNumberGenerator()).ShouldBe(Permutation.Range(2));
        MaximalPreservativeCrossover.Cross([0, 1, 2], [2, 1, 0], new SequenceRandomNumberGenerator()).ShouldBe(Permutation.Range(3));
    }

    [Fact]
    public void Operators_PreservePermutationAndParentsAcrossLengthsAndSeeds()
    {
        for (var length = 2; length <= 20; length++)
        {
            for (var seed = 0; seed < 40; seed++)
            {
                var random = RandomNumberGenerator.Create(seed);
                var first = Permutation.CreateRandom(length, random);
                var second = Permutation.CreateRandom(length, random);
                var firstSnapshot = first.ToArray();
                var secondSnapshot = second.ToArray();
                foreach (var crossover in crossovers)
                {
                    var child = crossover.CrossParents(new Parents<Permutation>(first, second), random);
                    child.Order().ShouldBe(Enumerable.Range(0, length));
                }
                foreach (var mutator in mutators)
                    mutator.MutateCandidate(first, random).Order().ShouldBe(Enumerable.Range(0, length));
                first.ToArray().ShouldBe(firstSnapshot);
                second.ToArray().ShouldBe(secondSnapshot);
            }
        }
    }

    [Fact]
    public void Swap3_AlwaysChangesExactlyThreePositions()
    {
        var parent = Permutation.Range(6);
        for (var firstIndex = 0; firstIndex < 6; firstIndex++)
        {
            for (var secondRank = 0; secondRank < 5; secondRank++)
            {
                for (var thirdRank = 0; thirdRank < 4; thirdRank++)
                {
                    var result = Swap3Mutator.Mutate(parent, new SequenceRandomNumberGenerator(firstIndex / 6.0, secondRank / 5.0, thirdRank / 4.0));
                    result.Where((value, index) => value != parent[index]).Count().ShouldBe(3);
                }
            }
        }
    }

    [Fact]
    public void Crossovers_PreserveEverySmallParentPairAndCycleCoordinates()
    {
        var parents = EnumeratePermutations([], [0, 1, 2, 3]).ToArray();
        foreach (var firstParent in parents)
        {
            foreach (var secondParent in parents)
            {
                foreach (var crossover in crossovers)
                {
                    for (var seed = 0; seed < 3; seed++)
                    {
                        var child = crossover.CrossParents(new Parents<Permutation>(firstParent, secondParent), RandomNumberGenerator.Create(seed));
                        child.Order().ShouldBe([0, 1, 2, 3]);
                        if (crossover is CyclicCrossover or CyclicCrossover2)
                            for (var i = 0; i < child.Count; i++)
                                (child[i] == firstParent[i] || child[i] == secondParent[i]).ShouldBeTrue();
                    }
                }
            }
        }
    }

    [Fact]
    public void SingleCandidateOperators_AreDeterministicAcrossBatchConcurrencyModes()
    {
        var parent = Permutation.Range(8);
        var other = Permutation.Create(1, 3, 5, 7, 6, 4, 2, 0);
        Parents<Permutation>[] pairs = [new(parent, other), new(other, parent), new(parent, parent)];
        foreach (var crossover in crossovers)
        {
            var parallel = crossover with { Concurrency = ExecutionConcurrency.Concurrent(2) };
            crossover.Cross(pairs, RandomNumberGenerator.Create(42))
                .ShouldBe(parallel.Cross(pairs, RandomNumberGenerator.Create(42)));
        }
        foreach (var mutator in mutators)
        {
            var parallel = mutator with { Concurrency = ExecutionConcurrency.Concurrent(2) };
            mutator.Mutate([parent, other, parent], RandomNumberGenerator.Create(42))
                .ShouldBe(parallel.Mutate([parent, other, parent], RandomNumberGenerator.Create(42)));
        }
    }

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
    public void EdgeRecombinationOrderSwapAndInversion_ShortInputsAreNoOps(int length)
    {
        var parent = Permutation.Range(length);
        var random = new SequenceRandomNumberGenerator();
        EdgeRecombinationCrossover.Cross(parent, parent, random).ShouldBeSameAs(parent);
        OrderCrossover.Cross(parent, parent, random).ShouldBeSameAs(parent);
        new SwapMutator().MutateCandidate(parent, random).ShouldBeSameAs(parent);
        new InversionMutator().MutateCandidate(parent, random).ShouldBeSameAs(parent);
    }

    [Fact]
    public void EdgeRecombinationOrderSwapAndInversion_PreservePermutationAndParentsAcrossSeeds()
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
    public void PermutationEquality_IsPositionalRatherThanTourEquivalence()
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

    private static IEnumerable<Permutation> EnumeratePermutations(int[] prefix, int[] remaining)
    {
        if (remaining.Length == 0)
            yield return Permutation.Create(prefix);
        foreach (var value in remaining)
            foreach (var permutation in EnumeratePermutations([.. prefix, value], remaining.Where(item => item != value).ToArray()))
                yield return permutation;
    }
}
