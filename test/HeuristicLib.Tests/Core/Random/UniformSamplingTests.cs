using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Core.Random;

public class UniformSamplingTests
{
    [Fact]
    public void IntegerRange_WiderThanIntMaxValue_CanSelectTheFirstItem()
    {
        var random = new SequenceRandomNumberGenerator(0);

        random.SampleRandomNumbers(int.MinValue, int.MaxValue, 1).ShouldBe([int.MinValue]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EmptySource_ProducesNoSamplesAndCannotSupplyASingleItem(bool indexed)
    {
        IEnumerable<int> empty = indexed ? Array.Empty<int>() : Enumerable.Range(1, 1).Where(static value => value == 0);
        var random = new SequenceRandomNumberGenerator();

        empty.SampleRandom(random, 2).ShouldBeEmpty();
        Should.Throw<ArgumentException>(() => empty.SampleRandom(random)).ParamName.ShouldBe("source");
    }

    [Fact]
    public void ZeroRequestedItems_DoNotEnumerateTheSourceOrDraw()
    {
        var source = Enumerable.Range(0, 1).Select<int, int>(static _ => throw new InvalidOperationException());
        var random = new SequenceRandomNumberGenerator();

        source.SampleRandom(random, 0).ShouldBeEmpty();
        source.SampleRandomWithoutRepetition(random, 0).ShouldBeEmpty();
    }

    [Fact]
    public void IteratorSampling_DistinguishesARealDefaultValueFromAnEmptySequence()
    {
        var source = Enumerable.Range(0, 2).Where(static value => value >= 0);
        var random = new SequenceRandomNumberGenerator(0.5, 0);

        source.SampleRandom(random, 2).ShouldBe([0, 1]);
    }
}
