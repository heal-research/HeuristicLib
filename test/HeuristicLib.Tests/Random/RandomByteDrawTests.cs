using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Random;

public sealed class RandomByteDrawTests
{
    [Theory]
    [InlineData(0.0, 0)]
    [InlineData(0.5, 128)]
    [InlineData(0.999, 255)]
    public void NextByte_MapsTheDrawOntoAllByteValues(double draw, byte expected)
    {
        new SequenceRandomNumberGenerator(draw).NextByte().ShouldBe(expected);
    }

    [Fact]
    public void NextBytes_ReturnsTheSameBytesForTheSameSeed()
    {
        var first = RandomNumberGenerator.Create(17).NextBytes(32);
        var second = RandomNumberGenerator.Create(17).NextBytes(32);

        second.ShouldBe(first);
    }

    [Fact]
    public void NextBytes_EqualsRepeatedSingleDraws()
    {
        var singles = RandomNumberGenerator.Create(5);
        var expected = Enumerable.Range(0, 32).Select(_ => singles.NextByte()).ToArray();

        RandomNumberGenerator.Create(5).NextBytes(32).ShouldBe(expected);
    }

    [Fact]
    public void NextBytes_FillsDestinationSpanLikeTheArrayForm()
    {
        var expected = RandomNumberGenerator.Create(9).NextBytes(32);
        var destination = new byte[32];

        RandomNumberGenerator.Create(9).NextBytes(destination);

        destination.ShouldBe(expected);
    }

    [Fact]
    public void NextBytes_TakesOneDrawPerByte()
    {
        var random = new SequenceRandomNumberGenerator(0.0, 0.5, 0.999);

        random.NextBytes(3).ShouldBe([(byte)0, (byte)128, (byte)255]);
        Should.Throw<InvalidOperationException>(() => random.NextDouble());
    }

    [Fact]
    public void NextBytes_ZeroLengthDrawsNothing()
    {
        new SequenceRandomNumberGenerator().NextBytes(0).ShouldBeEmpty();
    }

    [Fact]
    public void NextBytes_SeededDrawsCoverEveryByteValue()
    {
        var values = RandomNumberGenerator.Create(3).NextBytes(10_000);

        values.Distinct().Count().ShouldBe(256);
    }
}
