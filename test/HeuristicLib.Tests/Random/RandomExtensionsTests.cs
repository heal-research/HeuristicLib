using HEAL.HeuristicLib.Tests.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Random;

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

    // The polar method rejects the origin and points outside the unit disk. The circle itself is accepted.
    [Theory]
    [InlineData(0.5, 0.5)]
    [InlineData(0.0, 0.0)]
    public void NextNormal_RetriesInvalidPairsAndAcceptsTheUnitCircle(double first, double second)
    {
        var random = new SequenceRandomNumberGenerator(first, second, 0.0, 0.5, 0.25);

        random.NextNormal(mu: 3).ShouldBe(3.0);
        random.NextDouble().ShouldBe(0.25);
    }

    // At polar coordinates (0.5, 0.5) the standard deviate is sqrt(ln 2).
    // Zero sigma returns the mean and negative sigma mirrors the sample.
    [Theory]
    [InlineData(-2.0, 1.3348907776846046)]
    [InlineData(0.0, 3.0)]
    [InlineData(2.0, 4.665109222315395)]
    public void NextNormal_ScalesThePolarSampleAroundTheMean(double sigma, double expected)
    {
        new SequenceRandomNumberGenerator(0.75, 0.75).NextNormal(3, sigma).ShouldBe(expected, 1e-12);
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

    // Zero spread returns the mean. Nonzero spread distinguishes scaling and draw order.
    [Theory]
    [InlineData(0.0)]
    [InlineData(2.0)]
    public void NextNormals_FillsDestinationSpanAndArrayInDrawOrder(double sigma)
    {
        // Polar pairs (0.75, 0.75) and (0.25, 0.75) yield standard deviates +sqrt(ln 2) and -sqrt(ln 2).
        var shift = sigma * Math.Sqrt(Math.Log(2.0));
        double[] draws = [0.75, 0.75, 0.25, 0.75];
        var destination = new double[2];

        new SequenceRandomNumberGenerator(draws).NextNormals(destination, mu: 3, sigma: sigma);
        var array = new SequenceRandomNumberGenerator(draws).NextNormals(2, mu: 3, sigma: sigma);

        destination[0].ShouldBe(3.0 + shift, 1e-12);
        destination[1].ShouldBe(3.0 - shift, 1e-12);
        array[0].ShouldBe(3.0 + shift, 1e-12);
        array[1].ShouldBe(3.0 - shift, 1e-12);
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

    // Counts at or below zero select none, counts at or above the length select all, without a draw.
    [Theory]
    [InlineData(0, 1, new int[0])]
    [InlineData(1, 1, new[] { 0 })]
    [InlineData(2, int.MinValue, new int[0])]
    [InlineData(2, -1, new int[0])]
    [InlineData(2, 0, new int[0])]
    [InlineData(2, 2, new[] { 0, 1 })]
    [InlineData(2, 3, new[] { 0, 1 })]
    [InlineData(2, int.MaxValue, new[] { 0, 1 })]
    public void NextPositions_SelectsAllOrNoneWithoutDrawing(int length, int count, int[] expected)
    {
        new SequenceRandomNumberGenerator().NextPositions(count, length).ShouldBe(expected);
    }

    // One remaining position is drawn directly. Skipping the first of three forces both remaining positions.
    [Theory]
    [InlineData(2, 1, 0.0, new[] { 0 })]
    [InlineData(2, 1, Boundaries.JustBelowOne, new[] { 1 })]
    [InlineData(3, 2, Boundaries.JustBelowOne, new[] { 1, 2 })]
    public void NextPositions_UsesOneDrawWhenTheRestIsDetermined(int length, int count, double draw, int[] expected)
    {
        new SequenceRandomNumberGenerator(draw).NextPositions(count, length).ShouldBe(expected);
    }

    [Fact]
    public void NextPositions_ChoosesEachPairOfPositionsEquallyOften()
    {
        // With four positions the successive draws have 4, 3 and 2 equally likely bins.
        // Each of the six sorted pairs must occur in four of the 24 equally likely paths.
        var counts = new Dictionary<(int, int), int>();
        for (var first = 0; first < 4; first++)
        {
            for (var second = 0; second < 3; second++)
            {
                for (var third = 0; third < 2; third++)
                {
                    var random = new SequenceRandomNumberGenerator((first + 0.5) / 4, (second + 0.5) / 3, (third + 0.5) / 2);
                    var positions = random.NextPositions(2, 4);
                    positions.Length.ShouldBe(2);
                    var pair = (positions[0], positions[1]);
                    counts[pair] = counts.GetValueOrDefault(pair) + 1;
                }
            }
        }

        counts.Keys.Order().ShouldBe([(0, 1), (0, 2), (0, 3), (1, 2), (1, 3), (2, 3)]);
        counts.Values.ShouldAllBe(count => count == 4);
    }

    [Fact]
    public void NextPositions_DrawsAllPositionsBeforeItReturns()
    {
        var random = new SequenceRandomNumberGenerator(0.0, 0.4, 0.9);

        var positions = random.NextPositions(2, 4);

        random.NextDouble().ShouldBe(0.9);
        positions.ShouldBe([0, 2]);
    }

    [Fact]
    public void NextPositions_RejectsANegativeLength()
    {
        var random = new SequenceRandomNumberGenerator();

        Should.Throw<ArgumentOutOfRangeException>(() => random.NextPositions(1, -1)).ParamName.ShouldBe("length");
        Should.Throw<ArgumentOutOfRangeException>(() => random.NextPositions(0.5, -1)).ParamName.ShouldBe("length");
    }

    // An interior fraction takes one strict draw per position: a draw just below the fraction selects, the fraction does not.
    [Theory]
    [InlineData(Boundaries.JustAboveZero)]
    [InlineData(0.5)]
    [InlineData(Boundaries.JustBelowOne)]
    public void NextPositions_AnInteriorFraction_SelectsWhereTheDrawIsStrictlyBelowIt(double fraction)
    {
        var random = new SequenceRandomNumberGenerator(Math.BitDecrement(fraction), fraction, Math.BitDecrement(fraction), 0.25);

        random.NextPositions(fraction, 3).ShouldBe([0, 2]);
        random.NextDouble().ShouldBe(0.25);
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
