using HEAL.HeuristicLib.Encodings.BoolVectors;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Operators.BoolVectors;

public class BinaryOperatorVerificationTests
{
    [Fact]
    public void UniformCrossover_MatchesBothReferenceExamples()
    {
        BoolVector first = [false, false, false, false, true, false, false, false, false];
        BoolVector second = [true, true, false, true, false, false, false, false, true];
        double[] draws = [0.35, 0.62, 0.18, 0.42, 0.83, 0.76, 0.39, 0.51, 0.36];
        BitUniformCrossover.Cross(new SequenceRandomNumberGenerator(draws), [first, second])
            .ShouldBe(new BoolVector(false, true, false, false, false, false, false, false, false));
        BitUniformCrossover.Cross(new SequenceRandomNumberGenerator(draws), [second, first])
            .ShouldBe(new BoolVector(true, false, false, true, true, false, false, false, true));
        first[4].ShouldBeTrue();
        second[4].ShouldBeFalse();
    }

    [Fact]
    public void UniformCrossover_ValidatesParentCountAndAcceptsEmptyCandidates()
    {
        Should.Throw<ArgumentException>(() => BitUniformCrossover.Cross(new SequenceRandomNumberGenerator(), []));
        BitUniformCrossover.Cross(new SequenceRandomNumberGenerator(), [[], []]).ShouldBeEmpty();
    }

    [Fact]
    public void SomePositionsMutation_MatchesReferenceExample()
    {
        BoolVector parent = [true, false, true, false, false, false, false, true, false];
        BitFlipMutator.Mutate(parent, new SequenceRandomNumberGenerator(0.3, 0.3, 0.1, 0.1, 0.3, 0.3, 0.3, 0.1, 0.3), 0.2)
            .ShouldBe(new BoolVector(true, false, false, true, false, false, false, false, false));
        parent[2].ShouldBeTrue();
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(double.NaN, false)]
    [InlineData(-1, false)]
    [InlineData(2, true)]
    public void BitFlip_UsesThresholdSemantics(double probability, bool expected)
    {
        BitFlipMutator.Mutate([false, false], new SequenceRandomNumberGenerator(0, 0.99), probability)
            .ShouldBe(new BoolVector(expected, expected));
    }

    [Fact]
    public void DefaultBitFlipProbability_ScalesWithLengthAndUsesStrictComparison()
    {
        BitFlipMutator.Mutate([false, false, false, false], new SequenceRandomNumberGenerator(0, 0.249, 0.25, 0.99))
            .ShouldBe(new BoolVector(true, true, false, false));
        BitFlipMutator.Mutate([], new SequenceRandomNumberGenerator()).ShouldBeEmpty();
    }
}
