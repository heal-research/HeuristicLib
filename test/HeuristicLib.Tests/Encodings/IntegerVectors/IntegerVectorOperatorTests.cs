using HEAL.HeuristicLib.Encodings.IntegerVectors;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Tests.TestSupport.Random;
using DiscreteCrossover = HEAL.HeuristicLib.Encodings.IntegerVectors.DiscreteCrossover;
using IntegerUniformMutator = HEAL.HeuristicLib.Encodings.IntegerVectors.UniformMutator;
using SinglePointCrossover = HEAL.HeuristicLib.Encodings.IntegerVectors.SinglePointCrossover;

namespace HEAL.HeuristicLib.Tests.Operators.IntegerVectors;

public class IntegerVectorOperatorTests
{
    [Fact]
    public void DiscreteCrossover_SelectsEachCoordinateIndependently()
    {
        IntegerVector first = [1, 2, 3];
        IntegerVector second = [4, 5, 6];
        var result = DiscreteCrossover.Cross(new SequenceRandomNumberGenerator(0, 0.9, 0), [first, second]);
        result.ShouldBe(new IntegerVector(1, 5, 3));
        first.ShouldBe(new IntegerVector(1, 2, 3));
        second.ShouldBe(new IntegerVector(4, 5, 6));
    }

    [Fact]
    public void SinglePointCrossover_UsesTheRequestedCutWithoutRandomness()
    {
        var result = SinglePointCrossover.Cross([1, 2, 3, 4], [5, 6, 7, 8], new SequenceRandomNumberGenerator(), 2);
        result.ShouldBe(new IntegerVector(1, 2, 7, 8));
    }

    [Fact]
    public void UniformMutator_UsesCoordinateBoundsAndPreservesParent()
    {
        IntegerVector parent = [1, 12, 23];
        var result = IntegerUniformMutator.Mutate(parent, new SequenceRandomNumberGenerator(0.5, 0.5), [0, 10, 20], [9, 19, 29], positions: 1);
        result.ShouldBe(new IntegerVector(1, 15, 23));
        parent.ShouldBe(new IntegerVector(1, 12, 23));
    }

    [Fact]
    public void UniformMutator_BroadcastsScalarBounds()
    {
        var result = IntegerUniformMutator.Mutate([1, 2, 3], new SequenceRandomNumberGenerator(0, 0.99), [0], [9], positions: 1);
        result.ShouldBe(new IntegerVector(9, 2, 3));
    }

    [Fact]
    public void DiscreteSinglePointAndUniform_MatchReferenceExamples()
    {
        IntegerVector first = [2, 2, 3, 5, 1];
        IntegerVector second = [4, 1, 3, 2, 8];
        DiscreteCrossover.Cross(new SequenceRandomNumberGenerator(0, 0, 0.75, 0, 0.75), [first, second])
            .ShouldBe(new IntegerVector(2, 2, 3, 5, 8));
        SinglePointCrossover.Cross(first, second, new SequenceRandomNumberGenerator(0.5))
            .ShouldBe(new IntegerVector(2, 2, 3, 2, 8));
        IntegerUniformMutator.Mutate(first, new SequenceRandomNumberGenerator(0.6, 0.3), [0], [9], positions: 1)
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
        IntegerUniformMutator.Mutate([0], new SequenceRandomNumberGenerator(0.75), [int.MinValue], [int.MaxValue], positions: 1)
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
        RoundedUniformArithmeticCrossover.Cross(new SequenceRandomNumberGenerator(), maximum, maximum, minimum, maximum, 0.5, 1.0).ShouldBe(maximum);
    }

    [Fact]
    public void RoundedOperators_RespectMidpointRoundingAndParentOrder()
    {
        RoundedUniformArithmeticCrossover.Cross(new SequenceRandomNumberGenerator(), [0, 1, -1, -2], [1, 2, 0, -1], [-10], [10], 0.5, 1.0)
            .ShouldBe(new IntegerVector(1, 2, -1, -2));
        RoundedLocalCrossover.Cross(new SequenceRandomNumberGenerator(0.5, 0.5), [0, 1], [1, 2], [-10], [10])
            .ShouldBe(new IntegerVector(1, 2));
        RoundedHeuristicCrossover.Cross(new SequenceRandomNumberGenerator(0.5), [2, 8], [8, 2], [-10], [20])
            .ShouldBe(new IntegerVector(-1, 11));
        RoundedBlendAlphaBetaCrossover.Cross(new SequenceRandomNumberGenerator(0, 0.99), [2, 8], [8, 2], [-20], [20], 0.75, 0.25)
            .ShouldBe(new IntegerVector(-2, 12));
    }

