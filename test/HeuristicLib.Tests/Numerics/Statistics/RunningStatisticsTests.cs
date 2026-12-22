namespace HEAL.HeuristicLib.Tests.Numerics.Statistics;

public sealed class RunningStatisticsTests
{
    private static readonly double[] Values = [2.0, 4.0, 4.0, 4.0, 5.0, 5.0, 7.0, 9.0];

    // Differences between the first value and the others exceed the double range in both directions.
    private static readonly double[] ExtremeValues = [double.MaxValue, double.MinValue, double.MinValue];

    [Fact]
    public void Statistics_CalculatesMeanVarianceAndMoments()
    {
        var mean = DescriptiveStatistics.Mean(Values);
        var meanVariance = DescriptiveStatistics.MeanVariance(Values);
        var moments = DescriptiveStatistics.Moments(Values);

        mean.ShouldBe(5.0, tolerance: 1e-12);
        meanVariance.Count.ShouldBe(Values.Length);
        meanVariance.Mean.ShouldBe(5.0, tolerance: 1e-12);
        meanVariance.PopulationVariance.ShouldBe(4.0, tolerance: 1e-12);
        meanVariance.SampleVariance.ShouldBe(32.0 / 7.0, tolerance: 1e-12);
        moments.Count.ShouldBe(Values.Length);
        moments.Mean.ShouldBe(5.0, tolerance: 1e-12);
        moments.PopulationVariance.ShouldBe(4.0, tolerance: 1e-12);
        moments.PopulationSkewness.ShouldBe(0.65625, tolerance: 1e-12);
        moments.PopulationExcessKurtosis.ShouldBe(-0.21875, tolerance: 1e-12);
    }

    [Fact]
    public void Statistics_CalculatesCovarianceSummary()
    {
        double[] x = [1.0, 2.0, 3.0];
        double[] y = [2.0, 4.0, 5.0];

        var statistics = DescriptiveStatistics.Covariance(x, y);

        statistics.Count.ShouldBe(3);
        statistics.MeanX.ShouldBe(2.0, tolerance: 1e-12);
        statistics.MeanY.ShouldBe(11.0 / 3.0, tolerance: 1e-12);
        statistics.PopulationVarianceX.ShouldBe(2.0 / 3.0, tolerance: 1e-12);
        statistics.PopulationVarianceY.ShouldBe(14.0 / 9.0, tolerance: 1e-12);
        statistics.PopulationCovariance.ShouldBe(1.0, tolerance: 1e-12);
        statistics.SampleCovariance.ShouldBe(1.5, tolerance: 1e-12);
        statistics.Correlation.ShouldBe(3.0 / Math.Sqrt(28.0 / 3.0), tolerance: 1e-12);
    }

    [Fact]
    public void Statistics_HandlesEmptyInputsAndRejectsMismatchedPairs()
    {
        DescriptiveStatistics.Mean([]).ShouldBe(double.NaN);

        var meanVariance = DescriptiveStatistics.MeanVariance([]);
        var moments = DescriptiveStatistics.Moments([]);
        var covariance = DescriptiveStatistics.Covariance([], []);

        meanVariance.Count.ShouldBe(0);
        meanVariance.Mean.ShouldBe(double.NaN);
        moments.Count.ShouldBe(0);
        moments.Mean.ShouldBe(double.NaN);
        covariance.Count.ShouldBe(0);
        covariance.PopulationCovariance.ShouldBe(double.NaN);
        Should.Throw<ArgumentException>(() => DescriptiveStatistics.Covariance([1.0], [1.0, 2.0]));
    }

