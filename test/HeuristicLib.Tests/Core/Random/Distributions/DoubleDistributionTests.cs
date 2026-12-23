using HEAL.HeuristicLib.Tests.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Core.Random.Distributions;

public sealed class DoubleDistributionTests
{
    [Fact]
    public void UniformDoubleDistribution_SamplesFromRange()
    {
        var distribution = new UniformDoubleDistribution(-2.0, 2.0);

        distribution.Sample(new SequenceRandomNumberGenerator(0.75)).ShouldBe(1.0);
        new UniformDoubleDistribution(10.0, 14.0).Sample(new SequenceRandomNumberGenerator(0.25)).ShouldBe(11.0);
    }

    // The exact value 11 - 2^-53 lies between two doubles and rounds to the maximum.
    [Fact]
    public void UniformDoubleDistribution_CanRoundUpToTheMaximum()
    {
        var distribution = new UniformDoubleDistribution(10.0, 11.0);

        distribution.Sample(new SequenceRandomNumberGenerator(Boundaries.JustBelowOne)).ShouldBe(11.0);
    }

    [Fact]
    public void UniformDoubleDistribution_EqualBoundsReturnTheMinimumWithoutDrawing()
    {
        var distribution = new UniformDoubleDistribution(2.0, 2.0);

        distribution.Sample(new SequenceRandomNumberGenerator()).ShouldBe(2.0);
    }

    [Fact]
    public void UniformDoubleDistribution_PropagatesNaNBounds()
    {
        new UniformDoubleDistribution(double.NaN, 1.0).Sample(new SequenceRandomNumberGenerator(0.5)).ShouldBe(double.NaN);
        new UniformDoubleDistribution(0.0, double.NaN).Sample(new SequenceRandomNumberGenerator(0.5)).ShouldBe(double.NaN);
    }

    [Fact]
    public void NormalDoubleDistribution_NegativeStandardDeviationMirrorsAroundTheMean()
    {
        const double mean = 3.0;
        var positive = new NormalDoubleDistribution(mean, 1.0).Sample(new SequenceRandomNumberGenerator(0.75, 0.5));
        var negative = new NormalDoubleDistribution(mean, -1.0).Sample(new SequenceRandomNumberGenerator(0.75, 0.5));

        positive.ShouldBeGreaterThan(mean);
        negative.ShouldBeLessThan(mean);
        (positive - mean).ShouldBe(mean - negative, tolerance: 1e-12);
    }

    // IEEE classes: a zero deviation returns the mean, NaN in either argument gives NaN, an infinite deviation gives that infinity, and opposite infinities give NaN.
    [Theory]
    [InlineData(3.0, 0.0, 3.0)]
    [InlineData(3.0, double.NaN, double.NaN)]
    [InlineData(double.NaN, 1.0, double.NaN)]
    [InlineData(3.0, double.PositiveInfinity, double.PositiveInfinity)]
    [InlineData(3.0, double.NegativeInfinity, double.NegativeInfinity)]
    [InlineData(double.PositiveInfinity, double.NegativeInfinity, double.NaN)]
    public void NormalDoubleDistribution_CombinesMeanAndDeviationUsingIeeeArithmetic(double mean, double deviation, double expected)
    {
        var distribution = new NormalDoubleDistribution(mean, deviation);

        distribution.Sample(new SequenceRandomNumberGenerator(0.75, 0.5)).ShouldBe(expected);
    }

    [Fact]
    public void WeightedIndexSampler_RetainsConfiguredWeights()
    {
        var weighted = new WeightedIndexSampler([2.0, 2.0]);
        weighted.Count.ShouldBe(2);
        weighted.Weights.ShouldBe([2.0, 2.0]);

        var uniform = new WeightedIndexSampler(3);
        uniform.Count.ShouldBe(3);
        uniform.Weights.ShouldBeEmpty();
    }

    [Fact]
    public void WeightedIndexSampler_DistinguishesConfigurationsThatSampleUniformly()
    {
        var uniform = new WeightedIndexSampler(2);
        var equalFinite = new WeightedIndexSampler([123.321, 123.321]);
        var allInfinite = new WeightedIndexSampler([double.PositiveInfinity, double.PositiveInfinity]);

        // All three select uniformly, but they remain distinguishable configurations.
        uniform.ShouldNotBe(equalFinite);
        uniform.ShouldNotBe(allInfinite);
        equalFinite.ShouldNotBe(allInfinite);
        new WeightedIndexSampler([123.321, 123.321]).ShouldBe(equalFinite);
        new WeightedIndexSampler(3).ShouldNotBe(uniform);
    }

