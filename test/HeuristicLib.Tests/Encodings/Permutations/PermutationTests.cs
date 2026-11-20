using HEAL.HeuristicLib.Encodings.Permutations;

namespace HEAL.HeuristicLib.Tests.Genotypes.Vectors;

public sealed class PermutationTests
{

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
    public void Constructor_ValidPermutation_CreatesInstance()
    {
        Permutation permutation = Permutation.Create(2, 0, 1, 3);

        permutation.Count.ShouldBe(4);
        permutation.ToArray().ShouldBe(new[] { 2, 0, 1, 3 });
    }

    [Fact]
    public void Constructor_EmptyPermutation_IsValid()
    {
        Permutation permutation = Permutation.Create();

        permutation.Count.ShouldBe(0);
        permutation.ShouldBeEmpty();
    }

    [Fact]
    public void Constructor_WithDuplicate_ThrowsArgumentException()
    {
        Should.Throw<ArgumentException>(() => new Permutation(0, 1, 1));
    }

    [Fact]
    public void Constructor_WithNegativeValue_ThrowsArgumentException()
    {
        Should.Throw<ArgumentException>(() => new Permutation(0, -1, 1));
    }

    [Fact]
    public void Constructor_WithValueTooLarge_ThrowsArgumentException()
    {
        Should.Throw<ArgumentException>(() => new Permutation(0, 1, 3));
    }

    [Fact]
    public void Constructor_WithMissingValue_ThrowsArgumentException()
    {
        Should.Throw<ArgumentException>(() => new Permutation(0, 2));
    }

    [Fact]
    public void ImplicitConversion_FromArray_CreatesPermutation()
    {
        Permutation permutation = Permutation.Create(1, 0, 2);

        permutation.Count.ShouldBe(3);
        permutation.ToArray().ShouldBe(new[] { 1, 0, 2 });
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
    public void Enumerator_Reset_RewindsEnumeration()
    {
        Permutation permutation = Permutation.Create(2, 1, 0);
        using var enumerator = ((IEnumerable<int>)permutation).GetEnumerator();

        enumerator.MoveNext().ShouldBeTrue();
        enumerator.Current.ShouldBe(2);

        enumerator.MoveNext().ShouldBeTrue();
        enumerator.Current.ShouldBe(1);

        enumerator.Reset();

        enumerator.MoveNext().ShouldBeTrue();
        enumerator.Current.ShouldBe(2);
    }

    [Fact]
    public void FromOwnedArray_ValidPermutation_CreatesInstance()
    {
        var elements = new[] { 1, 2, 0 };

        var permutation = Permutation.FromOwnedArray(elements);

        permutation.ToArray().ShouldBe(new[] { 1, 2, 0 });
    }

    [Fact]
    public void FromOwnedArray_InvalidPermutation_ThrowsArgumentException()
    {
        var elements = new[] { 1, 1, 0 };

        Should.Throw<ArgumentException>(() => Permutation.FromOwnedArray(elements));
    }

    [Theory]
    [InlineData(0, 1, 1)]
    [InlineData(0, -1, 1)]
    [InlineData(0, 1, 3)]
    [InlineData(0, 2)]
    public void Create_InvalidPermutation_ThrowsArgumentException(params int[] elements)
    {
        Should.Throw<ArgumentException>(() => Permutation.Create(elements));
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
    public void InvertRandomRange_DrawsEndFromStartToCount()
    {
        var permutation = Permutation.Create(0, 1, 2, 3, 4);
        var random = new StubRandomNumberGenerator(0.3, 0.9);

        var result = permutation.InvertRandomRange(random);

        result.ShouldBe(Permutation.Create(0, 4, 3, 2, 1));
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
    public void SwapRandomIndices_WhenIndicesEqual_ReturnsEqualPermutation()
    {
        Permutation permutation = Permutation.Create(0, 1, 2, 3);
        var rng = new StubRandomNumberGenerator(0.6, 0.6);

        var result = permutation.SwapRandomIndices(rng);

        result.ToArray().ShouldBe(new[] { 0, 1, 2, 3 });
        result.ShouldBe(permutation);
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