    [Fact]
    public void Statistics_ReportsUndefinedSampleStatisticsForInsufficientObservations()
    {
        var singleVariance = DescriptiveStatistics.MeanVariance([42.0]);
        var singleMoments = DescriptiveStatistics.Moments([42.0]);
        var pairedSingle = DescriptiveStatistics.Covariance([2.0], [3.0]);
        var twoMoments = DescriptiveStatistics.Moments([1.0, 2.0]);

        singleVariance.Count.ShouldBe(1);
        singleVariance.PopulationVariance.ShouldBe(0.0);
        singleVariance.SampleVariance.ShouldBe(double.NaN);
        singleMoments.SampleSkewness.ShouldBe(double.NaN);
        singleMoments.SampleExcessKurtosis.ShouldBe(double.NaN);
        pairedSingle.PopulationCovariance.ShouldBe(0.0);
        pairedSingle.SampleCovariance.ShouldBe(double.NaN);
        pairedSingle.Correlation.ShouldBe(double.NaN);
        twoMoments.SampleVariance.ShouldBe(0.5);
        twoMoments.SampleSkewness.ShouldBe(double.NaN);
        twoMoments.SampleExcessKurtosis.ShouldBe(double.NaN);
    }

    [Fact]
    public void Mean_StaysRepresentableWhenDeviationsFromTheFirstValueOverflow()
    {
        // Exact means: 0, MaxValue / 3, and 1 once the opposite extremes cancel.
        DescriptiveStatistics.Mean([double.MaxValue, double.MinValue, double.MaxValue, double.MinValue]).ShouldBe(0.0);
        DescriptiveStatistics.Mean([double.MinValue, double.MaxValue, double.MaxValue]).ShouldBe(double.MaxValue / 3);
        DescriptiveStatistics.Mean([double.MaxValue, double.MinValue, 3.0]).ShouldBe(1.0);
        DescriptiveStatistics.MeanVariance([double.MaxValue, double.MinValue]).Mean.ShouldBe(0.0);
        DescriptiveStatistics.Mean([double.MaxValue, double.MinValue, double.NaN]).ShouldBe(double.NaN);
    }

    // The IEEE sum decides a mean with infinities: that infinity in any order, and NaN when both signs or a NaN occur.
    public static TheoryData<double[], double> InfiniteMeans => new()
    {
        { [double.PositiveInfinity, 1.0], double.PositiveInfinity },
        { [1.0, double.PositiveInfinity], double.PositiveInfinity },
        { [double.NegativeInfinity, 1.0], double.NegativeInfinity },
        { [double.PositiveInfinity, double.PositiveInfinity], double.PositiveInfinity },
        { [double.PositiveInfinity, double.MaxValue, double.MaxValue], double.PositiveInfinity },
        { [double.PositiveInfinity, double.NegativeInfinity], double.NaN },
        { [double.PositiveInfinity, double.NaN], double.NaN }
    };

    [Theory]
    [MemberData(nameof(InfiniteMeans))]
    public void Mean_OfInfiniteValues_DoesNotDependOnTheirOrder(double[] values, double expected)
    {
        var mean = new RunningMean();
        var variance = new RunningMeanVariance();
        var moments = new RunningMoments();
        var covariance = new RunningCovariance();
        foreach (var value in values)
        {
            mean.Add(value);
            variance.Add(value);
            moments.Add(value);
            covariance.Add(value, value);
        }

        var merged = new RunningMean();
        merged.Add(values[0]);
        merged.AddRange(values.AsSpan(1));

        DescriptiveStatistics.Mean(values).ShouldBe(expected);
        mean.Mean.ShouldBe(expected);
        variance.Mean.ShouldBe(expected);
        moments.Mean.ShouldBe(expected);
        covariance.MeanX.ShouldBe(expected);
        covariance.MeanY.ShouldBe(expected);
        merged.Mean.ShouldBe(expected);
    }

    [Fact]
    public void RunningMean_AccumulatesRangesAndResets()
    {
        var statistics = new RunningMean();

        statistics.Mean.ShouldBe(double.NaN);
        statistics.AddRange(Values);
        statistics.Count.ShouldBe(8);
        statistics.Mean.ShouldBe(5.0, tolerance: 1e-12);

        statistics.Reset();
        statistics.Count.ShouldBe(0);
        statistics.Mean.ShouldBe(double.NaN);
    }

