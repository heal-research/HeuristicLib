using HEAL.HeuristicLib.Tests.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Core.Random;

public sealed class ProportionalSamplingTests
{
    private static readonly string[] Items = ["first", "second"];

    public static TheoryData<double, string> CumulativeDraws => new()
    {
        { Math.BitDecrement(0.25), "first" },
        { 0.25, "second" }
    };

    public static TheoryData<double[]> NeverChosenFirstWeights => new()
    {
        { [0.0, 1e-12] },
        { [Boundaries.JustBelowZero, 1.0] },
        { [double.NegativeInfinity, 1.0] },
        { [double.NaN, 1.0] }
    };

    // weights [1, 3]: the first item for draws below 1/4, the second from 1/4
    [Theory]
    [MemberData(nameof(CumulativeDraws))]
    public void SampleProportional_ChoosesByCumulativeWeight(double draw, string expected)
    {
        Items.SampleProportional(new SequenceRandomNumberGenerator(draw), [1.0, 3.0]).ShouldBe(expected);
        Items.SampleProportional(new SequenceRandomNumberGenerator(draw), 1, [1.0, 3.0]).ShouldBe([expected]);
    }

    // weights: zero, negative and NaN never participate, even beside a tiny positive weight
    [Theory]
    [MemberData(nameof(NeverChosenFirstWeights))]
    public void SampleProportional_NeverSelectsZeroNegativeOrNaNWeights(double[] weights)
    {
        Items.SampleProportional(new SequenceRandomNumberGenerator(0.0), weights).ShouldBe("second");
        Items.SampleProportionalWithoutRepetition(new SequenceRandomNumberGenerator(0.0), 1, weights).ShouldBe(["second"]);
    }

    [Fact]
    public void SampleProportional_ANaNWeightDoesNotJoinEqualWeights()
    {
        string[] items = ["first", "second", "third"];

        // The equal weights share the choice, so the upper half of the draws picks the third item.
        items.SampleProportional(new SequenceRandomNumberGenerator(0.5), [1.0, double.NaN, 1.0]).ShouldBe("third");
    }

