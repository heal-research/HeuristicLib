namespace HEAL.HeuristicLib.Tests.Benchmarks;

public class StatisticsTests
{
    // The critical values of the two-sided Mann-Whitney test at 5%, from the usual tables. -1 where the table has a dash.
    [Theory]
    [InlineData(3, 3, -1)]
    [InlineData(4, 4, 0)]
    [InlineData(3, 5, 0)]
    [InlineData(5, 5, 2)]
    [InlineData(5, 10, 8)]
    [InlineData(10, 5, 8)]
    [InlineData(10, 10, 23)]
    [InlineData(20, 20, 127)]
    public void ExcludedPairs_MatchesPublishedCriticalValues(int n, int m, int expected)
    {
        Statistics.ExcludedPairs(n, m, 0.025).ShouldBe(expected);
    }

    [Fact]
    public void ExcludedPairs_IncludesAProbabilityEqualToTheTail()
    {
        // With one against three values, each of the four ranks has probability 1/4.
        Statistics.ExcludedPairs(1, 3, 0.25).ShouldBe(0);
        Statistics.ExcludedPairs(1, 3, Math.BitDecrement(0.25)).ShouldBe(-1);
    }

    [Fact]
    public void Compare_ReturnsTheMedianRatioAndTheOrderedPairsAtTheCriticalValue()
    {
        // The 25 ratios are 2^(c-b) for b, c in 0..4 shifted by 10: the differences 6 to 14 occur 1, 2, 3, 4, 5, 4, 3, 2, 1 times.
        // Two pairs are cut at each end, so the interval runs from the third smallest (7) to the third largest (13).
        double[] baseline = [1, 2, 4, 8, 16];
        double[] candidate = [.. baseline.Select(value => value * 1024)];

        var ratio = Statistics.Compare(baseline, candidate);

        ratio.Estimate.ShouldBe(Math.Pow(2, 10), 1e-9);
        ratio.Low.ShouldBe(Math.Pow(2, 7), 1e-9);
        ratio.High.ShouldBe(Math.Pow(2, 13), 1e-9);
    }

    [Fact]
    public void Compare_SwappingTheVersionsInvertsTheRatio()
    {
        double[] first = [100, 103, 99, 104, 110], second = [120, 117, 131, 118, 125];

        var forward = Statistics.Compare(first, second);
        var backward = Statistics.Compare(second, first);

        backward.Estimate.ShouldBe(1 / forward.Estimate, 1e-12);
        backward.Low.ShouldBe(1 / forward.High, 1e-12);
        backward.High.ShouldBe(1 / forward.Low, 1e-12);
    }

    // The threshold is 1/4, so 1.25 and 1/1.25 = 0.8 are the limits. A limit belongs to slower and faster, never to within.
    [Theory]
    // Slower: no change is excluded, and the estimate reaches the threshold.
    [InlineData(1.25, 1.1, 1.3, Verdict.Slower)]
    [InlineData(1.2499, 1.1, 1.3, Verdict.Inconclusive)]
    [InlineData(1.5, 1.0, 1.6, Verdict.Inconclusive)]
    [InlineData(1.5, 1.0001, 1.6, Verdict.Slower)]
    // Faster: the mirror image.
    [InlineData(0.8, 0.7, 0.9, Verdict.Faster)]
    [InlineData(0.8001, 0.7, 0.9, Verdict.Inconclusive)]
    [InlineData(0.6, 0.5, 1.0, Verdict.Inconclusive)]
    [InlineData(0.6, 0.5, 0.9999, Verdict.Faster)]
    // Within: the interval excludes both limits.
    [InlineData(1.0, 0.8001, 1.2499, Verdict.Within)]
    [InlineData(1.0, 0.8001, 1.25, Verdict.Inconclusive)]
    [InlineData(1.0, 0.8, 1.2499, Verdict.Inconclusive)]
    [InlineData(1.1, 1.05, 1.15, Verdict.Within)]
    public void Judge_AppliesTheThresholdToTheEstimateAndTheInterval(double estimate, double low, double high, Verdict expected)
    {
        Statistics.Judge(new Ratio(estimate, low, high), 0.25).ShouldBe(expected);
    }

    [Theory]
    [InlineData(new[] { 3.0 }, 3.0)]
    [InlineData(new[] { 9.0, 1.0 }, 5.0)]
    [InlineData(new[] { 9.0, 1.0, 2.0 }, 2.0)]
    [InlineData(new[] { 9.0, 1.0, 2.0, 4.0 }, 3.0)]
    public void Median_SortsAndAveragesTheMiddle(double[] values, double expected)
    {
        Statistics.Median(values).ShouldBe(expected);
    }
}