    [Fact]
    public void RunningMean_MergesIndependentPartitions()
    {
        var first = new RunningMean();
        first.AddRange(Values.AsSpan(0, 3));
        var second = new RunningMean();
        second.AddRange(Values.AsSpan(3));

        first.Merge(second);

        first.Count.ShouldBe(Values.Length);
        first.Mean.ShouldBe(5.0, tolerance: 1e-12);
    }

    [Fact]
    public void RunningMean_StaysRepresentableWhenAWeightedDifferenceOverflows()
    {
        var scalar = new RunningMean();
        scalar.Add(double.MaxValue);
        scalar.Add(double.MinValue);
        var maxima = new RunningMean();
        maxima.AddRange([double.MaxValue, double.MaxValue]);
        var merged = new RunningMean();
        merged.Add(0.0);

        merged.Merge(maxima);

        // Exact means: 0 for the opposite extremes and two thirds of MaxValue for zero merged with two maxima.
        scalar.Mean.ShouldBe(0.0);
        merged.Count.ShouldBe(3);
        (merged.Mean / double.MaxValue).ShouldBe(2.0 / 3.0, tolerance: 1e-15);
    }

    [Fact]
    public void RunningMeanVariance_CalculatesKnownStatistics()
    {
        var statistics = new RunningMeanVariance();
        statistics.AddRange(Values);

        statistics.Count.ShouldBe(8);
        statistics.Mean.ShouldBe(5.0, tolerance: 1e-12);
        statistics.PopulationVariance.ShouldBe(4.0, tolerance: 1e-12);
        statistics.SampleVariance.ShouldBe(32.0 / 7.0, tolerance: 1e-12);
        statistics.PopulationStandardDeviation.ShouldBe(2.0, tolerance: 1e-12);
        statistics.SampleStandardDeviation.ShouldBe(Math.Sqrt(32.0 / 7.0), tolerance: 1e-12);
    }

    [Fact]
    public void RunningMeanVariance_MergeMatchesScalarAccumulation()
    {
        var expected = new RunningMeanVariance();
        foreach (var value in Values)
            expected.Add(value);

        var actual = new RunningMeanVariance();
        actual.AddRange(Values.AsSpan(0, 5));
        var remainder = new RunningMeanVariance();
        remainder.AddRange(Values.AsSpan(5));
        actual.Merge(remainder);

        actual.Count.ShouldBe(expected.Count);
        actual.Mean.ShouldBe(expected.Mean, tolerance: 1e-12);
        actual.PopulationVariance.ShouldBe(expected.PopulationVariance, tolerance: 1e-12);
        actual.SampleVariance.ShouldBe(expected.SampleVariance, tolerance: 1e-12);
    }

    [Fact]
    public void RunningMeanVariance_RemainsStableForValuesWithALargeOffset()
    {
        double[] values = [1e12 + 1.0, 1e12 + 2.0, 1e12 + 3.0];
        var statistics = new RunningMeanVariance();

        statistics.AddRange(values);

        statistics.Mean.ShouldBe(1e12 + 2.0, tolerance: 1e-6);
        statistics.PopulationVariance.ShouldBe(2.0 / 3.0, tolerance: 1e-12);
    }

