using HEAL.HeuristicLib.Tests.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Random;

public sealed class RandomByteDrawTests
{
    private const double FirstDrawOfByteOne = 1.0 / 256;

    public static TheoryData<double, byte> ByteMappings => new()
    {
        { 0.0, 0 },
        { Math.BitDecrement(FirstDrawOfByteOne), 0 },
        { FirstDrawOfByteOne, 1 },
        { 0.5, 128 },
        { Boundaries.JustBelowOne, 255 }
    };

    // draw d in [0, 1): byte floor(256 d), so byte 1 starts at d = 1/256 and the largest draw gives 255
    [Theory]
    [MemberData(nameof(ByteMappings))]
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

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void NextBytes_EqualsRepeatedSingleDraws(int length)
    {
        var singles = RandomNumberGenerator.Create(5);
        var expected = Enumerable.Range(0, length).Select(_ => singles.NextByte()).ToArray();

        RandomNumberGenerator.Create(5).NextBytes(length).ShouldBe(expected);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void NextBytes_FillsDestinationSpanLikeTheArrayForm(int length)
    {
        var expected = RandomNumberGenerator.Create(9).NextBytes(length);
        var destination = new byte[length];

        RandomNumberGenerator.Create(9).NextBytes(destination);

        destination.ShouldBe(expected);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void NextBytes_TakesOneDrawPerByte(int length)
    {
        var random = new SequenceRandomNumberGenerator(Enumerable.Repeat(0.5, length).ToArray());

        random.NextBytes(length).ShouldBe(Enumerable.Repeat((byte)128, length));
        Should.Throw<InvalidOperationException>(() => random.NextDouble());
    }

    [Fact]
    public void NextBytes_SeededDrawsCoverEveryByteValue()
    {
        // With a fixed seed, 10000 draws miss a given byte value with probability below 1e-16.
        var values = RandomNumberGenerator.Create(3).NextBytes(10_000);

        values.Distinct().Count().ShouldBe(256);
    }
}
