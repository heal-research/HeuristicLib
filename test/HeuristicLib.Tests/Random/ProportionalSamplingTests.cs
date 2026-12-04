using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Random;

public sealed class ProportionalSamplingTests
{
    private static readonly string[] Items = ["first", "second"];

    [Fact]
    public void SampleProportional_WithoutWindowingByDefault_KeepsTheSmallestWeightSelectable()
    {
        Items.SampleProportional(new SequenceRandomNumberGenerator(0.1), [1.0, 3.0]).ShouldBe("first");
        Items.SampleProportional(new SequenceRandomNumberGenerator(0.1), 1, [1.0, 3.0]).ShouldBe(["first"]);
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
        Items.SampleProportional(new SequenceRandomNumberGenerator(0.99), [1.0, 3.0], windowing: true, inverseProportional: true)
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

    [Fact]
    public void SampleProportional_ACount_EqualsRepeatedSingleSamples()
    {
        double[] weights = [1.0, 2.0, 3.0];
        string[] items = ["first", "second", "third"];
        var singles = RandomNumberGenerator.Create(11);
        var expected = Enumerable.Range(0, 20).Select(_ => items.SampleProportional(singles, weights)).ToArray();

        items.SampleProportional(RandomNumberGenerator.Create(11), 20, weights).ShouldBe(expected);
    }

    [Fact]
    public void SampleProportional_ASingleItemTakesNoDraw()
    {
        string[] items = ["only"];

        items.SampleProportional(new SequenceRandomNumberGenerator(), 3, [1.0]).ShouldBe(["only", "only", "only"]);
    }

    [Fact]
    public void SampleProportional_NegativeWeightsWithoutWindowingThrow()
    {
        Should.Throw<InvalidOperationException>(() => Items.SampleProportional(new SequenceRandomNumberGenerator(0.5), [-1.0, 1.0]));
    }

    [Fact]
    public void SampleProportional_RequiresOneWeightPerItem()
    {
        Should.Throw<ArgumentException>(() => Items.SampleProportional(new SequenceRandomNumberGenerator(0.5), [1.0, 2.0, 3.0]));
    }
}
