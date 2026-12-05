using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Tests.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests;

public sealed class RandomExtensionsTests
{
    // probability: never for NaN or p <= 0; true when draw < p for 0 < p < 1; always for p >= 1
    [Theory]
    [InlineData(double.NaN, 0.0, false)]
    [InlineData(double.NegativeInfinity, 0.0, false)]
    [InlineData(Boundaries.JustBelowZero, 0.0, false)]
    [InlineData(0.0, 0.0, false)]
    [InlineData(Boundaries.JustAboveZero, 0.0, true)]
    [InlineData(0.5, 0.5, false)]
    [InlineData(0.5, 0.49999999999999994, true)]
    [InlineData(Boundaries.JustBelowOne, Boundaries.JustBelowOne, false)]
    [InlineData(1.0, Boundaries.JustBelowOne, true)]
    [InlineData(Boundaries.JustAboveOne, Boundaries.JustBelowOne, true)]
    [InlineData(double.PositiveInfinity, Boundaries.JustBelowOne, true)]
    public void NextBool_FollowsItsPartition(double probability, double draw, bool expected)
    {
        new SequenceRandomNumberGenerator(draw).NextBool(probability).ShouldBe(expected);
    }

    // From code: high <= low returns low without a draw; otherwise floor(draw * range), inclusive adds one.
    [Theory]
    [InlineData(4, 3, false, 0.0, 4)]
    [InlineData(4, 4, false, 0.0, 4)]
    [InlineData(4, 4, true, 0.0, 4)]
    [InlineData(4, 5, false, Boundaries.JustBelowOne, 4)]
    [InlineData(4, 5, true, Boundaries.JustBelowOne, 5)]
    [InlineData(4, 8, false, 0.5, 6)]
    [InlineData(int.MinValue, int.MaxValue, false, 0.0, int.MinValue)]
    [InlineData(int.MinValue, int.MaxValue, true, 0.0, int.MinValue)]
    [InlineData(int.MinValue, int.MaxValue, false, Boundaries.JustBelowOne, int.MaxValue - 1)]
    [InlineData(int.MinValue, int.MaxValue, true, Boundaries.JustBelowOne, int.MaxValue)]
    public void NextInt_CoversRangeBoundaries(int low, int high, bool inclusiveHigh, double draw, int expected)
    {
        var random = high <= low ? new SequenceRandomNumberGenerator() : new SequenceRandomNumberGenerator(draw);
        random.NextInt(low, high, inclusiveHigh).ShouldBe(expected);
    }

