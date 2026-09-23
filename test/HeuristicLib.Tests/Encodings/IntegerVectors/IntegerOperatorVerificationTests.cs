using HEAL.HeuristicLib.Encodings.IntegerVectors;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Tests.TestSupport.Random;
using DiscreteCrossover = HEAL.HeuristicLib.Encodings.IntegerVectors.DiscreteCrossover;
using SinglePointCrossover = HEAL.HeuristicLib.Encodings.IntegerVectors.SinglePointCrossover;
using UniformOnePositionMutator = HEAL.HeuristicLib.Encodings.IntegerVectors.UniformOnePositionMutator;

namespace HEAL.HeuristicLib.Tests.Operators.IntegerVectors;

public class IntegerOperatorVerificationTests
{
    [Fact]
    public void BasicOperators_MatchReferenceExamples()
    {
        IntegerVector first = [2, 2, 3, 5, 1];
        IntegerVector second = [4, 1, 3, 2, 8];
        DiscreteCrossover.Cross(new SequenceRandomNumberGenerator(0, 0, 0.75, 0, 0.75), [first, second])
            .ShouldBe(new IntegerVector(2, 2, 3, 5, 8));
        SinglePointCrossover.Cross(first, second, new SequenceRandomNumberGenerator(0.5))
            .ShouldBe(new IntegerVector(2, 2, 3, 2, 8));
        UniformOnePositionMutator.Mutate(first, new SequenceRandomNumberGenerator(0.6, 0.3), [0], [9])
            .ShouldBe(new IntegerVector(2, 2, 3, 3, 1));
    }

    [Fact]
    public void BasicCrossovers_ValidateBeforeRandomnessAndHandleShortInputs()
    {
        var random = new SequenceRandomNumberGenerator();
        Should.Throw<ArgumentException>(() => DiscreteCrossover.Cross(random, []));
        Should.Throw<ArgumentException>(() => SinglePointCrossover.Cross([0, 1], [1, 2], random, -1));
        Should.Throw<ArgumentException>(() => SinglePointCrossover.Cross([0, 1], [1, 2], random, 3));
        SinglePointCrossover.Cross([], [], random).ShouldBeEmpty();
        SinglePointCrossover.Cross([3], [4], random).ShouldBe(new IntegerVector(3));
        DiscreteCrossover.Cross(random, [[], []]).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("Average")]
    [InlineData("Alpha")]
    [InlineData("AlphaBeta")]
    [InlineData("Heuristic")]
    [InlineData("Local")]
    [InlineData("Arithmetic")]
    public void RoundedCrossovers_ValidateAllInputsBeforeRandomness(string name)
    {
        var random = new SequenceRandomNumberGenerator();
        Should.Throw<ArgumentException>(() => Cross(name, random, [0, 1], [0, 1], [0, 0, 0], [10]));
        Should.Throw<ArgumentException>(() => Cross(name, random, [0, 1], [0, 1], [0, 5], [10, 4]));
        Cross(name, random, [], [], [0], [10]).ShouldBeEmpty();
    }

    [Fact]
    public void IntegerSampling_CoversTheEntireIntRange()
    {
        var draws = new SequenceRandomNumberGenerator(0, 0.25, 0.5, 0.75, Math.BitDecrement(1.0));
        draws.NextInts(5, int.MinValue, int.MaxValue, true)
            .ShouldBe([int.MinValue, -1073741824, 0, 1073741824, int.MaxValue]);
        new SequenceRandomNumberGenerator(0.75).NextInt(int.MinValue, int.MaxValue, true).ShouldBe(1073741824);
        UniformOnePositionMutator.Mutate([0], new SequenceRandomNumberGenerator(0, 0.75), [int.MinValue], [int.MaxValue])
            .ShouldBe(new IntegerVector(1073741824));
    }

    [Fact]
    public void RoundedOperators_DoNotOverflowParentalDifferences()
    {
        IntegerVector minimum = [int.MinValue];
        IntegerVector maximum = [int.MaxValue];
        RoundedBlendAlphaCrossover.Cross(new SequenceRandomNumberGenerator(0.5), [minimum, maximum], minimum, maximum, 0)
            .ShouldBe(new IntegerVector(0));
        RoundedBlendAlphaBetaCrossover.Cross(new SequenceRandomNumberGenerator(0.5), minimum, maximum, minimum, maximum, 0, 0)
            .ShouldBe(new IntegerVector(0));
        RoundedHeuristicCrossover.Cross(new SequenceRandomNumberGenerator(0.5), maximum, minimum, minimum, maximum)
            .ShouldBe(maximum);
        RoundedHeuristicCrossover.Cross(new SequenceRandomNumberGenerator(0.5), minimum, maximum, minimum, maximum)
            .ShouldBe(minimum);
        RoundedAverageCrossover.Cross(new SequenceRandomNumberGenerator(), [maximum, maximum], minimum, maximum).ShouldBe(maximum);
    }