    [Fact]
    public void SampleProportional_EqualWeightsSelectUniformly()
    {
        string[] items = ["first", "second", "third"];

        items.SampleProportional(new SequenceRandomNumberGenerator(0.5), [2.0, 2.0, 2.0]).ShouldBe("second");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void SampleProportional_ACount_EqualsRepeatedSingleSamples(int count)
    {
        double[] weights = [1.0, 2.0, 3.0];
        string[] items = ["first", "second", "third"];
        var singles = RandomNumberGenerator.Create(11);
        var expected = Enumerable.Range(0, count).Select(_ => items.SampleProportional(singles, weights)).ToArray();

        items.SampleProportional(RandomNumberGenerator.Create(11), count, weights).ShouldBe(expected);
    }

    // count: nothing is read for zero or less
    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    public void SampleProportional_ANonPositiveCountReadsNoInput(int count)
    {
        var items = Enumerable.Range(0, 1).Select<int, string>(_ => throw new InvalidOperationException("The items were read."));
        var weights = Enumerable.Range(0, 1).Select<int, double>(_ => throw new InvalidOperationException("The weights were read."));

        items.SampleProportional(new SequenceRandomNumberGenerator(), count, weights).ShouldBeEmpty();
        items.SampleProportionalWithoutRepetition(new SequenceRandomNumberGenerator(), count, weights).ShouldBeEmpty();
    }

    [Fact]
    public void SampleProportional_ASingleItemTakesNoDraw()
    {
        string[] items = ["only"];

        items.SampleProportional(new SequenceRandomNumberGenerator(), 2, [1.0]).ShouldBe(["only", "only"]);
    }

    [Fact]
    public void SampleProportional_RequiresOneWeightPerItem()
    {
        Should.Throw<ArgumentException>(() => Items.SampleProportional(new SequenceRandomNumberGenerator(0.5), [1.0, 2.0, 3.0]));
        Should.Throw<ArgumentException>(() => Items.SampleProportionalWithoutRepetition(new SequenceRandomNumberGenerator(0.5), 1, [1.0]).ToArray());
        Should.Throw<ArgumentException>(() => Array.Empty<string>().SampleProportionalWithoutRepetition(new SequenceRandomNumberGenerator(), 1, [1.0]).ToArray());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void SampleProportionalWithoutRepetition_ChoosesEachItemAtMostOnce(int count)
    {
        string[] items = ["first", "second", "third"];

        var chosen = items.SampleProportionalWithoutRepetition(RandomNumberGenerator.Create(13), count, [1.0, 2.0, 3.0]).ToArray();

        chosen.Length.ShouldBe(Math.Min(count, items.Length));
        chosen.ShouldBeUnique();
        chosen.ShouldBeSubsetOf(items);
    }

    // Interior draws distinguish proportional from uniform picks when totals overflow or are tiny.
    // With subnormal weights the first interval ends at 0.25, even when the unscaled product rounds up.
    [Theory]
    [InlineData(double.MaxValue, double.MaxValue / 2, 1.0, 0.6, 0)]
    [InlineData(1e-300, 2e-300, 3e-300, 0.25, 1)]
    [InlineData(double.Epsilon, 3 * double.Epsilon, 0.0, 0.2, 0)]
    [InlineData(double.Epsilon, 3 * double.Epsilon, 0.0, 0.3, 1)]
    public void SampleProportionalWithoutRepetition_PreservesWeightRatiosAtExtremeScales(
        double first, double second, double third, double draw, int expected)
    {
        int[] positions = [0, 1, 2];
        var random = new SequenceRandomNumberGenerator(draw);

        var chosen = positions.SampleProportionalWithoutRepetition(random, 1, [first, second, third]).Single();

        chosen.ShouldBe(expected);
    }

    // weights: every path of the sampler, including infinities, never-chosen values, equal weights, tiny and huge totals
    public static TheoryData<double[]> RemainingWeights => new()
    {
        { [1.0, 2.0, 3.0, 4.0, 5.0] },
        { [0.0, 1.0, 0.0, 2.0] },
        { [double.NaN, -1.0, 3.0, double.PositiveInfinity, double.PositiveInfinity, 2.0] },
        { [double.NegativeInfinity, 5.0, 0.0] },
        { [2.0, 2.0, 2.0, 0.0] },
        { [0.0, 0.0, 0.0] },
        { [1e-300, 2e-300, 3e-300] },
        { [double.MaxValue, double.MaxValue / 2, 1.0] }
    };

    [Theory]
    [MemberData(nameof(RemainingWeights))]
    public void SampleProportionalWithoutRepetition_PicksAsASamplerOverTheRemainingWeights(double[] weights)
    {
        var positions = Enumerable.Range(0, weights.Length).ToArray();

        // Alternate the first and last selectable entries as the remaining set shrinks.
        double[] draws = [0.0, Boundaries.JustBelowOne, 0.5, 0.0, Boundaries.JustBelowOne];
        var chosen = positions.SampleProportionalWithoutRepetition(new SequenceRandomNumberGenerator(draws), weights.Length, weights);

        chosen.ShouldBe(SamplerPicks(weights, new SequenceRandomNumberGenerator(draws)));
    }

    [Fact]
    public void SampleProportionalWithoutRepetition_ChoosesEqualItemsAtDifferentPositions()
    {
        string[] items = ["same", "same"];

        items.SampleProportionalWithoutRepetition(RandomNumberGenerator.Create(1), 2, [1.0, 1.0]).ShouldBe(["same", "same"]);
    }

    [Fact]
    public void SampleProportionalWithoutRepetition_ChoosesNeverChosenItemsOnlyWhenNothingElseRemains()
    {
        // The positive weight is the only selectable entry, then the zero weight is the only item left; neither pick draws.
        Items.SampleProportionalWithoutRepetition(new SequenceRandomNumberGenerator(), 2, [0.0, 1.0]).ShouldBe(["second", "first"]);
    }

    // One sampler per pick over the weights of the positions not chosen yet.
    private static List<int> SamplerPicks(double[] weights, IRandomNumberGenerator random)
    {
        var positions = Enumerable.Range(0, weights.Length).ToList();
        var remainingWeights = weights.ToList();
        var picks = new List<int>();
        while (positions.Count > 0)
        {
            var index = new WeightedIndexSampler(positions.Count, remainingWeights).Sample(random);
            picks.Add(positions[index]);
            positions.RemoveAt(index);
            remainingWeights.RemoveAt(index);
        }

        return picks;
    }
}