    // length: rejected below 2; otherwise first = floor(draw * length), second = floor(draw * (length - 1)), shifted
    // past first when at or above it.
    [Theory]
    [InlineData(2, 0.0, 0.0, 0, 1)]
    [InlineData(2, Boundaries.JustBelowOne, 0.0, 1, 0)]
    [InlineData(3, 0.5, 0.0, 1, 0)]
    [InlineData(3, 0.5, 0.5, 1, 2)]
    [InlineData(3, Boundaries.JustBelowOne, Boundaries.JustBelowOne, 2, 1)]
    public void NextDistinctPair_SkipsTheFirstPositionWhenDrawingTheSecond(int length, double firstDraw, double secondDraw, int first, int second)
    {
        const double sentinel = 0.25;
        var random = new SequenceRandomNumberGenerator(firstDraw, secondDraw, sentinel);

        random.NextDistinctPair(length).ShouldBe((first, second));
        random.NextDouble().ShouldBe(sentinel);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void NextDistinctPair_RejectsLengthsWithoutTwoPositions(int length)
    {
        Should.Throw<ArgumentOutOfRangeException>(() => new SequenceRandomNumberGenerator().NextDistinctPair(length));
    }

    [Theory]
    [InlineData(0.5, 0.0, 0, 1)]
    [InlineData(0.5, 0.5, 1, 2)]
    public void NextSegment_OrdersTheDistinctPair(double firstDraw, double secondDraw, int start, int end)
    {
        new SequenceRandomNumberGenerator(firstDraw, secondDraw).NextSegment(3).ShouldBe((start, end));
    }

    // From code: high <= low returns low; otherwise affine scaling, with NaN propagated and infinite bounds following IEEE
    // arithmetic. Finite bounds whose width overflows are interpolated between, so the sample stays within them.
    [Theory]
    [InlineData(0.0, Boundaries.JustBelowZero, 0.0, 0.0)]
    [InlineData(0.0, 0.0, 0.0, 0.0)]
    [InlineData(0.0, Boundaries.JustAboveZero, 0.0, 0.0)]
    [InlineData(0.0, 1.0, 0.0, 0.0)]
    [InlineData(0.0, 1.0, Boundaries.JustBelowOne, Boundaries.JustBelowOne)]
    [InlineData(10.0, 20.0, 0.5, 15.0)]
    [InlineData(double.NaN, 1.0, 0.5, double.NaN)]
    [InlineData(0.0, double.NaN, 0.5, double.NaN)]
    [InlineData(double.NegativeInfinity, 1.0, 0.5, double.NaN)]
    [InlineData(double.PositiveInfinity, 1.0, 0.0, double.PositiveInfinity)]
    [InlineData(0.0, double.NegativeInfinity, 0.0, 0.0)]
    [InlineData(0.0, double.PositiveInfinity, 0.5, double.PositiveInfinity)]
    [InlineData(-double.MaxValue, double.MaxValue, 0.0, -double.MaxValue)]
    [InlineData(-double.MaxValue, double.MaxValue, 0.5, 0.0)]
    public void NextDouble_CoversRangeAndDrawBoundaries(double low, double high, double draw, double expected)
    {
        var collapsed = high <= low;
        var random = collapsed ? new SequenceRandomNumberGenerator() : new SequenceRandomNumberGenerator(draw, 0.125);

        random.NextDouble(low, high).ShouldBe(expected);
        if (!collapsed)
            random.NextDouble().ShouldBe(0.125);
    }

    // Forwarding classes: never (NaN or p <= 0), threshold (0 < p < 1), always (p >= 1).
    [Theory]
    [InlineData(double.NaN, false, false)]
    [InlineData(0.5, true, false)]
    [InlineData(double.PositiveInfinity, true, true)]
    public void NextBools_ForwardsTheThreeProbabilityClasses(double probability, bool first, bool second)
    {
        new SequenceRandomNumberGenerator(0.1, 0.9).NextBools(2, probability).ShouldBe([first, second]);
    }

    [Fact]
    public void NextNormal_NegativeSigmaMirrorsTheSampleAroundTheMean()
    {
        const double mean = 3;
        var positive = new SequenceRandomNumberGenerator(0.75, 0.5).NextNormal(mean, sigma: 2);
        var negative = new SequenceRandomNumberGenerator(0.75, 0.5).NextNormal(mean, sigma: -2);

        negative.ShouldBe((2 * mean) - positive, tolerance: 1e-12);
    }

    [Fact]
    public void NextNormals_NegativeSigmaIsAcceptedForEmptyOutput()
    {
        var values = new SequenceRandomNumberGenerator().NextNormals(0, sigma: -1);

        values.ShouldBeEmpty();
    }

    [Fact]
    public void NextInts_CollapsedRangeReturnsLowWithoutDrawing()
    {
        new SequenceRandomNumberGenerator().NextInts(3, 7, 3).ShouldBe([7, 7, 7]);
    }

    [Fact]
    public void NextDoubles_CollapsedRangeReturnsLowWithoutDrawing()
    {
        new SequenceRandomNumberGenerator().NextDoubles(3, 7, 3).ShouldBe([7, 7, 7]);
    }

    [Fact]
    public void NextBools_FillsDestinationSpan()
    {
        var destination = new bool[2];

        new SequenceRandomNumberGenerator(0.1, 0.9).NextBools(destination, probability: 0.5);

        destination.ShouldBe([true, false]);
    }

    [Fact]
    public void NextNormals_FillsDestinationSpan()
    {
        var destination = new double[2];

        new SequenceRandomNumberGenerator(0.75, 0.5, 0.75, 0.5).NextNormals(destination, mu: 3, sigma: 0);

        destination.ShouldBe([3, 3]);
    }

    [Fact]
    public void NextDoubles_FillsDestinationSpan()
    {
        var destination = new double[2];

        new SequenceRandomNumberGenerator(0.25, 0.75).NextDoubles(destination, low: 10, high: 20);

        destination.ShouldBe([12.5, 17.5]);
    }

    [Fact]
    public void NextDoubles_StaysWithinFiniteBoundsWhoseWidthOverflows()
    {
        new SequenceRandomNumberGenerator(0, 0.5).NextDoubles(2, -double.MaxValue, double.MaxValue).ShouldBe([-double.MaxValue, 0]);
    }

    [Fact]
    public void NextInts_FillsDestinationSpanAcrossTheFullRange()
    {
        var destination = new int[3];

        new SequenceRandomNumberGenerator(0.0, 0.75, Boundaries.JustBelowOne).NextInts(destination, int.MinValue, int.MaxValue, inclusiveHigh: true);

        destination.ShouldBe([int.MinValue, 1073741824, int.MaxValue]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(8)]
    public void NextPositions_ACount_SelectsExactlyThatManyDistinctPositionsCappedAtTheLength(int length)
    {
        for (var count = 0; count <= 10; count++)
        {
            for (var seed = 0; seed < 20; seed++)
            {
                var positions = RandomNumberGenerator.Create(seed).NextPositions(count, length).ToArray();

                positions.Length.ShouldBe(Math.Min(count, length));
                positions.ShouldBe(positions.Distinct().Order().ToArray());
                positions.ShouldAllBe(position => position >= 0 && position < length);
            }
        }
    }

    // Counts at most zero select no position and counts at least the length select every position, both without drawing.
    [Theory]
    [InlineData(int.MinValue, false)]
    [InlineData(-1, false)]
    [InlineData(0, false)]
    [InlineData(3, true)]
    [InlineData(4, true)]
    [InlineData(int.MaxValue, true)]
    public void NextPositions_ACountOutsideTheInterior_SelectsAllOrNoneWithoutDrawing(int count, bool all)
    {
        new SequenceRandomNumberGenerator().NextPositions(count, 3).ShouldBe(all ? new[] { 0, 1, 2 } : []);
    }

    [Fact]
    public void NextPositions_ACount_ChoosesEverySubsetOfThatSizeEquallyOften()
    {
        const int trials = 60_000;
        var random = RandomNumberGenerator.Create(42);
        var frequencies = new Dictionary<string, int>();
        for (var trial = 0; trial < trials; trial++)
        {
            var key = string.Join(",", random.NextPositions(2, 4));
            frequencies[key] = frequencies.GetValueOrDefault(key) + 1;
        }

        frequencies.Count.ShouldBe(6);
        frequencies.Values.ShouldAllBe(frequency => Math.Abs(frequency / (double)trials - 1.0 / 6) < 0.01);
    }

    [Fact]
    public void NextPositions_DrawsEachPositionOnlyWhenEnumerated()
    {
        // The caller's draw of 0.9 between two positions must not be taken by the selection.
        var random = new SequenceRandomNumberGenerator(0.0, 0.9, 0.4);
        using var positions = random.NextPositions(2, 4).GetEnumerator();

        positions.MoveNext().ShouldBeTrue();
        positions.Current.ShouldBe(0);
        random.NextDouble().ShouldBe(0.9);
        positions.MoveNext().ShouldBeTrue();
        positions.Current.ShouldBe(2);
        positions.MoveNext().ShouldBeFalse();
    }

    [Fact]
    public void NextPositions_ACountOfOne_DrawsOnePositionDirectly()
    {
        new SequenceRandomNumberGenerator(0.6).NextPositions(1, 4).ShouldBe([2]);
    }

    [Fact]
    public void NextPositions_AFraction_SelectsEachPositionIndependentlyWithThatProbability()
    {
        const int trials = 20_000;
        const int length = 10;
        var random = RandomNumberGenerator.Create(7);
        var frequencies = new int[length];
        var sizes = new int[length + 1];
        for (var trial = 0; trial < trials; trial++)
        {
            var positions = random.NextPositions(0.3, length).ToArray();
            sizes[positions.Length]++;
            foreach (var position in positions)
                frequencies[position]++;
        }

        frequencies.ShouldAllBe(frequency => Math.Abs(frequency / (double)trials - 0.3) < 0.02);
        sizes[0].ShouldBeGreaterThan(0);
        sizes[length / 2].ShouldBeGreaterThan(0);
    }

    // An interior fraction takes one strict draw per position: a draw just below the fraction selects, the fraction does not.
    [Theory]
    [InlineData(Boundaries.JustAboveZero)]
    [InlineData(0.5)]
    [InlineData(Boundaries.JustBelowOne)]
    public void NextPositions_AnInteriorFraction_SelectsWhereTheDrawIsStrictlyBelowIt(double fraction)
    {
        new SequenceRandomNumberGenerator(Math.BitDecrement(fraction), fraction, Math.BitDecrement(fraction))
            .NextPositions(fraction, 3).ShouldBe([0, 2]);
    }

    // Following the threshold-rate semantics, NaN and fractions at most zero select none and fractions at least one select
    // all, both without drawing.
    [Theory]
    [InlineData(double.NaN, false)]
    [InlineData(double.NegativeInfinity, false)]
    [InlineData(Boundaries.JustBelowZero, false)]
    [InlineData(0.0, false)]
    [InlineData(1.0, true)]
    [InlineData(Boundaries.JustAboveOne, true)]
    [InlineData(double.PositiveInfinity, true)]
    public void NextPositions_AFractionOutsideTheInterior_SelectsAllOrNoneWithoutDrawing(double fraction, bool all)
    {
        new SequenceRandomNumberGenerator().NextPositions(fraction, 3).ShouldBe(all ? new[] { 0, 1, 2 } : []);
    }
}
