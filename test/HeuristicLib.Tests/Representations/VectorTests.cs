using HEAL.HeuristicLib.BoolVectors;
using HEAL.HeuristicLib.IntegerVectors;
using HEAL.HeuristicLib.Permutations;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.Representations;

namespace HEAL.HeuristicLib.Tests.Representations;

public sealed class VectorTests
{

    // Lengths: 0 is empty, 1 is the broadcast scalar, 2 and 3 are distinct non-scalar lengths.
    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(0, 1, 0)]
    [InlineData(1, 0, 0)]
    [InlineData(1, 1, 1)]
    [InlineData(1, 3, 3)]
    [InlineData(3, 1, 3)]
    [InlineData(3, 3, 3)]
    [InlineData(2, 3, null)]
    [InlineData(0, 2, null)]
    public void PairBroadcasting_FollowsTheScalarRule(int leftLength, int rightLength, int? expectedLength)
    {
        var left = OfLength(leftLength);
        var right = OfLength(rightLength);

        Vector.AreBroadcastable(left, right).ShouldBe(expectedLength is not null);
        if (expectedLength is int length)
            Vector.BroadcastLength(left, right).ShouldBe(length);
        else
            Should.Throw<ArgumentException>(() => Vector.BroadcastLength(left, right)).Message.ShouldContain("broadcastable");
    }

    [Theory]
    [InlineData(new[] { 3 }, 3)]
    [InlineData(new[] { 1, 1 }, 1)]
    [InlineData(new[] { 1, 0 }, 0)]
    [InlineData(new[] { 0, 1 }, 0)]
    [InlineData(new[] { 1, 3, 1, 3 }, 3)]
    [InlineData(new[] { 2, 3 }, null)]
    [InlineData(new[] { 1, 2, 3 }, null)]
    public void ManyVectorBroadcasting_FollowsTheScalarRule(int[] lengths, int? expectedLength)
    {
        var first = OfLength(lengths[0]);
        Vector[] others = [.. lengths.Skip(1).Select(OfLength)];

        Vector.TryGetBroadcastLength(first, others, out var length).ShouldBe(expectedLength is not null);
        length.ShouldBe(expectedLength ?? 0);
        Vector.AreBroadcastable(first, others).ShouldBe(expectedLength is not null);
        if (expectedLength is not null)
            Vector.BroadcastLength(first, others).ShouldBe(length);
        else
            Should.Throw<ArgumentException>(() => Vector.BroadcastLength(first, others)).Message.ShouldContain("broadcastable");
    }

    [Theory]
    [InlineData(3, new[] { 1, 3, 3 }, true)]
    [InlineData(2, new[] { 1, 3 }, false)]
    [InlineData(1, new[] { 1 }, true)]
    [InlineData(1, new[] { 2 }, false)]
    [InlineData(0, new int[0], true)]
    [InlineData(0, new[] { 0, 1 }, true)]
    [InlineData(-1, new int[0], false)]
    public void BroadcastingToALength_AcceptsScalarsAndThatLength(int length, int[] lengths, bool expected)
    {
        Vector[] vectors = [.. lengths.Select(OfLength)];

        Vector.AreBroadcastableTo(length, vectors).ShouldBe(expected);
    }

    // A scalar supplies its element for every coordinate. Any other length, also zero, has one element per coordinate.
    [Theory]
    [InlineData(new[] { 7 }, 0, 7)]
    [InlineData(new[] { 7 }, 1, 7)]
    [InlineData(new[] { 7 }, int.MaxValue, 7)]
    [InlineData(new[] { 7, 8 }, 0, 7)]
    [InlineData(new[] { 7, 8 }, 1, 8)]
    [InlineData(new[] { 7, 8 }, 2, null)]
    [InlineData(new int[0], 0, null)]
    public void BroadcastAt_ReadsTheCoordinateOrTheScalar(int[] elements, int dimension, int? expected)
    {
        var vector = IntegerVector.Create(elements);

        if (expected is int element)
            vector.BroadcastAt(dimension).ShouldBe(element);
        else
            Should.Throw<IndexOutOfRangeException>(() => vector.BroadcastAt(dimension));
    }

    private static IntegerVector OfLength(int length) => IntegerVector.Create(Enumerable.Range(0, length));

    [Fact]
    public void All_IsAvailableForEveryElementType()
    {
        IntegerVector.Create(1, 2, 3).All(static value => value > 0).ShouldBeTrue();
        BoolVector.Create(true, false).All(static value => value).ShouldBeFalse();
    }

    // Create([...]) fits several overloads, so this test fails to compile when none of them is preferred.
    [Fact]
    public void Create_AcceptsACollectionExpression()
    {
#pragma warning disable S3878 // The collection expressions are what this test is about.
        RealVector.Create([1, 2]).ShouldBe(RealVector.Create(1, 2));
        IntegerVector.Create([1, 2]).ShouldBe(IntegerVector.Create(1, 2));
        BoolVector.Create([true, false]).ShouldBe(BoolVector.Create(true, false));
        Permutation.Create([1, 0]).ShouldBe(Permutation.Create(1, 0));
#pragma warning restore S3878
    }

    [Fact]
    public void DefaultImmutableArrays_AreNormalizedToEmptyVectors()
    {
        ImmutableArray<bool> boolElements = default;
        ImmutableArray<int> integerElements = default;
        ImmutableArray<double> realElements = default;

#pragma warning disable S3220 // The ImmutableArray overload is intentionally selected.
        new BoolVector(boolElements).ShouldBeEmpty();
        new IntegerVector(integerElements).ShouldBeEmpty();
        new RealVector(realElements).ShouldBeEmpty();
        new Permutation(integerElements).ShouldBeEmpty();
#pragma warning restore S3220
    }
}
