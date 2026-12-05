using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Crossovers;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Tests.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Operators.Permutations;

public class PermutationOperatorTests
{
    [Fact]
    public void OrderCrossover_CrossesLongPermutationsWithoutExhaustingTheStack()
    {
        const int length = 1_000_000;
        var parent = Permutation.Range(length);

        ConstrainedStack.Run(() => OrderCrossover.Cross(parent, parent, 1, length - 2).ShouldBe(parent));
    }

    private static readonly Func<Permutation, Permutation, IRandomNumberGenerator, Permutation>[] crossovers =
    [
        CosaCrossover.Cross, CyclicCrossover.Cross, CyclicCrossover2.Cross, EdgeRecombinationCrossover.Cross,
        MaximalPreservativeCrossover.Cross, OrderCrossover.Cross, OrderCrossover2.Cross, OrderBasedCrossover.Cross,
        PartiallyMatchedCrossover.Cross, PositionBasedCrossover.Cross, UniformLikeCrossover.Cross
    ];

    private static readonly SingleCandidateMutator<Permutation>[] mutators =
    [
        new InsertionMutator(), new InversionMutator(), new ScrambleMutator(), new SwapMutator(), new Swap3Mutator(),
        new TranslocationMutator(), new TranslocationInversionMutator()
    ];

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
        OrderCrossover2.Cross(Permutation.Range(10), [2, 5, 6, 0, 9, 1, 3, 8, 4, 7], new SequenceRandomNumberGenerator(5.5 / 10, 6.5 / 9))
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
        ScrambleMutator.Mutate(parent, new SequenceRandomNumberGenerator(3.5 / 8, 5.5 / 7, 0, 0, 0))
            .ShouldBe(Permutation.Create(0, 1, 2, 4, 5, 6, 3, 7));
        Swap3Mutator.Mutate(Permutation.Range(9), new SequenceRandomNumberGenerator(1.0 / 9, 2.0 / 8, 4.0 / 7))
            .ShouldBe(Permutation.Create(0, 3, 2, 6, 4, 5, 1, 7, 8));
        TranslocationMutator.Mutate(parent, new SequenceRandomNumberGenerator(2.5 / 8, 3.5 / 7, 4.0 / 6))
            .ShouldBe(Permutation.Create(0, 1, 5, 6, 2, 3, 4, 7));
        TranslocationInversionMutator.Mutate(parent, new SequenceRandomNumberGenerator(2.5 / 8, 3.5 / 7, 4.0 / 6))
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

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ShortInputs_ReturnTheParentWithoutDrawing(int length)
    {
        var parent = Permutation.Range(length);
        foreach (var crossover in crossovers)
            crossover(parent, parent, new SequenceRandomNumberGenerator()).ShouldBeSameAs(parent);
        foreach (var mutator in mutators)
            mutator.MutateCandidate(parent, new SequenceRandomNumberGenerator()).ShouldBeSameAs(parent);
    }

    [Fact]
    public void TooShortForTheirMove_ReturnAnEqualPermutationWithoutDrawing()
    {
        Swap3Mutator.Mutate(Permutation.Range(2), new SequenceRandomNumberGenerator()).ShouldBe(Permutation.Range(2));
        MaximalPreservativeCrossover.Cross([0, 1, 2], [2, 1, 0], new SequenceRandomNumberGenerator()).ShouldBe(Permutation.Range(3));
    }

