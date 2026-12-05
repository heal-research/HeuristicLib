using HEAL.HeuristicLib.Tests.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Random;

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

    // weights [1, 3] without windowing: the first item for draws below 1/4, the second from 1/4
    [Theory]
    [MemberData(nameof(CumulativeDraws))]
    public void SampleProportional_ChoosesByCumulativeWeightWithoutWindowingByDefault(double draw, string expected)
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
    public void SampleProportional_Windowing_NeverSelectsTheSmallestWeight()
    {
        Items.SampleProportional(new SequenceRandomNumberGenerator(0.0), [1.0, 3.0], windowing: true).ShouldBe("second");
        Items.SampleProportional(new SequenceRandomNumberGenerator(0.0), 1, [1.0, 3.0], windowing: true).ShouldBe(["second"]);
    }

    [Fact]
    public void SampleProportional_InverseWindowing_NeverSelectsTheLargestWeight()
    {
        Items.SampleProportional(new SequenceRandomNumberGenerator(Boundaries.JustBelowOne), [1.0, 3.0], windowing: true, inverseProportional: true)
            .ShouldBe("first");
    }

    [Fact]
    public void SampleProportional_InverseWithoutWindowing_KeepsTheRatioForTheLargestFiniteWeight()
    {
        // Twice the largest weight minus each weight gives the ratio 2 : 1, so a draw of 0.6 picks the first item.
        Items.SampleProportional(new SequenceRandomNumberGenerator(0.6), [0.0, double.MaxValue], inverseProportional: true)
            .ShouldBe("first");
    }

    [Fact]
    public void SampleProportional_InverseWithoutWindowing_RejectsNegativeWeights()
    {
        Should.Throw<InvalidOperationException>(() =>
            Items.SampleProportional(new SequenceRandomNumberGenerator(0.5), [Boundaries.JustBelowZero, 1.0], inverseProportional: true));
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
        Array.Empty<string>().SampleProportional(new SequenceRandomNumberGenerator(), count, []).ShouldBeEmpty();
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
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    public void SampleProportionalWithoutRepetition_ChoosesEachItemAtMostOnce(int count)
    {
        string[] items = ["first", "second", "third"];

        var chosen = items.SampleProportionalWithoutRepetition(RandomNumberGenerator.Create(13), count, [1.0, 2.0, 3.0]).ToArray();

        chosen.Length.ShouldBe(Math.Min(count, items.Length));
        chosen.ShouldBeUnique();
        chosen.ShouldBeSubsetOf(items);
    }

    [Fact]
    public void SampleProportionalWithoutRepetition_ChoosesNeverChosenItemsOnlyWhenNothingElseRemains()
    {
        // The positive weight is the only selectable entry, then the zero weight is the only item left; neither pick draws.
        Items.SampleProportionalWithoutRepetition(new SequenceRandomNumberGenerator(), 2, [0.0, 1.0]).ShouldBe(["second", "first"]);
    }
}