    [Fact]
    public void Mutators_SelectPositionsWithinCoordinateBoundsAndLeaveParentsUnchanged()
    {
        IntegerVector parent = [2, 12];
        IntegerUniformMutator.Mutate(parent, new SequenceRandomNumberGenerator(), [0, 10], [4, 14], 0.0)
            .ShouldBe(new IntegerVector(2, 12));
        IntegerUniformMutator.Mutate(parent, new SequenceRandomNumberGenerator(0, 0.99), [0, 10], [4, 14], 1.0)
            .ShouldBe(new IntegerVector(0, 14));
        RoundedNormalMutator.Mutate(parent, new SequenceRandomNumberGenerator(0.75, 0.5, 0.75, 0.5), [0, 10], [4, 14], [0, 0], positions: 1.0)
            .ShouldBe(parent);
        RoundedNormalMutator.Mutate(parent, new SequenceRandomNumberGenerator(0.9, 0.75, 0.5), [0, 10], [4, 14], [0, 0], positions: 1)
            .ShouldBe(parent);
        parent.ShouldBe(new IntegerVector(2, 12));
    }

    [Theory]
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
        Should.Throw<ArgumentException>(() => IntegerUniformMutator.Mutate([0, 0], random, [-1, 1], [1, -1], positions: 1));
        Should.Throw<ArgumentException>(() => IntegerUniformMutator.Mutate([0, 0], random, [-1, 1], [1, -1], 0));
        Should.Throw<ArgumentException>(() => RoundedNormalMutator.Mutate([0, 0], random, [-1, 1], [1, -1], [1], positions: 1));
        Should.Throw<ArgumentException>(() => RoundedNormalMutator.Mutate([0, 0], random, [-1, 1], [1, -1], [1], positions: 1.0));
        Should.Throw<ArgumentException>(() => IntegerUniformMutator.Mutate([], random, [1], [-1], positions: 1));
        Should.Throw<ArgumentException>(() => RoundedNormalMutator.Mutate([], random, [1], [-1], [1], positions: 1.0));
    }

    [Fact]
    public void UniformMutator_CountAboveTheLengthChangesEveryPosition()
    {
        new IntegerUniformMutator().Positions.ShouldBe(1);
        IntegerUniformMutator.Mutate([1, 2], new SequenceRandomNumberGenerator(0, 0.99), [0], [9], positions: 5)
            .ShouldBe(new IntegerVector(0, 9));
    }

    [Fact]
    public void RoundedNormalMutator_ChangesEveryPositionByDefault()
    {
        new RoundedNormalMutator().Positions.ShouldBe(1.0);
        RoundedNormalMutator.Mutate([0, 0], new SequenceRandomNumberGenerator(0.75, 0.5, 0.75, 0.5), [-10], [10], [1], positions: 1.0)
            .ShouldBe(new IntegerVector(2, 2));
    }

    [Fact]
    public void RoundedUniformArithmeticCrossover_AveragesOnlySelectedPositions()
    {
        new RoundedUniformArithmeticCrossover().Positions.ShouldBe(1.0);
        RoundedUniformArithmeticCrossover.Cross(new SequenceRandomNumberGenerator(0.5), [0, 0], [10, 10], [0], [10], 0.5, 1)
            .ShouldBe(new IntegerVector(0, 5));
        RoundedUniformArithmeticCrossover.Cross(new SequenceRandomNumberGenerator(), [0, 0], [10, 10], [0], [10], 0.5, 1.0)
            .ShouldBe(new IntegerVector(5, 5));
    }

    private static IntegerVector Cross(string name, IRandomNumberGenerator random, IntegerVector first, IntegerVector second, IntegerVector minimum, IntegerVector maximum) => name switch
    {
        "Alpha" => RoundedBlendAlphaCrossover.Cross(random, [first, second], minimum, maximum, 0.5),
        "AlphaBeta" => RoundedBlendAlphaBetaCrossover.Cross(random, first, second, minimum, maximum, 0.75, 0.25),
        "Heuristic" => RoundedHeuristicCrossover.Cross(random, first, second, minimum, maximum),
        "Local" => RoundedLocalCrossover.Cross(random, first, second, minimum, maximum),
        "Arithmetic" => RoundedUniformArithmeticCrossover.Cross(random, first, second, minimum, maximum, 0.5, 0.5),
        _ => throw new ArgumentOutOfRangeException(nameof(name))
    };
}
