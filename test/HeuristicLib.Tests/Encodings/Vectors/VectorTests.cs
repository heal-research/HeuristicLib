using HEAL.HeuristicLib.Encodings.BoolVectors;
using HEAL.HeuristicLib.Encodings.IntegerVectors;
using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Encodings.Vectors;

namespace HEAL.HeuristicLib.Tests.Genotypes.Vectors;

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
    [InlineData(3, 2, null)]
    [InlineData(0, 2, null)]
    [InlineData(2, 0, null)]
    public void PairBroadcasting_FollowsTheScalarRule(int leftLength, int rightLength, int? expectedLength)
    {
        var left = OfLength(leftLength);
        var right = OfLength(rightLength);

        Vector.AreBroadcastable(left, right).ShouldBe(expectedLength is not null);
        if (expectedLength is { } length)
            Vector.BroadcastLength(left, right).ShouldBe(length);
        else
            Should.Throw<ArgumentException>(() => Vector.BroadcastLength(left, right)).Message.ShouldContain("broadcastable");
    }

    [Theory]
    [InlineData(new[] { 3 }, 3)]
    [InlineData(new[] { 1 }, 1)]
    [InlineData(new[] { 1, 1 }, 1)]
    [InlineData(new[] { 1, 0 }, 0)]
    [InlineData(new[] { 0, 1 }, 0)]
    [InlineData(new[] { 1, 3, 1, 3 }, 3)]
    [InlineData(new[] { 3, 1, 1 }, 3)]
    [InlineData(new[] { 2, 3 }, null)]
    [InlineData(new[] { 1, 2, 3 }, null)]
    [InlineData(new[] { 2, 1, 3 }, null)]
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
    [InlineData(-1, new[] { 1 }, false)]
    public void BroadcastingToALength_AcceptsScalarsAndThatLength(int length, int[] lengths, bool expected)
    {
        Vector[] vectors = [.. lengths.Select(OfLength)];

        Vector.AreBroadcastableTo(length, vectors).ShouldBe(expected);
    }

    private static IntegerVector OfLength(int length) => IntegerVector.Create(Enumerable.Range(0, length));

    [Fact]
    public void All_IsAvailableForEveryElementType()
    {
        IntegerVector.Create(1, 2, 3).All(static value => value > 0).ShouldBeTrue();
        BoolVector.Create(true, false).All(static value => value).ShouldBeFalse();
    }

    [Fact]
    public void DirectEnumeration_ReturnsAllElements()
    {
        var vector = IntegerVector.Create(1, 2, 3);
        var elements = new List<int>();

        foreach (var element in vector)
        {
            elements.Add(element);
        }

        elements.ShouldBe([1, 2, 3]);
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
