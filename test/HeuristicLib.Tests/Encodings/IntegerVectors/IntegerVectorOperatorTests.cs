using HEAL.HeuristicLib.Encodings.IntegerVectors;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Tests.TestSupport;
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
    public void UniformMutator_ChangesOnePositionByDefaultAndBroadcastsScalarBounds()
    {
        new IntegerUniformMutator().Positions.ShouldBe(1);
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
    public void UniformMutator_IncludesTheUpperBoundOfTheFullIntRange()
    {
        IntegerUniformMutator.Mutate([0], new SequenceRandomNumberGenerator(Boundaries.JustBelowOne), [int.MinValue], [int.MaxValue], positions: 1)
            .ShouldBe(new IntegerVector(int.MaxValue));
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

    // One row per factor class forwarded to the blend interval of parents 2 and 6 within [-10, 20].
    [Theory]
    [InlineData(2, 6, double.NaN, double.NaN, 2)]
    [InlineData(2, 6, -0.75, -0.75, 3)]
    [InlineData(2, 6, double.PositiveInfinity, 0.0, -10)]
    public void RoundedBlendAlphaBeta_SamplesTheBlendIntervalForEveryFactor(int better, int worse, double alpha, double beta, int expected)
    {
        RoundedBlendAlphaBetaCrossover.Cross(new SequenceRandomNumberGenerator(0), [better], [worse], [-10], [20], alpha, beta)
            .ShouldBe(new IntegerVector(expected));
    }

    // Parents 2 and 3 narrowed to [2.2, 2.6] hold no integer, so the midpoint 2.4 rounds without drawing.
    [Fact]
    public void RoundedBlendAlphaBeta_RoundsTheMidpointWithoutDrawingWhenNoIntegerFits()
    {
        RoundedBlendAlphaBetaCrossover.Cross(new SequenceRandomNumberGenerator(), [2], [3], [-10], [20], -0.2, -0.4)
            .ShouldBe(new IntegerVector(2));
    }

    [Fact]
    public void RoundedBlendAlpha_ExtendsBothSidesToTheBoundsForAnInfiniteAlpha()
    {
        // The interval [-10, 20] holds 31 integers; the draw 0.5 takes the sixteenth.
        RoundedBlendAlphaCrossover.Cross(new SequenceRandomNumberGenerator(0.5), [[2], [6]], [-10], [20], double.PositiveInfinity)
            .ShouldBe(new IntegerVector(5));
    }

    // Forwarding rows for NaN and an infinite weight. The WeightedAverage table owns the classes.
    [Theory]
    [InlineData(double.NaN, 0, 10)]
    [InlineData(double.PositiveInfinity, -100, 100)]
    public void RoundedUniformArithmetic_ForwardsUnusualWeights(double alpha, int first, int second)
    {
        RoundedUniformArithmeticCrossover.Cross(new SequenceRandomNumberGenerator(), [0, 10], [10, 0], [-100], [100], alpha, 1.0)
            .ShouldBe(new IntegerVector(first, second));
    }

    [Fact]
    public void RoundedBlendAlpha_BroadcastsScalarBounds()
    {
        // Without extension each coordinate samples between its parents; the lowest draw takes the lower parent.
        RoundedBlendAlphaCrossover.Cross(new SequenceRandomNumberGenerator(0, 0), [[0, 7], [2, 9]], [-10], [10], 0)
            .ShouldBe(new IntegerVector(0, 7));
    }

    // The first parent runs over 0 to 9 and the second is one larger, so every midpoint is a half and their mean is 5.
    [Fact]
    public void RoundedUniformArithmetic_DoesNotShiftTheMidpointsOfIntegerParents()
    {
        var first = IntegerVector.Create([.. Enumerable.Range(0, 10)]);
        var second = IntegerVector.Create([.. Enumerable.Range(1, 10)]);

        RoundedUniformArithmeticCrossover.Cross(new SequenceRandomNumberGenerator(), first, second, [-100], [100], 0.5, 1.0)
            .Average().ShouldBe(5.0, 1e-12);
    }

    [Fact]
    public void RoundedOperators_RespectMidpointRoundingAndParentOrder()
    {
        RoundedUniformArithmeticCrossover.Cross(new SequenceRandomNumberGenerator(), [0, 1, -1, -2], [1, 2, 0, -1], [-10], [10], 0.5, 1.0)
            .ShouldBe(new IntegerVector(0, 2, 0, -2));
        RoundedLocalCrossover.Cross(new SequenceRandomNumberGenerator(0.5, 0.5), [0, 1], [1, 2], [-10], [10])
            .ShouldBe(new IntegerVector(0, 2));
        RoundedHeuristicCrossover.Cross(new SequenceRandomNumberGenerator(0.5), [2, 8], [8, 2], [-10], [20])
            .ShouldBe(new IntegerVector(-1, 11));
        RoundedBlendAlphaBetaCrossover.Cross(new SequenceRandomNumberGenerator(0, 0.99), [2, 8], [8, 2], [-20], [20], 0.75, 0.25)
            .ShouldBe(new IntegerVector(-2, 12));
    }

    [Fact]
    public void Mutators_SelectPositionsWithinCoordinateBoundsAndLeaveParentsUnchanged()
    {
        IntegerVector parent = [2, 12];
        IntegerUniformMutator.Mutate(parent, new SequenceRandomNumberGenerator(0, 0.99), [0, 10], [4, 14], 1.0)
            .ShouldBe(new IntegerVector(0, 14));
        RoundedNormalMutator.Mutate(parent, new SequenceRandomNumberGenerator(0.75, 0.5, 0.75, 0.5), [0, 10], [4, 14], [0, 0], positions: 1.0)
            .ShouldBe(parent);
        RoundedNormalMutator.Mutate(parent, new SequenceRandomNumberGenerator(0.9, 0.75, 0.5), [0, 10], [4, 14], [0, 0], positions: 1)
            .ShouldBe(parent);
        parent.ShouldBe(new IntegerVector(2, 12));
    }

    [Fact]
    public void Mutators_RejectReversedBoundsBeforeRandomness()
    {
        var random = new SequenceRandomNumberGenerator();
        Should.Throw<ArgumentException>(() => IntegerUniformMutator.Mutate([0, 0], random, [-1, 1], [1, -1], positions: 1));
        Should.Throw<ArgumentException>(() => RoundedNormalMutator.Mutate([0, 0], random, [-1, 1], [1, -1], [1], positions: 1));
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
