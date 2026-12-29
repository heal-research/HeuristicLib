using HEAL.HeuristicLib.Permutations;
using HEAL.HeuristicLib.Tests.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Permutations;

public sealed class PermutationTests
{
    [Fact]
    public void Construction_ValidatesALongPermutationWithoutExhaustingTheStack()
    {
        const int length = 1_000_000;

        ConstrainedStack.Run(() => Permutation.Create(Enumerable.Range(0, length)).Count.ShouldBe(length));
    }

    public static TheoryData<string, int[], bool> ValidityCases => new()
    {
        { "empty", [], true },
        { "single element", [0], true },
        { "non-identity order", [2, 0, 1, 3], true },
        { "duplicate", [0, 1, 1], false },
        { "negative", [0, -1, 1], false },
        { "at the exclusive upper bound", [0, 1, 3], false },
        { "missing element", [0, 2], false },
    };

    [Theory]
    [MemberData(nameof(ValidityCases))]
    public void Construction_ValidatesEveryEntryPoint(string inputCase, int[] elements, bool valid)
    {
        var immutable = elements.ToImmutableArray();
        (string Name, Func<Permutation> Construct)[] constructors =
        [
#pragma warning disable S3220 // The ImmutableArray argument deliberately targets the params overload.
            ("constructor from immutable array", () => new Permutation(immutable)),
#pragma warning restore S3220
            ("Create from immutable array", () => Permutation.Create(immutable)),
            ("constructor from enumerable", () => new Permutation((IEnumerable<int>)elements)),
            ("Create from enumerable", () => Permutation.Create((IEnumerable<int>)elements)),
            ("FromOwnedArray", () => Permutation.FromOwnedArray([.. elements])),
        ];

        foreach (var (name, construct) in constructors)
        {
            var description = $"{name} with {inputCase} input";
            if (valid)
                construct().ToArray().ShouldBe(elements, description);
            else
                Should.Throw<ArgumentException>(() => _ = construct(), description);
        }
    }

    // From code: both indices in [0, Count); Reverse additionally requires end >= start, including equality.
    [Theory]
    [InlineData("Swap", -1, 2, false, new[] { 0, 1, 2 })]
    [InlineData("Swap", 0, 2, true, new[] { 2, 1, 0 })]
    [InlineData("Swap", 2, 2, true, new[] { 0, 1, 2 })]
    [InlineData("Swap", 3, 2, false, new[] { 0, 1, 2 })]
    [InlineData("Swap", 0, -1, false, new[] { 0, 1, 2 })]
    [InlineData("Swap", 0, 0, true, new[] { 0, 1, 2 })]
    [InlineData("Swap", 0, 3, false, new[] { 0, 1, 2 })]
    [InlineData("Swap", 1, 0, true, new[] { 1, 0, 2 })]
    [InlineData("Reverse", -1, 2, false, new[] { 0, 1, 2 })]
    [InlineData("Reverse", 0, 2, true, new[] { 2, 1, 0 })]
    [InlineData("Reverse", 2, 2, true, new[] { 0, 1, 2 })]
    [InlineData("Reverse", 3, 2, false, new[] { 0, 1, 2 })]
    [InlineData("Reverse", 0, -1, false, new[] { 0, 1, 2 })]
    [InlineData("Reverse", 0, 0, true, new[] { 0, 1, 2 })]
    [InlineData("Reverse", 0, 3, false, new[] { 0, 1, 2 })]
    [InlineData("Reverse", 1, 0, false, new[] { 0, 1, 2 })]
    [InlineData("Reverse", 1, 2, true, new[] { 0, 2, 1 })]
    public void Transformations_FollowIndexPartition(string method, int first, int second, bool valid, int[] expected)
    {
        var input = Permutation.Range(3);
        Permutation Apply() => method == "Swap" ? input.Swap(first, second) : input.Reverse(first, second);
        if (valid)
        {
            Apply().ToArray().ShouldBe(expected);
            input.ToArray().ShouldBe([0, 1, 2]);
        }
        else
            Should.Throw<ArgumentOutOfRangeException>(() => Apply());
    }

    [Fact]
    public void Range_CreatesIdentityPermutation()
    {
        var permutation = Permutation.Range(5);

        permutation.ToArray().ShouldBe(new[] { 0, 1, 2, 3, 4 });
    }