    [Fact]
    public void WeightedIndexSampler_NeverWeightsAreExcluded()
    {
        // Zero, negative finite values, negative infinity and NaN never participate.
        new WeightedIndexSampler([2.0, 0.0, -1.0, double.NegativeInfinity, double.NaN])
            .Sample(new SequenceRandomNumberGenerator()).ShouldBe(0);
    }

    [Fact]
    public void WeightedIndexSampler_PositiveInfinityOverridesFiniteWeights()
    {
        new WeightedIndexSampler([1.0, double.PositiveInfinity])
            .Sample(new SequenceRandomNumberGenerator()).ShouldBe(1);

        // Several infinite entries share the selection uniformly, ignoring the finite one between them.
        var shared = new WeightedIndexSampler([double.PositiveInfinity, 1.0, double.PositiveInfinity]);
        shared.Sample(new SequenceRandomNumberGenerator(0.0)).ShouldBe(0);
        shared.Sample(new SequenceRandomNumberGenerator(0.99)).ShouldBe(2);
    }

    [Fact]
    public void WeightedIndexSampler_FallsBackToUniformWhenNothingIsSelectable()
    {
        // Every entry means never, so selection spreads uniformly across all of them.
        var unselectable = new WeightedIndexSampler([0.0, -1.0, double.NaN]);

        unselectable.Sample(new SequenceRandomNumberGenerator(0.0)).ShouldBe(0);
        unselectable.Sample(new SequenceRandomNumberGenerator(0.99)).ShouldBe(2);
    }

    [Fact]
    public void WeightedIndexSampler_SamplesPositiveFiniteWeightsProportionally()
    {
        var sampler = new WeightedIndexSampler([1.0, 3.0]);

        sampler.Sample(new SequenceRandomNumberGenerator(0.2)).ShouldBe(0);
        sampler.Sample(new SequenceRandomNumberGenerator(0.9)).ShouldBe(1);
    }

    // Odd and even lengths with trailing zeros. The eighth total is 8 of 64, followed by a plateau through index 15.
    // Draws of 1 and NaN force the fallback to the last positive weight.
    [Theory]
    [InlineData(73)]
    [InlineData(74)]
    public void WeightedIndexSampler_LongWeightsSelectTheFirstTotalAboveTheDraw(int length)
    {
        var weights = Enumerable.Range(0, length).Select(i => i switch { < 8 => 1.0, < 16 => 0.0, 16 => 2.0, < 71 => 1.0, _ => 0.0 });
        var sampler = new WeightedIndexSampler([.. weights]);
        var random = new SequenceRandomNumberGenerator(0.0, Math.BitDecrement(0.125), 0.125, Boundaries.JustBelowOne, 1.0, double.NaN, 0.5);

        var picks = Enumerable.Range(0, 6).Select(_ => sampler.Sample(random)).ToArray();

        picks.ShouldBe([0, 7, 16, 70, 70, 70]);
        random.NextDouble().ShouldBe(0.5);
    }

    // The first entry holds three quarters of the weight and is followed by a zero plateau. A draw at its running total
    // moves past the plateau, and draws of 1 and NaN fall back to the last positive weight.
    [Fact]
    public void WeightedIndexSampler_FirstHeavyWeightsSelectTheFirstTotalAboveTheDraw()
    {
        var sampler = new WeightedIndexSampler([3.0, 0.0, 0.0, 1.0, 0.0]);
        var random = new SequenceRandomNumberGenerator(0.0, Math.BitDecrement(0.75), 0.75, Boundaries.JustBelowOne, 1.0, double.NaN, 0.5);

        var picks = Enumerable.Range(0, 6).Select(_ => sampler.Sample(random)).ToArray();

        picks.ShouldBe([0, 0, 3, 3, 3, 3]);
        random.NextDouble().ShouldBe(0.5);
    }

    // Weights whose sum overflows or is subnormal are compared relative to the largest weight.
    [Theory]
    [InlineData(double.MaxValue, double.MaxValue / 2, 0.6, 0.7)]
    [InlineData(double.Epsilon, 3 * double.Epsilon, 0.2, 0.3)]
    public void WeightedIndexSampler_ScalesExtremeFiniteWeights(double first, double second, double firstDraw, double secondDraw)
    {
        var sampler = new WeightedIndexSampler([first, second]);

        sampler.Sample(new SequenceRandomNumberGenerator(firstDraw)).ShouldBe(0);
        sampler.Sample(new SequenceRandomNumberGenerator(secondDraw)).ShouldBe(1);
    }

    [Fact]
    public void WeightedIndexSampler_DeterministicOutcomesDoNotConsumeRandomDraws()
    {
        var noDraws = new SequenceRandomNumberGenerator();

        new WeightedIndexSampler(1).Sample(noDraws).ShouldBe(0);
        new WeightedIndexSampler([0.0, double.PositiveInfinity]).Sample(noDraws).ShouldBe(1);
    }

