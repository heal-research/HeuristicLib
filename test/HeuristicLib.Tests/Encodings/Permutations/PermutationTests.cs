using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Tests.TestSupport;

namespace HEAL.HeuristicLib.Tests.Genotypes.Vectors;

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
#pragma warning disable S3220 // The ImmutableArray arguments deliberately target the params overloads.
            ("constructor from immutable array", () => new Permutation(immutable)),
            ("Create from immutable array", () => Permutation.Create(immutable)),
#pragma warning restore S3220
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

    // From code: both indices in [0, Count); Invert additionally requires end >= start, including equality.
    [Theory]
    [InlineData("Swap", -1, 2, false, new[] { 0, 1, 2 })]
    [InlineData("Swap", 0, 2, true, new[] { 2, 1, 0 })]
    [InlineData("Swap", 2, 2, true, new[] { 0, 1, 2 })]
    [InlineData("Swap", 3, 2, false, new[] { 0, 1, 2 })]
    [InlineData("Swap", 0, -1, false, new[] { 0, 1, 2 })]
    [InlineData("Swap", 0, 0, true, new[] { 0, 1, 2 })]
    [InlineData("Swap", 0, 3, false, new[] { 0, 1, 2 })]
    [InlineData("Swap", 1, 0, true, new[] { 1, 0, 2 })]
    [InlineData("Invert", -1, 2, false, new[] { 0, 1, 2 })]
    [InlineData("Invert", 0, 2, true, new[] { 2, 1, 0 })]
    [InlineData("Invert", 2, 2, true, new[] { 0, 1, 2 })]
    [InlineData("Invert", 3, 2, false, new[] { 0, 1, 2 })]
    [InlineData("Invert", 0, -1, false, new[] { 0, 1, 2 })]
    [InlineData("Invert", 0, 0, true, new[] { 0, 1, 2 })]
    [InlineData("Invert", 0, 3, false, new[] { 0, 1, 2 })]
    [InlineData("Invert", 1, 0, false, new[] { 0, 1, 2 })]
    [InlineData("Invert", 1, 2, true, new[] { 0, 2, 1 })]
    public void Transformations_FollowIndexPartition(string method, int first, int second, bool valid, int[] expected)
    {
        var input = Permutation.Range(3);
        Permutation Apply() => method == "Swap" ? input.Swap(first, second) : input.Invert(first, second);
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

    [Fact]
    public void Contains_ReturnsTrue_ForContainedValue()
    {
        Permutation permutation = Permutation.Create(2, 0, 1);

        permutation.Contains(0).ShouldBeTrue();
        permutation.Contains(1).ShouldBeTrue();
        permutation.Contains(2).ShouldBeTrue();
    }

    [Fact]
    public void Contains_ReturnsFalse_ForMissingValue()
    {
        Permutation permutation = Permutation.Create(2, 0, 1);

        permutation.Contains(3).ShouldBeFalse();
        permutation.Contains(-1).ShouldBeFalse();
    }

    [Fact]
    public void CreateRandom_LengthZero_ReturnsEmptyPermutation()
    {
        var rng = new StubRandomNumberGenerator();

        var permutation = Permutation.CreateRandom(0, rng);

        permutation.ShouldBeEmpty();
    }

    [Fact]
    public void CreateRandom_ReturnsValidPermutationOfRequestedLength()
    {
        var rng = new StubRandomNumberGenerator(0.0, 0.0, 0.0, 0.0);

        var permutation = Permutation.CreateRandom(5, rng);

        permutation.Count.ShouldBe(5);
        permutation.OrderBy(x => x).ShouldBe(Enumerable.Range(0, 5).OrderBy(x => x));
    }

    [Fact]
    public void CreateRandom_WithAlwaysZeroIndices_ProducesDeterministicPermutation()
    {
        var rng = new StubRandomNumberGenerator(0.0, 0.0, 0.0);

        var permutation = Permutation.CreateRandom(4, rng);

        permutation.ToArray().ShouldBe(new[] { 1, 2, 3, 0 });
    }

    [Fact]
    public void Invert_ReversesInclusiveRangeWithoutChangingOriginal()
    {
        var permutation = Permutation.Create(0, 1, 2, 3, 4);

        var result = permutation.Invert(1, 3);

        result.ShouldBe(Permutation.Create(0, 3, 2, 1, 4));
        permutation.ShouldBe(Permutation.Create(0, 1, 2, 3, 4));
    }

    [Fact]
    public void InvertRandomRange_ReversesBetweenTwoDistinctPositions()
    {
        var permutation = Permutation.Create(0, 1, 2, 3, 4);
        var random = new StubRandomNumberGenerator(0.3, 0.9);

        var result = permutation.InvertRandomRange(random);

        result.ShouldBe(Permutation.Create(0, 4, 3, 2, 1));
        Permutation.Create(0, 1).InvertRandomRange(new StubRandomNumberGenerator(0, 0)).ShouldBe(Permutation.Create(1, 0));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void RandomTransformations_WhenPermutationIsTooShort_ReturnOriginalWithoutUsingRandom(int length)
    {
        var permutation = Permutation.Range(length);
        var random = new ThrowingRandomNumberGenerator();

        permutation.SwapRandomIndices(random).ShouldBeSameAs(permutation);
        permutation.InvertRandomRange(random).ShouldBeSameAs(permutation);
    }

    [Fact]
    public void SwapRandomIndices_WhenIndicesDiffer_SwapsThem()
    {
        Permutation permutation = Permutation.Create(0, 1, 2, 3);
        var rng = new StubRandomNumberGenerator(0.3, 0.9);

        var result = permutation.SwapRandomIndices(rng);

        result.ToArray().ShouldBe(new[] { 0, 3, 2, 1 });
        permutation.ToArray().ShouldBe(new[] { 0, 1, 2, 3 });
    }

    [Fact]
    public void SwapRandomIndices_SkipsTheFirstIndexWhenDrawingTheSecond()
    {
        Permutation permutation = Permutation.Create(0, 1, 2, 3);
        var rng = new StubRandomNumberGenerator(0.5, 0.7);

        var result = permutation.SwapRandomIndices(rng);

        result.ToArray().ShouldBe(new[] { 0, 1, 3, 2 });
    }

    [Fact]
    public void SwapRandomIndices_ResultIsStillValidPermutation()
    {
        Permutation permutation = Permutation.Create(3, 1, 0, 2);
        var rng = new StubRandomNumberGenerator(0.0, 0.6);

        var result = permutation.SwapRandomIndices(rng);

        result.Count.ShouldBe(4);
        result.OrderBy(x => x).ShouldBe(new[] { 0, 1, 2, 3 });
    }

    private sealed class StubRandomNumberGenerator : IRandomNumberGenerator
    {
        private readonly Queue<double> values;

        public StubRandomNumberGenerator(params double[] values)
        {
            this.values = new Queue<double>(values);
        }

        public int NextInt() => throw new NotSupportedException();

        public IRandomNumberGenerator Fork(ulong forkKey) => throw new NotSupportedException();

        public double NextDouble() => values.Count == 0 ? 0.0 : values.Dequeue();
    }

    private sealed class ThrowingRandomNumberGenerator : IRandomNumberGenerator
    {
        public int NextInt() => throw new InvalidOperationException();

        public IRandomNumberGenerator Fork(ulong forkKey) => throw new InvalidOperationException();

        public double NextDouble() => throw new InvalidOperationException();
    }
}