    [Fact]
    public void RunningMeanVariance_StaysRepresentableWhenDifferencesOverflow()
    {
        var pair = new RunningMeanVariance();
        pair.Add(double.MaxValue);
        pair.Add(double.MinValue);
        var scalar = new RunningMeanVariance();
        foreach (var value in ExtremeValues)
        {
            scalar.Add(value);
        }

        var merged = new RunningMeanVariance();
        merged.Add(ExtremeValues[0]);
        merged.AddRange(ExtremeValues.AsSpan(1));
        var weighted = new RunningMeanVariance();
        weighted.Add(0.0);
        var maxima = new RunningMeanVariance();
        maxima.AddRange([double.MaxValue, double.MaxValue]);
        weighted.Merge(maxima);
        var batch = DescriptiveStatistics.MeanVariance(ExtremeValues);

        // Exact means: 0, -MaxValue / 3 and 2 MaxValue / 3. Every exact variance exceeds the double range.
        pair.Mean.ShouldBe(0.0);
        pair.PopulationVariance.ShouldBe(double.PositiveInfinity);
        (batch.Mean / double.MaxValue).ShouldBe(-1.0 / 3.0, tolerance: 1e-15);
        batch.PopulationVariance.ShouldBe(double.PositiveInfinity);
        (scalar.Mean / double.MaxValue).ShouldBe(-1.0 / 3.0, tolerance: 1e-15);
        scalar.SampleVariance.ShouldBe(double.PositiveInfinity);
        (merged.Mean / double.MaxValue).ShouldBe(-1.0 / 3.0, tolerance: 1e-15);
        merged.SampleVariance.ShouldBe(double.PositiveInfinity);
        (weighted.Mean / double.MaxValue).ShouldBe(2.0 / 3.0, tolerance: 1e-15);
        weighted.PopulationVariance.ShouldBe(double.PositiveInfinity);
    }

    [Fact]
    public void RunningMoments_CalculatesKnownStatistics()
    {
        var statistics = new RunningMoments();
        statistics.AddRange(Values);

        statistics.Count.ShouldBe(8);
        statistics.Mean.ShouldBe(5.0, tolerance: 1e-12);
        statistics.PopulationVariance.ShouldBe(4.0, tolerance: 1e-12);
        statistics.SampleVariance.ShouldBe(32.0 / 7.0, tolerance: 1e-12);
        statistics.PopulationSkewness.ShouldBe(0.65625, tolerance: 1e-12);
        statistics.SampleSkewness.ShouldBe(Math.Sqrt(56.0) / 6.0 * 0.65625, tolerance: 1e-12);
        statistics.PopulationExcessKurtosis.ShouldBe(-0.21875, tolerance: 1e-12);
        statistics.SampleExcessKurtosis.ShouldBe(0.940625, tolerance: 1e-12);
    }

    [Fact]
    public void RunningMoments_MergeMatchesScalarAccumulation()
    {
        var expected = new RunningMoments();
        foreach (var value in Values)
            expected.Add(value);

        var actual = new RunningMoments();
        actual.AddRange(Values.AsSpan(0, 2));
        var middle = new RunningMoments();
        middle.AddRange(Values.AsSpan(2, 3));
        var remainder = new RunningMoments();
        remainder.AddRange(Values.AsSpan(5));
        actual.Merge(middle);
        actual.Merge(remainder);

        actual.Count.ShouldBe(expected.Count);
        actual.Mean.ShouldBe(expected.Mean, tolerance: 1e-12);
        actual.PopulationVariance.ShouldBe(expected.PopulationVariance, tolerance: 1e-12);
        actual.PopulationSkewness.ShouldBe(expected.PopulationSkewness, tolerance: 1e-12);
        actual.PopulationExcessKurtosis.ShouldBe(expected.PopulationExcessKurtosis, tolerance: 1e-12);
    }