    [Fact]
    public void WeightedIndexSampler_RejectsInvalidDomainsAtConstruction()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => new WeightedIndexSampler(0));
        Should.Throw<ArgumentException>(() => new WeightedIndexSampler(Array.Empty<double>()));
        Should.Throw<ArgumentException>(() => new WeightedIndexSampler(3, [1.0, 2.0]));
    }

    [Fact]
    public void WeightedItemSampler_SnapshotsItemsAndWeights()
    {
        var items = new List<string> { "first", "second" };
        var weights = new List<double> { 0.0, 1.0 };
        var sampler = new WeightedItemSampler<string>(items, weights);

        items[1] = "changed";
        weights[1] = 0.0;

        sampler.Items.ShouldBe(["first", "second"]);
        sampler.Weights.ShouldBe([0.0, 1.0]);
        sampler.Sample(new SequenceRandomNumberGenerator()).ShouldBe("second");
    }

    [Fact]
    public void WeightedItemSampler_UsesStructuralConfigurationEquality()
    {
        new WeightedItemSampler<string>(["a", "b"], [1.0, 3.0])
            .ShouldBe(new WeightedItemSampler<string>(["a", "b"], [1.0, 3.0]));
        new WeightedItemSampler<string>(["a", "b"])
            .ShouldNotBe(new WeightedItemSampler<string>(["a", "b"], [1.0, 1.0]));
    }

    [Fact]
    public void WeightedIndexSampler_ReweightingRecompilesTheSamplingRepresentation()
    {
        var original = new WeightedIndexSampler([1.0, double.PositiveInfinity]);

        var reweighted = original with { Weights = [double.PositiveInfinity, 1.0] };

        // The copy must sample from its own weights rather than the representation compiled for the original.
        original.Sample(new SequenceRandomNumberGenerator()).ShouldBe(1);
        reweighted.Sample(new SequenceRandomNumberGenerator()).ShouldBe(0);
        original.Weights.ShouldBe([1.0, double.PositiveInfinity]);
        reweighted.Weights.ShouldBe([double.PositiveInfinity, 1.0]);
        reweighted.Count.ShouldBe(2);
    }

    [Fact]
    public void WeightedIndexSampler_ReweightingToEmptyRestoresUniformSampling()
    {
        var uniform = new WeightedIndexSampler([0.0, 1.0]) with { Weights = [] };

        uniform.Weights.ShouldBeEmpty();
        uniform.Sample(new SequenceRandomNumberGenerator(0.0)).ShouldBe(0);
        uniform.Sample(new SequenceRandomNumberGenerator(0.99)).ShouldBe(1);
        uniform.ShouldBe(new WeightedIndexSampler(2));
    }

    [Fact]
    public void WeightedIndexSampler_ReweightingKeepsTheEntryCountFixed()
    {
        var sampler = new WeightedIndexSampler(count: 3);

        Should.Throw<ArgumentException>(() => { _ = sampler with { Weights = [1.0, 2.0] }; });
    }

    [Fact]
    public void WeightedItemSampler_ReweightingKeepsTheItemsAndRecompiles()
    {
        var original = new WeightedItemSampler<string>(["first", "second"], [1.0, 0.0]);

        var reweighted = original with { Weights = [0.0, 1.0] };

        original.Sample(new SequenceRandomNumberGenerator()).ShouldBe("first");
        reweighted.Sample(new SequenceRandomNumberGenerator()).ShouldBe("second");
        reweighted.Items.ShouldBe(["first", "second"]);
        reweighted.ShouldBe(new WeightedItemSampler<string>(["first", "second"], [0.0, 1.0]));
        reweighted.ShouldNotBe(original);
        Should.Throw<ArgumentException>(() => { _ = original with { Weights = [1.0] }; });
    }

    [Fact]
    public void MixtureDistribution_ReweightingKeepsTheComponents()
    {
        IDistribution<double> low = new UniformDoubleDistribution(0.0, 1.0);
        IDistribution<double> high = new UniformDoubleDistribution(10.0, 11.0);
        var mixture = new MixtureDistribution<double>([low, high], [1.0, 0.0]);

        var reweighted = mixture with { Weights = [0.0, 1.0] };

        mixture.Sample(new SequenceRandomNumberGenerator(0.5, 0.5)).ShouldBe(0.5);
        reweighted.Sample(new SequenceRandomNumberGenerator(0.5, 0.5)).ShouldBe(10.5);
        reweighted.Distributions.ShouldBe([low, high]);
        reweighted.ShouldBe(new MixtureDistribution<double>([low, high], [0.0, 1.0]));
        Should.Throw<ArgumentException>(() => { _ = mixture with { Weights = [1.0, 2.0, 3.0] }; });
    }
}
