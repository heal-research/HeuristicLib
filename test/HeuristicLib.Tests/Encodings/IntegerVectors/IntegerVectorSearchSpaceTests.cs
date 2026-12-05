using HEAL.HeuristicLib.Encodings.IntegerVectors;
using HEAL.HeuristicLib.Encodings.RealVectors;

namespace HEAL.HeuristicLib.Tests.SearchSpaces.Vectors;

public class IntegerVectorSearchSpaceTests
{
    [Theory]
    [InlineData(2, 3)]
    [InlineData(3, 2)]
    [InlineData(4, 3)]
    [InlineData(3, 4)]
    public void Constructor_RejectsEitherIncompatibleBoundLength(int minimumCount, int maximumCount)
    {
        var minimum = IntegerVector.Create(new int[minimumCount]);
        var maximum = IntegerVector.Create(new int[maximumCount]);

        Should.Throw<ArgumentException>(() => new IntegerVectorSearchSpace(3, minimum, maximum));
    }

    // Inverted scalar bounds and an inverted last coordinate.
    [Theory]
    [InlineData(new[] { 1 }, new[] { 0 })]
    [InlineData(new[] { 0, 0, 2 }, new[] { 1, 1, 1 })]
    public void Constructor_RejectsInvertedBounds(int[] minimum, int[] maximum)
    {
        Should.Throw<ArgumentException>(() => new IntegerVectorSearchSpace(3, IntegerVector.Create(minimum), IntegerVector.Create(maximum)));
    }

    // A zero-length space still takes bounds of length 1 or of its own length 0.
    [Fact]
    public void Constructor_RejectsNonBroadcastableBoundsForZeroLength()
    {
        Should.Throw<ArgumentException>(() => new IntegerVectorSearchSpace(0, [0, 0], [1]));
        Should.Throw<ArgumentException>(() => new IntegerVectorSearchSpace(0, [0], [1, 1]));
    }

    // One row per rule: each bound's length, the order at an existing coordinate, and lengths and order at length 0.
    [Theory]
    [InlineData(3, new[] { 0, 1, 2 }, new[] { 5 }, true)]
    [InlineData(3, new[] { 1 }, new[] { 1 }, true)]
    [InlineData(0, new[] { 1 }, new[] { 0 }, true)]
    [InlineData(3, new[] { 0, 0 }, new[] { 1 }, false)]
    [InlineData(3, new[] { 0 }, new[] { 1, 1 }, false)]
    [InlineData(0, new[] { 0, 0 }, new[] { 1 }, false)]
    [InlineData(3, new[] { 0, 0, 2 }, new[] { 1 }, false)]
    public void AreValidBounds_AnswersTheRuleTheGuardEnforces(int length, int[] minimum, int[] maximum, bool expected)
    {
        IntegerVector min = IntegerVector.Create(minimum);
        IntegerVector max = IntegerVector.Create(maximum);

        IntegerVectorSearchSpace.AreValidBounds(length, min, max).ShouldBe(expected);
        if (expected)
            Should.NotThrow(() => IntegerVectorSearchSpace.ThrowIfInvalidBounds(length, min, max));
        else
            Should.Throw<ArgumentException>(() => IntegerVectorSearchSpace.ThrowIfInvalidBounds(length, min, max));
    }

    [Fact]
    public void Constructor_IgnoresBoundOrderForZeroLength()
    {
        new IntegerVectorSearchSpace(0, [1], [0]).Contains([]).ShouldBeTrue();
    }

    [Fact]
    public void Constructor_AcceptsEqualBounds()
    {
        new IntegerVectorSearchSpace(3, [1], [1]).Contains([1, 1, 1]).ShouldBeTrue();
    }

    [Theory]
    [InlineData(false, false, 1, 4)]
    [InlineData(true, false, 0, 4)]
    [InlineData(false, true, 1, 10)]
    [InlineData(true, true, 0, 10)]
    public void GetBounds_BroadcastsEachBoundIndependently(bool scalarMinimum, bool scalarMaximum, int expectedMinimum, int expectedMaximum)
    {
        var minimum = scalarMinimum ? new IntegerVector(0) : new IntegerVector(0, 1, 2);
        var maximum = scalarMaximum ? new IntegerVector(10) : new IntegerVector(10, 4, 12);
        var space = new IntegerVectorSearchSpace(3, minimum, maximum);

        space.GetMinimum(1).ShouldBe(expectedMinimum);
        space.GetMaximum(1).ShouldBe(expectedMaximum);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(4, true)]
    [InlineData(5, false)]
    public void Contains_UsesInclusiveBoundsForEachPosition(int secondValue, bool expected)
    {
        var space = new IntegerVectorSearchSpace(3, new IntegerVector(0, 1, 2), new IntegerVector(10, 4, 12));

        space.Contains(new IntegerVector(0, secondValue, 12)).ShouldBe(expected);
    }

    [Theory]
    [InlineData(new[] { 0, 5, 10 }, true)]
    [InlineData(new[] { -1, 5, 10 }, false)]
    [InlineData(new[] { 0, 5, 11 }, false)]
    [InlineData(new[] { 0, 5 }, false)]
    [InlineData(new[] { 0, 5, 10, 5 }, false)]
    public void Contains_BroadcastsScalarBoundsAndRequiresExactLength(int[] values, bool expected)
    {
        var space = new IntegerVectorSearchSpace(3, 0, 10);

        space.Contains(IntegerVector.Create(values)).ShouldBe(expected);
    }

    [Fact]
    public void ImplicitConversion_ToBoundedRealVectorSearchSpace_PreservesLengthAndBounds()
    {
        int[] values = [0, 1, 2];
        int[] values1 = [10, 11, 12];
        var intSpace = new IntegerVectorSearchSpace(
          Length: 3,
          Minimum: IntegerVector.Create(values),
          Maximum: IntegerVector.Create(values1));

        BoundedRealVectorSearchSpace realSpace = intSpace;

        realSpace.Length.ShouldBe(3);
        realSpace.Minimum.ShouldBe(intSpace.Minimum);
        realSpace.Maximum.ShouldBe(intSpace.Maximum);
    }
}
