namespace HEAL.HeuristicLib.Tests.MachineLearning;

// The normalizing metrics divide by the squared deviations from the mean. Subtracting two large sums instead of summing
// the deviations loses them to rounding when the values are large compared to their spread.
public sealed class RegressionMetricPrecisionTests
{
    // Every value has no exact binary representation, so sums of its squares round.
    [Theory]
    [InlineData(0.1, 3)]
    [InlineData(0.1, 5)]
    [InlineData(0.1, 10)]
    public void ConstantTargets_AreRecognized(double value, int count)
    {
        double[] targets = [.. Enumerable.Repeat(value, count)];
        double[] predictions = [.. Enumerable.Range(0, count).Select(index => (double)index)];

        Metrics.PearsonR2.Evaluate(predictions, targets).ShouldBe(0.0);
        Metrics.PearsonR2.Evaluate(targets, predictions).ShouldBe(0.0);
        Metrics.R2.Evaluate(predictions, targets).ShouldBe(0.0);
        Metrics.R2.Evaluate(targets, targets).ShouldBe(1.0);
        Metrics.NMSE.Evaluate(predictions, targets).ShouldBe(1.0);
        Metrics.NMSE.Evaluate(targets, targets).ShouldBe(0.0);
        new R2ScoreMetric { ForceFinite = false }.Evaluate(predictions, targets).ShouldBe(double.NegativeInfinity);
        new NormalizedMeanSquaredErrorMetric { ForceFinite = false }.Evaluate(predictions, targets).ShouldBe(double.PositiveInfinity);
    }

    // The squared deviations sum to double.Epsilon, which dividing by the count would round to zero.
    [Fact]
    public void PearsonR2_RecognizesTheSmallestPositiveSpread()
    {
        double[] values = [0.0, 0.0, 0.0, 2.4e-162];

        Metrics.PearsonR2.Evaluate(values, values).ShouldBe(1.0, tolerance: 1e-12);
    }

    // targets 0, 1, 2, 3 have squared deviations of 5; each prediction is off by 0.5, so the squared errors sum to 1.
    [Theory]
    [InlineData(0.0)]
    [InlineData(1e9)]
    [InlineData(-1e12)]
    public void AnOffsetOfPredictionsAndTargets_DoesNotChangeTheMetric(double offset)
    {
        double[] targets = [offset, offset + 1.0, offset + 2.0, offset + 3.0];
        double[] predictions = [offset + 0.5, offset + 0.5, offset + 2.5, offset + 2.5];

        Metrics.NMSE.Evaluate(predictions, targets).ShouldBe(0.2, tolerance: 1e-12);
        Metrics.R2.Evaluate(predictions, targets).ShouldBe(0.8, tolerance: 1e-12);
        // Covariance sum 4, squared deviations 4 and 5.
        Metrics.PearsonR2.Evaluate(predictions, targets).ShouldBe(0.8, tolerance: 1e-12);
    }
}
