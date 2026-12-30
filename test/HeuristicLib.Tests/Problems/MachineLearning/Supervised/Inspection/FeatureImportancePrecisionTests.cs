namespace HEAL.HeuristicLib.Tests.MachineLearning.Inspection;

public sealed class FeatureImportancePrecisionTests
{
    // The metric gives every changed prediction the same value, so every repetition has the same importance.
    [Theory]
    [InlineData(0.1, 2)]
    [InlineData(0.1, 3)]
    [InlineData(1234.56789, 5)]
    [InlineData(double.PositiveInfinity, 3)]
    public void EqualRepetitions_HaveThatMeanAndNoSpread(double importance, int repetitions)
    {
        var inputs = new DataFrame([new Series<double>("x", [1.0, 2.0, 6.0])]);
        var data = new RegressionData(inputs, new Series<double>("target", [1.0, 2.0, 6.0]));

        var feature = FeatureImportance.Perturbation(new IdentityRegressor(), data, RandomNumberGenerator.Create(1), new MismatchMetric(importance), FeaturePerturbations.Mean, repetitions).Features.ShouldHaveSingleItem();

        feature.ImportanceValues.ToArray().ShouldBe([.. Enumerable.Repeat(importance, repetitions)]);
        feature.MeanImportance.ShouldBe(importance);
        feature.StandardDeviation.ShouldBe(double.IsFinite(importance) ? 0.0 : double.NaN);
    }

    // values: an ordinary column, equal values whose sum rounds, a sum beyond the double range, and an infinite value.
    [Theory]
    [InlineData(new[] { 1.0, 2.0, 6.0 }, 3.0)]
    [InlineData(new[] { 0.1, 0.1, 0.1 }, 0.1)]
    [InlineData(new[] { 1.5e308, 1.5e308 }, 1.5e308)]
    [InlineData(new[] { double.PositiveInfinity, 1.0 }, double.PositiveInfinity)]
    public void Mean_FillsTheFeatureWithItsMean(double[] values, double mean)
    {
        var perturbed = new double[values.Length];

        FeaturePerturbations.Mean.Apply(values, perturbed, RandomNumberGenerator.Create(1));

        perturbed.ShouldBe([.. Enumerable.Repeat(mean, values.Length)]);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(6)]
    [InlineData(10)]
    public void Resampling_KeepsAConstantFeature(int count)
    {
        double[] values = [.. Enumerable.Repeat(0.1, count)];
        var perturbed = new double[count];

        FeaturePerturbations.Resampling().Apply(values, perturbed, RandomNumberGenerator.Create(1));

        perturbed.ShouldBe(values);
    }

    // The same draws scaled by the same standard deviation, once around 0.5 and once around offset + 0.5.
    [Theory]
    [InlineData(1e8)]
    [InlineData(1e9)]
    public void Resampling_KeepsTheSpreadOfAFeatureWithAnOffset(double offset)
    {
        double[] values = [0.0, 1.0, 0.0, 1.0];
        double[] shifted = [.. values.Select(value => value + offset)];
        var perturbed = new double[values.Length];
        var perturbedShifted = new double[values.Length];

        FeaturePerturbations.Resampling().Apply(values, perturbed, RandomNumberGenerator.Create(1));
        FeaturePerturbations.Resampling().Apply(shifted, perturbedShifted, RandomNumberGenerator.Create(1));

        perturbedShifted.Select(value => value - offset).ShouldBe(perturbed, tolerance: 1e-6);
    }

    private sealed class MismatchMetric(double value) : IRegressionMetric
    {
        public ObjectiveDirection Direction => ObjectiveDirection.Minimize;

        public double Evaluate(ReadOnlySpan<double> predictedValues, ReadOnlySpan<double> targetValues) => predictedValues.SequenceEqual(targetValues) ? 0.0 : value;
    }

    private sealed class IdentityRegressor : IRegressor
    {
        public string PredictionName => "prediction";

        public Series<double> Predict(DataFrame inputs) => inputs.Get<double>("x");

        public void Predict(DataFrame inputs, Span<double> destination)
        {
            inputs.Get<double>("x").GetValues().Span.CopyTo(destination);
        }
    }
}
