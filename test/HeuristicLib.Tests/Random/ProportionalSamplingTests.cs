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

    // weights [1, 3] without windowing: the first item for draws below 1/4, the second from 1/4
    [Theory]
    [MemberData(nameof(CumulativeDraws))]
    public void SampleProportional_ChoosesByCumulativeWeightWithoutWindowingByDefault(double draw, string expected)
    {
        Items.SampleProportional(new SequenceRandomNumberGenerator(draw), [1.0, 3.0]).ShouldBe(expected);
        Items.SampleProportional(new SequenceRandomNumberGenerator(draw), 1, [1.0, 3.0]).ShouldBe([expected]);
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
    public void SampleProportional_NeverSelectsAZeroWeight()
    {
        Items.SampleProportional(new SequenceRandomNumberGenerator(0.0), [0.0, 1.0]).ShouldBe("second");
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

    [Fact]
    public void SampleProportional_ASingleItemTakesNoDraw()
    {
        string[] items = ["only"];

        items.SampleProportional(new SequenceRandomNumberGenerator(), 2, [1.0]).ShouldBe(["only", "only"]);
    }

    // weights without windowing: rejected below zero, accepted from zero
    [Fact]
    public void SampleProportional_NegativeWeightsWithoutWindowingThrow()
    {
        Should.Throw<InvalidOperationException>(() => Items.SampleProportional(new SequenceRandomNumberGenerator(0.5), [Boundaries.JustBelowZero, 1.0]));
        Items.SampleProportional(new SequenceRandomNumberGenerator(0.5), [0.0, 1.0]).ShouldBe("second");
    }

    [Fact]
    public void SampleProportional_RequiresOneWeightPerItem()
    {
        Should.Throw<ArgumentException>(() => Items.SampleProportional(new SequenceRandomNumberGenerator(0.5), [1.0, 2.0, 3.0]));
    }
}