    [Fact]
    public void RunningMoments_StaysRepresentableWhenDifferencesOverflow()
    {
        var single = new RunningMoments();
        single.Add(double.MaxValue);
        var scalar = new RunningMoments();
        foreach (var value in ExtremeValues)
        {
            scalar.Add(value);
        }

        var merged = new RunningMoments();
        merged.Add(ExtremeValues[0]);
        merged.AddRange(ExtremeValues.AsSpan(1));
        var weighted = new RunningMoments();
        weighted.Add(0.0);
        var maxima = new RunningMoments();
        maxima.AddRange([double.MaxValue, double.MaxValue]);
        weighted.Merge(maxima);
        var batch = DescriptiveStatistics.Moments(ExtremeValues);

        // A single observation has no variance. Exact means: -MaxValue / 3 and 2 MaxValue / 3, with variances beyond the double range.
        single.Mean.ShouldBe(double.MaxValue);
        single.PopulationVariance.ShouldBe(0.0);
        (batch.Mean / double.MaxValue).ShouldBe(-1.0 / 3.0, tolerance: 1e-15);
        batch.PopulationVariance.ShouldBe(double.PositiveInfinity);
        (scalar.Mean / double.MaxValue).ShouldBe(-1.0 / 3.0, tolerance: 1e-15);
        scalar.SampleVariance.ShouldBe(double.PositiveInfinity);
        (merged.Mean / double.MaxValue).ShouldBe(-1.0 / 3.0, tolerance: 1e-15);
        merged.SampleVariance.ShouldBe(double.PositiveInfinity);
        (weighted.Mean / double.MaxValue).ShouldBe(2.0 / 3.0, tolerance: 1e-15);
        weighted.PopulationVariance.ShouldBe(double.PositiveInfinity);
    }

    [Fact]
    public void RunningCovariance_CalculatesKnownStatistics()
    {
        double[] x = [1.0, 2.0, 3.0];
        double[] y = [2.0, 4.0, 5.0];
        var statistics = new RunningCovariance();

        statistics.AddRange(x, y);

        statistics.Count.ShouldBe(3);
        statistics.MeanX.ShouldBe(2.0, tolerance: 1e-12);
        statistics.MeanY.ShouldBe(11.0 / 3.0, tolerance: 1e-12);
        statistics.PopulationVarianceX.ShouldBe(2.0 / 3.0, tolerance: 1e-12);
        statistics.PopulationVarianceY.ShouldBe(14.0 / 9.0, tolerance: 1e-12);
        statistics.PopulationCovariance.ShouldBe(1.0, tolerance: 1e-12);
        statistics.SampleCovariance.ShouldBe(1.5, tolerance: 1e-12);
        statistics.Correlation.ShouldBe(3.0 / Math.Sqrt(28.0 / 3.0), tolerance: 1e-12);
    }

    [Fact]
    public void RunningCovariance_MergeMatchesScalarAccumulation()
    {
        double[] x = [1.0, 2.0, 3.0, 5.0, 8.0];
        double[] y = [2.0, 4.0, 5.0, 7.0, 11.0];
        var expected = new RunningCovariance();
        for (var i = 0; i < x.Length; i++)
            expected.Add(x[i], y[i]);

        var actual = new RunningCovariance();
        actual.AddRange(x.AsSpan(0, 2), y.AsSpan(0, 2));
        var remainder = new RunningCovariance();
        remainder.AddRange(x.AsSpan(2), y.AsSpan(2));
        actual.Merge(remainder);

        actual.Count.ShouldBe(expected.Count);
        actual.MeanX.ShouldBe(expected.MeanX, tolerance: 1e-12);
        actual.MeanY.ShouldBe(expected.MeanY, tolerance: 1e-12);
        actual.PopulationVarianceX.ShouldBe(expected.PopulationVarianceX, tolerance: 1e-12);
        actual.PopulationVarianceY.ShouldBe(expected.PopulationVarianceY, tolerance: 1e-12);
        actual.PopulationCovariance.ShouldBe(expected.PopulationCovariance, tolerance: 1e-12);
        actual.Correlation.ShouldBe(expected.Correlation, tolerance: 1e-12);
    }

    [Fact]
    public void RunningCovariance_RejectsMismatchedRanges()
    {
        var statistics = new RunningCovariance();

        Should.Throw<ArgumentException>(() => statistics.AddRange([1.0], [1.0, 2.0]));
    }