    [Fact]
    public void RoundedOperators_RespectMidpointRoundingAndParentOrder()
    {
        RoundedAverageCrossover.Cross(new SequenceRandomNumberGenerator(), [[0, 1, -1, -2], [1, 2, 0, -1]], [-10], [10])
            .ShouldBe(new IntegerVector(1, 2, -1, -2));
        RoundedLocalCrossover.Cross(new SequenceRandomNumberGenerator(0.5, 0.5), [0, 1], [1, 2], [-10], [10])
            .ShouldBe(new IntegerVector(1, 2));
        RoundedHeuristicCrossover.Cross(new SequenceRandomNumberGenerator(0.5), [2, 8], [8, 2], [-10], [20])
            .ShouldBe(new IntegerVector(-1, 11));
        RoundedBlendAlphaBetaCrossover.Cross(new SequenceRandomNumberGenerator(0, 0.99), [2, 8], [8, 2], [-20], [20], 0.75, 0.25)
            .ShouldBe(new IntegerVector(-2, 12));
    }

    [Fact]
    public void ExistingMutationVariants_UseCoordinateBoundsAndLeaveParentsUnchanged()
    {
        IntegerVector parent = [2, 12];
        UniformSomePositionsMutator.Mutate(parent, new SequenceRandomNumberGenerator(0.9, 0.9, 0.9, 0.5), [0, 10], [4, 14], 0, true)
            .ShouldBe(new IntegerVector(2, 12));
        UniformSomePositionsMutator.Mutate(parent, new SequenceRandomNumberGenerator(0, 0, 0, 0.99), [0, 10], [4, 14], 1, false)
            .ShouldBe(new IntegerVector(0, 14));
        RoundedNormalAllPositionsMutator.Mutate(parent, new SequenceRandomNumberGenerator(0.75, 0.5, 0.75, 0.5), [0, 10], [4, 14], [0, 0])
            .ShouldBe(parent);
        RoundedNormalOnePositionMutator.Mutate(parent, new SequenceRandomNumberGenerator(0.9, 0.75, 0.5), [0, 10], [4, 14], [0, 0])
            .ShouldBe(parent);
        parent.ShouldBe(new IntegerVector(2, 12));
    }

    [Theory]
    [InlineData("Average")]
    [InlineData("Alpha")]
    [InlineData("AlphaBeta")]
    [InlineData("Heuristic")]
    [InlineData("Local")]
    [InlineData("Arithmetic")]
    public void RoundedCrossovers_PreserveCoordinateBoundsAcrossSeeds(string name)
    {
        IntegerVector first = [-3, 5, 20];
        IntegerVector second = [-1, 8, 20];
        IntegerVector minimum = [-3, 5, 20];
        IntegerVector maximum = [-1, 8, 20];
        var space = new IntegerVectorSearchSpace(3, minimum, maximum);
        for (var seed = 0; seed < 100; seed++)
            space.Contains(Cross(name, RandomNumberGenerator.Create(seed), first, second, minimum, maximum)).ShouldBeTrue();
        first.ShouldBe(new IntegerVector(-3, 5, 20));
        second.ShouldBe(new IntegerVector(-1, 8, 20));
    }

    [Fact]
    public void Mutators_RejectReversedBoundsBeforeRandomness()
    {
        var random = new SequenceRandomNumberGenerator();
        Should.Throw<ArgumentException>(() => UniformOnePositionMutator.Mutate([0, 0], random, [-1, 1], [1, -1]));
        Should.Throw<ArgumentException>(() => UniformSomePositionsMutator.Mutate([0, 0], random, [-1, 1], [1, -1], 0));
        Should.Throw<ArgumentException>(() => RoundedNormalOnePositionMutator.Mutate([0, 0], random, [-1, 1], [1, -1], [1]));
        Should.Throw<ArgumentException>(() => RoundedNormalAllPositionsMutator.Mutate([0, 0], random, [-1, 1], [1, -1], [1]));
        Should.Throw<ArgumentException>(() => UniformOnePositionMutator.Mutate([], random, [1], [-1]));
        Should.Throw<ArgumentException>(() => RoundedNormalAllPositionsMutator.Mutate([], random, [1], [-1], [1]));
    }

    private static IntegerVector Cross(string name, IRandomNumberGenerator random, IntegerVector first, IntegerVector second, IntegerVector minimum, IntegerVector maximum) => name switch
    {
        "Average" => RoundedAverageCrossover.Cross(random, [first, second], minimum, maximum),
        "Alpha" => RoundedBlendAlphaCrossover.Cross(random, [first, second], minimum, maximum, 0.5),
        "AlphaBeta" => RoundedBlendAlphaBetaCrossover.Cross(random, first, second, minimum, maximum, 0.75, 0.25),
        "Heuristic" => RoundedHeuristicCrossover.Cross(random, first, second, minimum, maximum),
        "Local" => RoundedLocalCrossover.Cross(random, first, second, minimum, maximum),
        "Arithmetic" => RoundedUniformArithmeticCrossover.Cross(random, first, second, minimum, maximum, 0.5, 0.5),
        _ => throw new ArgumentOutOfRangeException(nameof(name))
    };
}