    // A permutation contains exactly the integers in [0, length), regardless of their positions.
    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(3, false)]
    public void Contains_ChecksTheElementRange(int value, bool expected)
    {
        Permutation.Create(2, 0, 1).Contains(value).ShouldBe(expected);
    }

    [Fact]
    public void NextPermutation_RejectsNegativeLength()
    {
        var random = RandomNumberGenerator.Create(1);

        Should.Throw<ArgumentOutOfRangeException>(() => random.NextPermutation(-1));
    }

    // No shuffle below length two. Choosing index zero at every step rotates the identity left once.
    [Theory]
    [InlineData(0, new int[0])]
    [InlineData(1, new[] { 0 })]
    [InlineData(2, new[] { 1, 0 })]
    [InlineData(4, new[] { 1, 2, 3, 0 })]
    public void CreateRandom_ShufflesTheIdentity(int length, int[] expected)
    {
        var random = new SequenceRandomNumberGenerator(new double[Math.Max(0, length - 1)]);

        Permutation.CreateRandom(length, random).ToArray().ShouldBe(expected);
    }

    // start in [0, Count); end in [start, Count); destination in [0, Count - (end - start + 1)].
    [Theory]
    [InlineData(1, 2, 0, new[] { 1, 2, 0, 3 })]
    [InlineData(1, 2, 1, new[] { 0, 1, 2, 3 })]
    [InlineData(1, 2, 2, new[] { 0, 3, 1, 2 })]
    [InlineData(1, 1, 3, new[] { 0, 2, 3, 1 })]
    [InlineData(0, 3, 0, new[] { 0, 1, 2, 3 })]
    public void Translocate_MovesTheSegmentToBeginAtTheDestination(int start, int end, int destination, int[] expected)
    {
        var input = Permutation.Range(4);

        input.Translocate(start, end, destination).ToArray().ShouldBe(expected);
        input.ToArray().ShouldBe([0, 1, 2, 3]);
    }

    // Checked in order start, end, destination, so the first argument outside its range is named.
    [Theory]
    [InlineData(-1, 1, 0, "start")]
    [InlineData(4, 3, 0, "start")]
    [InlineData(2, 1, 0, "end")]
    [InlineData(0, 4, 0, "end")]
    [InlineData(1, 2, -1, "destination")]
    [InlineData(1, 2, 3, "destination")]
    public void Translocate_NamesTheFirstArgumentOutsideItsRange(int start, int end, int destination, string parameter)
    {
        Should.Throw<ArgumentOutOfRangeException>(() => Permutation.Range(4).Translocate(start, end, destination))
            .ParamName.ShouldBe(parameter);
    }

    [Theory]
    [InlineData(new int[0], new int[0])]
    [InlineData(new[] { 0 }, new[] { 0 })]
    [InlineData(new[] { 1, 0 }, new[] { 1, 0 })]
    [InlineData(new[] { 2, 0, 3, 1 }, new[] { 1, 3, 0, 2 })]
    public void Inverse_MapsEachElementToItsPosition(int[] elements, int[] expected)
    {
        Permutation.Create(elements).Inverse().ToArray().ShouldBe(expected);
    }

    [Fact]
    public void Reverse_ReversesInclusiveRangeWithoutChangingOriginal()
    {
        var permutation = Permutation.Create(0, 1, 2, 3, 4);

        var result = permutation.Reverse(1, 3);

        result.ShouldBe(Permutation.Create(0, 3, 2, 1, 4));
        permutation.ShouldBe(Permutation.Create(0, 1, 2, 3, 4));
    }

    [Fact]
    public void ReverseRandomRange_ReversesBetweenTwoDistinctPositions()
    {
        var permutation = Permutation.Create(0, 1, 2, 3, 4);
        var random = new SequenceRandomNumberGenerator(0.3, 0.9);

        var result = permutation.ReverseRandomRange(random);

        result.ShouldBe(Permutation.Create(0, 4, 3, 2, 1));
        Permutation.Create(0, 1).ReverseRandomRange(new SequenceRandomNumberGenerator(0, 0)).ShouldBe(Permutation.Create(1, 0));
    }

    // Empty and singleton permutations have no pair of distinct positions.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void RandomTransformations_WhenPermutationIsTooShort_ReturnOriginalWithoutUsingRandom(int length)
    {
        var permutation = Permutation.Range(length);
        var random = new ThrowingRandomNumberGenerator();

        permutation.SwapRandomIndices(random).ShouldBeSameAs(permutation);
        permutation.ReverseRandomRange(random).ShouldBeSameAs(permutation);
    }

    // The second draw skips the first index, including when both draws select the same rank.
    [Theory]
    [InlineData(0.3, 0.9, new[] { 0, 3, 2, 1 })]
    [InlineData(0.5, 0.7, new[] { 0, 1, 3, 2 })]
    [InlineData(Boundaries.JustBelowOne, 0.0, new[] { 3, 1, 2, 0 })]
    public void SwapRandomIndices_SwapsTwoDistinctPositions(double first, double second, int[] expected)
    {
        var parent = Permutation.Range(4);

        parent.SwapRandomIndices(new SequenceRandomNumberGenerator(first, second)).ToArray().ShouldBe(expected);
        parent.ToArray().ShouldBe([0, 1, 2, 3]);
    }

    private sealed class ThrowingRandomNumberGenerator : IRandomNumberGenerator
    {
        public ulong NextUInt64() => throw new InvalidOperationException();

        public IRandomNumberGenerator Fork(ulong forkKey) => throw new InvalidOperationException();

        public double NextDouble() => throw new InvalidOperationException();
    }
}