    // Extreme values on one axis pair with (first, rest, rest) on the other: zero deviations when first == rest,
    // a finite covariance of 4 MaxValue (first - rest) / 9 although deviations of the extremes overflow otherwise.
    [Theory]
    [InlineData(0.5, 0.5, false)]
    [InlineData(0.5, 0.5, true)]
    [InlineData(0.0, 0.5, false)]
    [InlineData(0.0, 0.5, true)]
    public void RunningCovariance_StaysRepresentableWhenDifferencesOverflow(double first, double rest, bool extremesOnY)
    {
        double[] small = [first, rest, rest];
        var x = extremesOnY ? small : ExtremeValues;
        var y = extremesOnY ? ExtremeValues : small;
        var scalar = new RunningCovariance();
        for (var i = 0; i < x.Length; i++)
        {
            scalar.Add(x[i], y[i]);
        }

        var merged = new RunningCovariance();
        merged.Add(x[0], y[0]);
        merged.AddRange(x.AsSpan(1), y.AsSpan(1));
        var batch = DescriptiveStatistics.Covariance(x, y);

        var expectedSmallMean = (first + 2.0 * rest) / 3.0;
        var expectedSmallVariance = 2.0 * (first - rest) * (first - rest) / 9.0;
        var expectedCovarianceRatio = 4.0 * (first - rest) / 9.0;
        // A finite covariance cannot recover the correlation once either sum of squared deviations overflows.
        scalar.Correlation.ShouldBe(double.NaN);
        merged.Correlation.ShouldBe(double.NaN);
        batch.Correlation.ShouldBe(double.NaN);

        foreach (var (meanX, meanY, varianceX, varianceY, covariance) in new[]
                 {
                     (scalar.MeanX, scalar.MeanY, scalar.PopulationVarianceX, scalar.PopulationVarianceY, scalar.PopulationCovariance),
                     (merged.MeanX, merged.MeanY, merged.PopulationVarianceX, merged.PopulationVarianceY, merged.PopulationCovariance),
                     (batch.MeanX, batch.MeanY, batch.PopulationVarianceX, batch.PopulationVarianceY, batch.PopulationCovariance)
                 })
        {
            var (extremeMean, smallMean) = extremesOnY ? (meanY, meanX) : (meanX, meanY);
            var (extremeVariance, smallVariance) = extremesOnY ? (varianceY, varianceX) : (varianceX, varianceY);
            (extremeMean / double.MaxValue).ShouldBe(-1.0 / 3.0, tolerance: 1e-15);
            extremeVariance.ShouldBe(double.PositiveInfinity);
            smallMean.ShouldBe(expectedSmallMean, tolerance: 1e-15);
            smallVariance.ShouldBe(expectedSmallVariance, tolerance: 1e-15);
            (covariance / double.MaxValue).ShouldBe(expectedCovarianceRatio, tolerance: 1e-15);
        }
    }

    [Fact]
    public void Merge_WeightsTheCovarianceBeforeTheProductOverflows()
    {
        var first = new RunningCovariance();
        first.Add(double.MaxValue, 1.5);
        var second = new RunningCovariance();
        second.Add(0.0, 0.0);

        first.Merge(second);

        first.PopulationCovariance.ShouldBe(double.MaxValue * 0.375);
    }

    // Two singletons overflow the square. Two pairs overflow only after multiplying by the counts.
    [Theory]
    [InlineData(1, 1.5e154)]
    [InlineData(2, 1e154)]
    public void Merge_KeepsRepresentableVarianceWhenIntermediateProductsOverflow(int size, double gap)
    {
        var zeros = new double[size];
        var values = Enumerable.Repeat(gap, size).ToArray();
        var variance = new RunningMeanVariance();
        var moments = new RunningMoments();
        var paired = new RunningCovariance();

        variance.AddRange(zeros);
        variance.AddRange(values);
        moments.AddRange(zeros);
        moments.AddRange(values);
        paired.AddRange(zeros, values);
        paired.AddRange(values, zeros);

        var expected = (gap / 2) * (gap / 2);
        variance.PopulationVariance.ShouldBe(expected);
        moments.PopulationVariance.ShouldBe(expected);
        paired.PopulationVarianceX.ShouldBe(expected);
        paired.PopulationVarianceY.ShouldBe(expected);
        paired.PopulationCovariance.ShouldBe(-expected);
    }

