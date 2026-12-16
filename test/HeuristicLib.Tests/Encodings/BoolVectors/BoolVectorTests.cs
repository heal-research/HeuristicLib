using HEAL.HeuristicLib.Encodings.BoolVectors;

namespace HEAL.HeuristicLib.Tests.Genotypes.Vectors;

public sealed class BoolVectorTests
{
    // The four columns cover FF, FT, TF and TT. A scalar on either side broadcasts to both positions.
    public static TheoryData<bool[], bool[], bool[], bool[], bool[]> BinaryCases => new()
    {
        { [false, false, true, true], [false, true, false, true], [false, false, false, true], [false, true, true, true], [false, true, true, false] },
        { [true], [true, false], [true, false], [true, true], [false, true] },
        { [true, false], [false], [false, false], [true, false], [true, false] },
        { [true], [], [], [], [] },
        { [], [true], [], [], [] }
    };

    [Theory]
    [MemberData(nameof(BinaryCases))]
    public void BinaryOperators_ApplyTruthTablesElementwise(bool[] left, bool[] right, bool[] andResult, bool[] orResult, bool[] xorResult)
    {
        var a = BoolVector.Create(left);
        var b = BoolVector.Create(right);

        (a & b).ToArray().ShouldBe(andResult);
        (a | b).ToArray().ShouldBe(orResult);
        (a ^ b).ToArray().ShouldBe(xorResult);
    }

    [Fact]
    public void Not_ComputesElementwiseNegation()
    {
        BoolVector vector = [true, false, true];
        bool[] expected = [false, true, false];

        BoolVector.Not(vector).ToArray().ShouldBe(expected);
        (!vector).ToArray().ShouldBe(expected);
    }

    [Fact]
    public void BinaryOperators_RejectIncompatibleLengths()
    {
        BoolVector a = [true, false];
        BoolVector b = [true, false, true];

        Should.Throw<ArgumentException>(() => BoolVector.And(a, b));
        Should.Throw<ArgumentException>(() => BoolVector.Or(a, b));
        Should.Throw<ArgumentException>(() => BoolVector.Xor(a, b));
    }

    // Empty, all false, mixed and all true distinguish the summary operations.
    [Theory]
    [InlineData(new bool[0], true, false, 0)]
    [InlineData(new[] { false, false }, false, false, 0)]
    [InlineData(new[] { true, false, true }, false, true, 2)]
    [InlineData(new[] { true, true }, true, true, 2)]
    public void Summaries_FollowTheElementDistribution(bool[] values, bool all, bool any, int trueCount)
    {
        var vector = new BoolVector(values);

        vector.All().ShouldBe(all);
        vector.Any().ShouldBe(any);
        vector.TrueCount().ShouldBe(trueCount);
    }
}
