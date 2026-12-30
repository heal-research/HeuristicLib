using HEAL.HeuristicLib.Permutations;
using HEAL.HeuristicLib.Tests.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Permutations;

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
        PartiallyMatchedCrossover.Cross(Permutation.Range(8), [2, 6, 4, 0, 5, 7, 1, 3], new SequenceRandomNumberGenerator(1.5 / 5, 3.5 / 10))
            .ShouldBe(Permutation.Create(2, 6, 7, 3, 4, 5, 1, 0));
        PartiallyMatchedCrossover.Cross(Permutation.Range(10), [2, 5, 6, 0, 9, 1, 3, 8, 4, 7], new SequenceRandomNumberGenerator(1.5 / 7, 5.5 / 12))
            .ShouldBe(Permutation.Create(2, 1, 3, 0, 9, 5, 6, 7, 4, 8));
    }

    // Lengths below four allow every segment of at least two positions. Longer ones keep two positions outside it.
    // The midpoints of the grid cover both draws evenly, because its size is divisible by every range drawn from.
    [Theory]
    [InlineData(2, 2, 1)]
    [InlineData(3, 6, 3)]
    [InlineData(4, 6, 3)]
    [InlineData(8, 10, 25)]
    public void PartiallyMatched_DrawsEverySegmentEquallyOften(int length, int gridSize, int segmentCount)
    {
        double[] draws = [.. Enumerable.Range(0, gridSize).Select(index => (index + 0.5) / gridSize)];

        var counts = (
            from first in draws
            from second in draws
            select PartiallyMatchedCrossover.DrawSegment(length, new SequenceRandomNumberGenerator(first, second)))
            .CountBy(segment => segment)
            .ToArray();

        var maximumSegmentLength = length < 4 ? length : length - 2;
        counts.ShouldAllBe(pair => 0 <= pair.Key.Start && pair.Key.End < length);
        counts.ShouldAllBe(pair => pair.Key.End - pair.Key.Start + 1 >= 2 && pair.Key.End - pair.Key.Start + 1 <= maximumSegmentLength);
        counts.Select(pair => pair.Value).ShouldBe(Enumerable.Repeat(gridSize * gridSize / segmentCount, segmentCount));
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

    [Fact]
    public void Crossovers_HandleLengthsBeyondStackAllocationBudget()
    {
        const int length = 400;
        var random = RandomNumberGenerator.Create(13);
        var first = Permutation.CreateRandom(length, random);
        var second = Permutation.CreateRandom(length, random);

        foreach (var crossover in crossovers)
            crossover(first, second, random).Order().ShouldBe(Enumerable.Range(0, length));
    }

    [Theory]
    [InlineData(200)]
    [InlineData(201)]
    [InlineData(256)]
    [InlineData(257)]
    public void OrderBasedCrossover_MatchesOrderedListReferenceAcrossThresholds(int length)
    {
        var setup = RandomNumberGenerator.Create(100 + length);
        var parent1 = Permutation.CreateRandom(length, setup);
        var parent2 = Permutation.CreateRandom(length, setup);

        var actualRng = RandomNumberGenerator.Create(200 + length);
        var actual = OrderBasedCrossover.Cross(parent1, parent2, actualRng);

        var refRng = RandomNumberGenerator.Create(200 + length);
        var count = refRng.NextInt(length + 1);
        Permutation expected;
        if (count == 0)
        {
            expected = parent2;
        }
        else
        {
            var pool = Enumerable.Range(0, length).ToList();
            var selected = new bool[length];
            for (var i = 0; i < count; i++)
            {
                var idx = refRng.NextInt(pool.Count);
                selected[parent1[pool[idx]]] = true;
                pool.RemoveAt(idx);
            }

            var result = parent2.ToArray();
            var cursor = 0;
            for (var i = 0; i < length; i++)
            {
                if (!selected[result[i]])
                    continue;
                while (!selected[parent1[cursor]])
                    cursor++;
                result[i] = parent1[cursor++];
            }

            expected = Permutation.FromOwnedArray(result);
        }

        actual.ShouldBe(expected);
        actualRng.NextUInt64().ShouldBe(refRng.NextUInt64());
    }

    [Theory]
    [InlineData(128)]
    [InlineData(129)]
    public void UniformLikeCrossover_MatchesOrderedListReferenceAcrossGapThresholds(int gapCount)
    {
        // Three blocks of length gapCount force exact gapCount gaps:
        // Block A uses k from parent1, Block B uses gapCount + k from parent2,
        // so Block C finds both values already used and leaves exactly gapCount gaps.
        var n = 3 * gapCount;
        var a = new int[n];
        var b = new int[n];
        for (var k = 0; k < gapCount; k++)
        {
            a[k] = k;
            b[k] = (2 * gapCount) + k;
            a[gapCount + k] = (2 * gapCount) + k;
            b[gapCount + k] = gapCount + k;
            a[(2 * gapCount) + k] = gapCount + k;
            b[(2 * gapCount) + k] = k;
        }

        var parent1 = Permutation.FromOwnedArray(a);
        var parent2 = Permutation.FromOwnedArray(b);
        var draws = new double[(3 * gapCount) + 1];
        for (var k = 0; k < gapCount; k++)
            draws[k] = 0.0;
        for (var k = 0; k < gapCount; k++)
            draws[gapCount + k] = 0.9;
        var fillRng = RandomNumberGenerator.Create(500 + gapCount);
        for (var k = 0; k < gapCount; k++)
            draws[(2 * gapCount) + k] = fillRng.NextDouble();
        draws[3 * gapCount] = 0.42;

        var actualRng = new SequenceRandomNumberGenerator(draws);
        var actual = UniformLikeCrossover.Cross(parent1, parent2, actualRng);

        var refRng = new SequenceRandomNumberGenerator(draws);
        var expected = UniformLikeReference(parent1, parent2, refRng, out var observedGaps);

        observedGaps.ShouldBe(gapCount);
        actual.ShouldBe(expected);
        actualRng.NextDouble().ShouldBe(0.42);
    }

    [Fact]
    public void FenwickTree_SelectAndRemoveMatchesOrderedList()
    {
        const int size = 300;
        var list = Enumerable.Range(0, size).ToList();
        var buffer = new int[size + 1];
        var tree = new HEAL.HeuristicLib.Numerics.FenwickTree(buffer, size);
        var rng = RandomNumberGenerator.Create(99);

        for (var remaining = size; remaining > 0; remaining--)
        {
            var rank = rng.NextInt(remaining);
            var expected = list[rank];
            list.RemoveAt(rank);
            tree.SelectAndRemove(rank).ShouldBe(expected);
        }
    }

    private static Permutation UniformLikeReference(
        Permutation parent1, Permutation parent2, IRandomNumberGenerator random, out int gapCount)
    {
        var length = parent1.Count;
        var result = new int[length];
        var used = new bool[length];
        var gaps = new List<int>();
        for (var i = 0; i < length; i++)
        {
            var first = parent1[i];
            var second = parent2[i];
            int chosen;
            if (first == second)
                chosen = first;
            else if (!used[first] && !used[second])
                chosen = random.NextBool() ? first : second;
            else if (!used[first])
                chosen = first;
            else if (!used[second])
                chosen = second;
            else
            {
                gaps.Add(i);
                continue;
            }

            result[i] = chosen;
            used[chosen] = true;
        }

        gapCount = gaps.Count;
        for (var value = 0; value < length; value++)
        {
            if (used[value])
                continue;
            var idx = random.NextInt(gaps.Count);
            result[gaps[idx]] = value;
            gaps.RemoveAt(idx);
        }

        return Permutation.FromOwnedArray(result);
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

    // At length three all positions rotate. For longer inputs the third position can fall before, between or after
    // the two already chosen positions, which skips them in ascending order whichever of them was drawn first.
    [Theory]
    [InlineData(0.0, 0.0, 0.0, new[] { 1, 2, 0 })]
    [InlineData(0.25, 0.5, 0.0, new[] { 1, 3, 2, 0, 4 })]
    [InlineData(0.25, 0.5, 0.5, new[] { 0, 3, 1, 2, 4 })]
    [InlineData(0.25, 0.5, Boundaries.JustBelowOne, new[] { 0, 3, 2, 4, 1 })]
    [InlineData(0.625, 0.25, 0.5, new[] { 0, 2, 3, 1, 4 })]
    [InlineData(0.625, 0.25, Boundaries.JustBelowOne, new[] { 0, 4, 2, 1, 3 })]
    public void Swap3_RotatesThreeDistinctPositions(double first, double second, double third, int[] expected)
    {
        var random = new SequenceRandomNumberGenerator(first, second, third);

        Swap3Mutator.Mutate(Permutation.Range(expected.Length), random).ToArray().ShouldBe(expected);
    }

    // The three cycles are (0, 1), (2, 3) and (4, 5). A draw of 0.5 starts with the first parent.
    [Theory]
    [InlineData(0.49999999999999994, new[] { 0, 2, 5, 1, 4, 3 })]
    [InlineData(0.5, new[] { 2, 0, 1, 5, 3, 4 })]
    public void Cyclic_AlternatesWholeCycles(double draw, int[] expected)
    {
        CyclicCrossover.Cross([2, 0, 5, 1, 3, 4], [0, 2, 1, 5, 4, 3], new SequenceRandomNumberGenerator(draw))
            .ToArray().ShouldBe(expected);
    }

    // Starting at either end copies just that cycle from the first parent, including a wrap back to its start.
    [Theory]
    [InlineData(0.0, new[] { 2, 0, 1, 5, 4, 3 })]
    [InlineData(Boundaries.JustBelowOne, new[] { 0, 2, 1, 5, 3, 4 })]
    public void Cyclic2_CopiesOnlyTheSelectedCycle(double draw, int[] expected)
    {
        CyclicCrossover2.Cross([2, 0, 5, 1, 3, 4], [0, 2, 1, 5, 4, 3], new SequenceRandomNumberGenerator(draw))
            .ToArray().ShouldBe(expected);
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
    }
}
