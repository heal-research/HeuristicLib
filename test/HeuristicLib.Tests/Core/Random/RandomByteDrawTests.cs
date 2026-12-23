using HEAL.HeuristicLib.Tests.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Core.Random;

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

    // Empty, singleton and two-byte outputs consume exactly one draw per byte, in order.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void NextBytes_FillsBothFormsInDrawOrder(int length)
    {
        double[] draws = [0.5, Boundaries.JustBelowOne, 0.25];
        byte[] expected = [128, 255];
        var arrayRandom = new SequenceRandomNumberGenerator(draws);
        var spanRandom = new SequenceRandomNumberGenerator(draws);
        var destination = new byte[length];

        arrayRandom.NextBytes(length).ShouldBe(expected[..length]);
        spanRandom.NextBytes(destination);

        destination.ShouldBe(expected[..length]);
        arrayRandom.NextDouble().ShouldBe(draws[length]);
        spanRandom.NextDouble().ShouldBe(draws[length]);
    }
}