    // scale: the product of the squared sums is normal at 1, subnormal at 1e-80, zero at 1e-100 and infinite at 1e100
    [Theory]
    [InlineData(1.0)]
    [InlineData(1e-80)]
    [InlineData(1e-100)]
    [InlineData(1e100)]
    public void Correlation_IsInvariantUnderRescaling(double scale)
    {
        double[] x = [-scale, 0.0, scale];
        double[] y = [0.0, scale, -scale];
        var scalar = new RunningCovariance();
        for (var i = 0; i < x.Length; i++)
        {
            scalar.Add(x[i], y[i]);
        }

        var merged = new RunningCovariance();
        merged.AddRange(x.AsSpan(0, 2), y.AsSpan(0, 2));
        var last = new RunningCovariance();
        last.Add(x[2], y[2]);
        merged.Merge(last);

        DescriptiveStatistics.Covariance(x, y).Correlation.ShouldBe(-0.5, tolerance: 1e-14);
        scalar.Correlation.ShouldBe(-0.5, tolerance: 1e-14);
        merged.Correlation.ShouldBe(-0.5, tolerance: 1e-14);
    }

    [Fact]
    public void BatchUpdatesMatchScalarUpdatesForLargeInputs()
    {
        var values = Enumerable.Range(0, 1024)
            .Select(index => 1e9 + Math.Sin(index * 0.17) * 10.0 + index % 7)
            .ToArray();
        var pairedValues = values
            .Select((value, index) => value * 1.25 + Math.Cos(index * 0.11))
            .ToArray();

        var scalarMean = new RunningMean();
        var scalarVariance = new RunningMeanVariance();
        var scalarMoments = new RunningMoments();
        var scalarCovariance = new RunningCovariance();
        for (var i = 0; i < values.Length; i++)
        {
            scalarMean.Add(values[i]);
            scalarVariance.Add(values[i]);
            scalarMoments.Add(values[i]);
            scalarCovariance.Add(values[i], pairedValues[i]);
        }

        var batchMean = new RunningMean();
        batchMean.AddRange(values);
        var batchVariance = new RunningMeanVariance();
        batchVariance.AddRange(values);
        var batchMoments = new RunningMoments();
        batchMoments.AddRange(values);
        var batchCovariance = new RunningCovariance();
        batchCovariance.AddRange(values, pairedValues);

        batchMean.Mean.ShouldBe(scalarMean.Mean, tolerance: 1e-5);
        batchVariance.PopulationVariance.ShouldBe(scalarVariance.PopulationVariance, tolerance: 1e-6);
        batchMoments.PopulationSkewness.ShouldBe(scalarMoments.PopulationSkewness, tolerance: 1e-6);
        batchMoments.PopulationExcessKurtosis.ShouldBe(scalarMoments.PopulationExcessKurtosis, tolerance: 1e-6);
        batchCovariance.PopulationCovariance.ShouldBe(scalarCovariance.PopulationCovariance, tolerance: 1e-5);
        batchCovariance.Correlation.ShouldBe(scalarCovariance.Correlation, tolerance: 1e-8);
    }

    [Fact]
    public void SingleValueRangesMatchScalarUpdates()
    {
        var mean = new RunningMean();
        mean.AddRange([double.PositiveInfinity]);
        mean.Mean.ShouldBe(double.PositiveInfinity);

        var variance = new RunningMeanVariance();
        variance.AddRange([42.0]);
        variance.Mean.ShouldBe(42.0);
        variance.PopulationVariance.ShouldBe(0.0);

        var moments = new RunningMoments();
        moments.AddRange([42.0]);
        moments.Mean.ShouldBe(42.0);
        moments.PopulationVariance.ShouldBe(0.0);

        var covariance = new RunningCovariance();
        covariance.AddRange([2.0], [3.0]);
        covariance.MeanX.ShouldBe(2.0);
        covariance.MeanY.ShouldBe(3.0);
    }
}