    // The contract fixtures use length 4; index arithmetic must also hold for every other length.
    [Fact]
    public void Operators_PreservePermutationAndParentsAcrossLengthsAndSeeds()
    {
        for (var length = 2; length <= 20; length++)
        {
            for (var seed = 0; seed < 20; seed++)
            {
                var random = RandomNumberGenerator.Create(seed);
                var first = Permutation.CreateRandom(length, random);
                var second = Permutation.CreateRandom(length, random);
                var firstSnapshot = first.ToArray();
                var secondSnapshot = second.ToArray();
                foreach (var crossover in crossovers)
                    crossover(first, second, random).Order().ShouldBe(Enumerable.Range(0, length));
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
    public void CyclicVariants_TakeEveryCoordinateFromAParentForEverySmallParentPair()
    {
        var parents = EnumeratePermutations([], [0, 1, 2, 3]).ToArray();
        foreach (var firstParent in parents)
        {
            foreach (var secondParent in parents)
            {
                for (var seed = 0; seed < 3; seed++)
                {
                    foreach (var child in new[]
                             {
                                 CyclicCrossover.Cross(firstParent, secondParent, RandomNumberGenerator.Create(seed)),
                                 CyclicCrossover2.Cross(firstParent, secondParent, RandomNumberGenerator.Create(seed))
                             })
                    {
                        for (var i = 0; i < child.Count; i++)
                            (child[i] == firstParent[i] || child[i] == secondParent[i]).ShouldBeTrue();
                    }
                }
            }
        }
    }

    [Fact]
    public void EdgeRecombination_MatchesReferenceExample()
    {
        var first = Permutation.Range(9);
        Permutation second = [8, 2, 6, 7, 1, 5, 4, 0, 3];
        var result = EdgeRecombinationCrossover.Cross(first, second, new SequenceRandomNumberGenerator(0, 0.5, 0, 0, 0));
        result.ShouldBe(Permutation.Create(0, 4, 5, 1, 7, 6, 2, 8, 3));
        first.ShouldBe(Permutation.Range(9));
        second.ShouldBe(Permutation.Create(8, 2, 6, 7, 1, 5, 4, 0, 3));
    }

    [Theory]
    [InlineData(0.25, 3)]
    [InlineData(0.75, 4)]
    public void EdgeRecombination_StartsAtTheFirstCityOfARandomParent(double draw, int start)
    {
        var result = EdgeRecombinationCrossover.Cross([3, 0, 1, 2, 4], [4, 2, 0, 3, 1], new SequenceRandomNumberGenerator([draw, .. new double[20]]));

        result[0].ShouldBe(start);
    }

    // The parents share no edge, so city 0 has the four neighbors 7, 1, 3 and 2 with three remaining edges each. Every
    // cell of the grid of tie draws selects one of them, and a uniform tie break selects each in six of the 24 cells.
    [Fact]
    public void EdgeRecombination_BreaksTiesUniformly()
    {
        var counts = new Dictionary<int, int>();
        for (var second = 0; second < 2; second++)
        {
            for (var third = 0; third < 3; third++)
            {
                for (var fourth = 0; fourth < 4; fourth++)
                {
                    var random = new SequenceRandomNumberGenerator([0.25, (second + 0.5) / 2, (third + 0.5) / 3, (fourth + 0.5) / 4, .. new double[40]]);
                    var next = EdgeRecombinationCrossover.Cross(Permutation.Range(8), [0, 2, 4, 6, 1, 7, 5, 3], random)[1];
                    counts[next] = counts.GetValueOrDefault(next) + 1;
                }
            }
        }

        counts.Keys.Order().ShouldBe([1, 2, 3, 7]);
        counts.Values.ShouldAllBe(count => count == 6);
    }

    // The walk starts at 0, keeps 9 over the tied 1, moves to 8 and 3, keeps 2 over the tied 4 and ends at 1, which has
    // no remaining edge while 4, 5, 6 and 7 are unvisited. The fourth draw selects among them.
    [Theory]
    [InlineData(0.1, 4)]
    [InlineData(0.3, 5)]
    [InlineData(0.6, 6)]
    [InlineData(0.9, 7)]
    public void EdgeRecombination_ContinuesAtARandomUnvisitedCityAfterADeadEnd(double draw, int city)
    {
        var random = new SequenceRandomNumberGenerator([0.99, 0.99, 0.99, draw, .. new double[40]]);

        var result = EdgeRecombinationCrossover.Cross(Permutation.Range(10), [0, 1, 2, 6, 5, 7, 4, 3, 8, 9], random);

        result.Take(7).ShouldBe([0, 9, 8, 3, 2, 1, city]);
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
        first.Reverse(0, 3).Reverse(0, 3).ShouldBe(first);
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
