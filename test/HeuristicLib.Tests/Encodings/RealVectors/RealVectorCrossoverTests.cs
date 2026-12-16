using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.SearchSpaces;
using HEAL.HeuristicLib.Tests.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Operators.RealVectors;

public class RealVectorCrossoverTests
{
    private static readonly RealVector first = [0.2, 0.2, 0.3, 0.5, 0.1];
    private static readonly RealVector second = [0.4, 0.1, 0.3, 0.2, 0.8];
    private static readonly BoundedRealVectorSearchSpace space = new(5, -1, 1);

    [Fact]
    public void DiscreteCrossover_SelectsAmongAllParents()
    {
        RealVector parent1 = [1, 2, 3];
        RealVector parent2 = [4, 5, 6];
        RealVector parent3 = [7, 8, 9];
        var result = DiscreteCrossover.Cross([parent1, parent2, parent3], new SequenceRandomNumberGenerator(0, 0.5, 0.9));
        result.ShouldBe(new RealVector(1, 5, 9));
        parent1.ShouldBe(new RealVector(1, 2, 3));
        parent2.ShouldBe(new RealVector(4, 5, 6));
        parent3.ShouldBe(new RealVector(7, 8, 9));
    }

    [Fact]
    public void DiscreteCrossover_RejectsInvalidParentsBeforeDrawingRandomness()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => DiscreteCrossover.Cross([], new SequenceRandomNumberGenerator()));
        Should.Throw<ArgumentOutOfRangeException>(() => DiscreteCrossover.Cross([[1]], new SequenceRandomNumberGenerator()));
    }

    [Fact]
    public void LocalCrossover_UsesAnIndependentWeightAtEachPosition()
    {
        RealVector parent1 = [0, 4, 8];
        RealVector parent2 = [8, 0, 4];
        var result = LocalCrossover.Cross(parent1, parent2, new SequenceRandomNumberGenerator(0, 0.25, 0.5));
        result.ShouldBe(new RealVector(8, 1, 6));
        parent1.ShouldBe(new RealVector(0, 4, 8));
        parent2.ShouldBe(new RealVector(8, 0, 4));
    }

    [Fact]
    public void LocalCrossover_DoesNotOverflowForOppositeExtremeParents()
    {
        LocalCrossover.Cross([-double.MaxValue], [double.MaxValue], new SequenceRandomNumberGenerator(0.5))[0].ShouldBe(0);
    }

    [Fact]
    public void BlendAlpha_MatchesReferenceExamples()
    {
        AssertNear(BlendAlphaCrossover.Cross(first, second, new SequenceRandomNumberGenerator(0.5, 0.5, 0.5, 0.5, 0.5), space),
            [0.3, 0.15, 0.3, 0.35, 0.45]);
        AssertNear(BlendAlphaCrossover.Cross(first, second, new SequenceRandomNumberGenerator(0.25, 0.75, 0.25, 0.75, 0.25), space, 0.25),
            [0.225, 0.1875, 0.3, 0.4625, 0.1875]);
        first.ShouldBe(new RealVector(0.2, 0.2, 0.3, 0.5, 0.1));
        second.ShouldBe(new RealVector(0.4, 0.1, 0.3, 0.2, 0.8));
    }

    [Fact]
    public void BlendAlpha_IsParentSymmetric()
    {
        RealVector left = [-1, 2];
        RealVector right = [1, 4];
        var domain = new BoundedRealVectorSearchSpace(2, -10, 10);
        BlendAlphaCrossover.Cross(left, right, new SequenceRandomNumberGenerator(0.25, 0.75), domain)
            .ShouldBe(BlendAlphaCrossover.Cross(right, left, new SequenceRandomNumberGenerator(0.25, 0.75), domain));
    }

    [Fact]
    public void BlendAlphaBeta_ExpandsTowardTheBetterParentInBothDirections()
    {
        var result = BlendAlphaBetaCrossover.Cross([2, 8], [8, 2], new SequenceRandomNumberGenerator(0, 0.999), [-20], [20], 0.75, 0.25);
        AssertNear(result, [-2.5, 12.488]);
        AssertNear(BlendAlphaBetaCrossover.Cross(first, second, new SequenceRandomNumberGenerator(0.5, 0.5, 0.5, 0.5, 0.5), space, 0.5, 0.5),
            [0.3, 0.15, 0.3, 0.35, 0.45]);
    }

    [Fact]
    public void HeuristicAndRandomConvex_MatchReferenceExamplesWithOneDraw()
    {
        AssertNear(HeuristicCrossover.Cross(first, second, new SequenceRandomNumberGenerator(0.3), space), [0.14, 0.23, 0.3, 0.59, -0.11]);
        AssertNear(RandomConvexCrossover.Cross(first, second, new SequenceRandomNumberGenerator(0.3)), [0.34, 0.13, 0.3, 0.29, 0.59]);
    }

    [Fact]
    public void ExtrapolatingCrossovers_ClampToBounds()
    {
        BlendAlphaCrossover.Cross([0], [1], new SequenceRandomNumberGenerator(0), [0], [1], 1)[0].ShouldBe(0);
        BlendAlphaBetaCrossover.Cross([1], [0], new SequenceRandomNumberGenerator(0.99), [0], [1], 1, 0)[0].ShouldBe(1);
        HeuristicCrossover.Cross([1], [0], new SequenceRandomNumberGenerator(0.5), [0], [1])[0].ShouldBe(1);
        UniformArithmeticCrossover.Cross([1], [0], new SequenceRandomNumberGenerator(), 2, [0], [1], 1.0)[0].ShouldBe(1);
    }

    [Fact]
    public void Heuristic_RejectsAnOverflowingParentalDifferenceBeforeDrawing()
    {
        Should.Throw<ArgumentException>(() => HeuristicCrossover.Cross([0, -double.MaxValue], [1, double.MaxValue], new SequenceRandomNumberGenerator(),
            [-double.MaxValue], [double.MaxValue]));
    }

    // Parents 2 and 6 are 4 apart within the bounds [-10, 20]. Factor classes: NaN, negative infinity, negative finite
    // (narrowing, then inverting), zero, positive finite (an end beyond the bound stays finite) and positive infinity.
    [Theory]
    [InlineData(2.0, 6.0, double.NaN, double.NaN, 2.0, 6.0)]
    [InlineData(2.0, 6.0, double.NegativeInfinity, double.NegativeInfinity, 20.0, -10.0)]
    [InlineData(2.0, 6.0, -0.25, -0.25, 3.0, 5.0)]
    [InlineData(2.0, 6.0, -0.75, -0.75, 5.0, 3.0)]
    [InlineData(2.0, 6.0, 0.0, 0.0, 2.0, 6.0)]
    [InlineData(2.0, 6.0, 0.5, 0.25, 0.0, 7.0)]
    [InlineData(2.0, 6.0, 10.0, 0.0, -38.0, 6.0)]
    [InlineData(2.0, 6.0, double.PositiveInfinity, 0.0, -10.0, 6.0)]
    [InlineData(2.0, 6.0, 0.0, double.PositiveInfinity, 2.0, 20.0)]
    [InlineData(6.0, 2.0, 0.5, 0.25, 1.0, 8.0)]
    [InlineData(3.0, 3.0, double.PositiveInfinity, double.NegativeInfinity, 3.0, 3.0)]
    public void BlendEnds_ExtendBeyondEachParentByItsFactor(double better, double worse, double alpha, double beta, double first, double second)
    {
        BlendAlphaBetaCrossover.BlendEnds(better, worse, alpha, beta, -10, 20).ShouldBe((first, second));
    }

    // Parents whose distance overflows: a widening factor is cut at the bound, and a narrowing one still meets them.
    [Theory]
    [InlineData(0.5, 0.0, -double.MaxValue, 1e308)]
    [InlineData(-0.5, -0.5, 0.0, 0.0)]
    public void BlendEnds_ScaleAnOverflowingDistance(double alpha, double beta, double first, double second)
    {
        BlendAlphaBetaCrossover.BlendEnds(-1e308, 1e308, alpha, beta, -double.MaxValue, double.MaxValue)
            .ShouldBe((first, second));
    }

    // One row per factor class forwarded to the blend interval: the sample is taken from the lower end to the upper end,
    // also for an inverted interval, and then clamped.
    [Theory]
    [InlineData(double.NaN, double.NaN, 0.5, 4.0)]
    [InlineData(-0.75, -0.75, 0.25, 3.5)]
    [InlineData(10.0, 0.0, 0.0, -10.0)]
    [InlineData(double.PositiveInfinity, 0.0, 0.5, -2.0)]
    [InlineData(double.NegativeInfinity, double.NegativeInfinity, 0.25, -2.5)]
    public void BlendAlphaBeta_SamplesTheBlendIntervalForEveryFactor(double alpha, double beta, double draw, double expected)
    {
        BlendAlphaBetaCrossover.Cross([2], [6], new SequenceRandomNumberGenerator(draw), [-10], [20], alpha, beta)
            .ShouldBe(new RealVector(expected));
    }

    // The first coordinate's interval collapses to 3 but still takes its draw, so the second coordinate takes 0.75.
    [Fact]
    public void BlendAlphaBeta_DrawsOncePerCoordinateEvenForACollapsedInterval()
    {
        BlendAlphaBetaCrossover.Cross([3, 2], [3, 6], new SequenceRandomNumberGenerator(0.125, 0.75), [-10], [20], 0, 0)
            .ShouldBe(new RealVector(3, 5));
    }

    // A zero first parent adds nothing even at an infinite weight, so the second parent's infinite value extrapolates to
    // the lower bound instead of becoming NaN.
    [Fact]
    public void UniformArithmetic_ExtrapolatesAnInfiniteParentToTheBound()
    {
        UniformArithmeticCrossover.Cross([0], [double.PositiveInfinity], new SequenceRandomNumberGenerator(), double.PositiveInfinity,
                [-10], [double.PositiveInfinity], 1.0)
            .ShouldBe(new RealVector(-10));
    }

    [Fact]
    public void Blends_CutAnOverflowingIntervalAtTheBounds()
    {
        // The second coordinate's interval overflows on both sides; the lowest draw takes the lower bound.
        BlendAlphaCrossover.Cross([0, -double.MaxValue], [1, double.MaxValue], new SequenceRandomNumberGenerator(0.5, 0.0),
                [-double.MaxValue], [double.MaxValue])
            .ShouldBe(new RealVector(0.5, -double.MaxValue));
    }

    [Fact]
    public void EmptyParents_DoNotDrawRandomness()
    {
        var random = new SequenceRandomNumberGenerator();
        DiscreteCrossover.Cross([[], []], random).ShouldBeEmpty();
        LocalCrossover.Cross([], [], random).ShouldBeEmpty();
        BlendAlphaCrossover.Cross([], [], random, [-1], [1]).ShouldBeEmpty();
        BlendAlphaBetaCrossover.Cross([], [], random, [-1], [1]).ShouldBeEmpty();
        HeuristicCrossover.Cross([], [], random, [-1], [1]).ShouldBeEmpty();
        RandomConvexCrossover.Cross([], [], random).ShouldBeEmpty();
        UniformArithmeticCrossover.Cross([], [], random, 0.5, [-1], [1], 1).ShouldBeEmpty();
        SimulatedBinaryCrossover.Cross(random, [], [], 2).ShouldBeEmpty();
        SinglePointCrossover.Cross([], [], random, [-1], [1]).ShouldBeEmpty();
    }

    // Unusual factors that configuration accepts: both infinities, a value just below zero and NaN.
    [Theory]
    [InlineData(double.NegativeInfinity)]
    [InlineData(Boundaries.JustBelowZero)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NaN)]
    public void BlendConfigurations_ResolveEveryFactor(double value)
    {
        Resolve(new BlendAlphaCrossover { Alpha = value }).ShouldNotBeNull();
        Resolve(new BlendAlphaBetaCrossover { Alpha = value, Beta = value }).ShouldNotBeNull();
    }

    [Fact]
    public void ConvexSampling_RequiresFiniteBoundsInItsContract()
    {
        var finite = new BoundedRealVectorSearchSpace(2, [-10, 0], [0, 10]);
        var infinite = new BoundedRealVectorSearchSpace(2, double.NegativeInfinity, double.PositiveInfinity);
        SearchSpaceCompatibility.IsCompatible(new LocalCrossover(), finite).ShouldBeTrue();
        SearchSpaceCompatibility.IsCompatible(new LocalCrossover(), infinite).ShouldBeFalse();
        SearchSpaceCompatibility.IsCompatible(new DiscreteCrossover(), infinite).ShouldBeTrue();
    }

    [Fact]
    public void UniformArithmetic_AveragesEveryPositionByDefault()
    {
        var crossover = new UniformArithmeticCrossover();
        crossover.Alpha.ShouldBe(0.5);
        crossover.Positions.ShouldBe(1.0);

        var child = UniformArithmeticCrossover.Cross([0, 10], [10, 0], new SequenceRandomNumberGenerator(), crossover.Alpha, [-100], [100], crossover.Positions);

        AssertNear(child, [5, 5]);
    }

    [Fact]
    public void UniformArithmetic_CopiesTheFirstParentAtUnselectedPositions()
    {
        UniformArithmeticCrossover.Cross([0, 10], [10, 0], new SequenceRandomNumberGenerator(0.5), 0.5, [-100], [100], 1)
            .ShouldBe(new RealVector(0, 5));
    }

    // Weight classes: NaN, negative infinity, extrapolation below zero, the endpoints with their neighbours,
    // interpolation, extrapolation above one and positive infinity. Equal values stay unchanged even for weights whose
    // terms would cancel or overflow. When the weighted terms overflow, the result is a step from the second value: finite
    // for close extremes, saturating for opposite ones.
    [Theory]
    [InlineData(0.0, 10.0, double.NaN, 0.0)]
    [InlineData(0.0, 10.0, double.NegativeInfinity, double.PositiveInfinity)]
    [InlineData(0.0, 10.0, -0.5, 15.0)]
    [InlineData(10.0, 0.0, Boundaries.JustBelowZero, -10 * double.Epsilon)]
    [InlineData(0.0, 10.0, 0.0, 10.0)]
    [InlineData(10.0, 0.0, Boundaries.JustAboveZero, 10 * double.Epsilon)]
    [InlineData(0.0, 10.0, 0.5, 5.0)]
    [InlineData(0.0, 10.0, Boundaries.JustBelowOne, 10 * (1 - Boundaries.JustBelowOne))]
    [InlineData(0.0, 10.0, 1.0, 0.0)]
    [InlineData(0.0, 10.0, Boundaries.JustAboveOne, 10 * (1 - Boundaries.JustAboveOne))]
    [InlineData(0.0, 10.0, 1.5, -5.0)]
    [InlineData(0.0, 10.0, double.PositiveInfinity, double.NegativeInfinity)]
    [InlineData(3.0, 3.0, double.PositiveInfinity, 3.0)]
    [InlineData(3.0, 3.0, 1e16, 3.0)]
    [InlineData(double.MaxValue, 0.9 * double.MaxValue, -1.5, 0.9 * double.MaxValue + -1.5 * (double.MaxValue - 0.9 * double.MaxValue))]
    [InlineData(double.MaxValue, -double.MaxValue, 2.0, double.PositiveInfinity)]
    [InlineData(0.0, double.PositiveInfinity, double.PositiveInfinity, double.NegativeInfinity)]
    [InlineData(double.PositiveInfinity, 5.0, 0.5, double.PositiveInfinity)]
    [InlineData(double.PositiveInfinity, double.NegativeInfinity, 0.5, double.PositiveInfinity)]
    public void WeightedAverage_WeighsTheFirstValueByAlpha(double value1, double value2, double alpha, double expected)
    {
        UniformArithmeticCrossover.WeightedAverage(value1, value2, alpha).ShouldBe(expected);
    }

    // Forwarding rows for NaN and an infinite weight. The WeightedAverage table owns the classes.
    [Theory]
    [InlineData(double.NaN, 0.0, 10.0)]
    [InlineData(double.PositiveInfinity, -100.0, 100.0)]
    public void UniformArithmetic_ForwardsUnusualWeights(double alpha, double first, double second)
    {
        UniformArithmeticCrossover.Cross([0, 10], [10, 0], new SequenceRandomNumberGenerator(), alpha, [-100], [100], 1.0)
            .ShouldBe(new RealVector(first, second));
    }

    [Fact]
    public void UniformArithmetic_BroadcastsScalarParents()
    {
        UniformArithmeticCrossover.Cross([0], [10, 20], new SequenceRandomNumberGenerator(), 0.5, [-100], [100], 1.0)
            .ShouldBe(new RealVector(5, 10));
    }

    [Fact]
    public void UniformArithmetic_ExtrapolatesExtremeValuesWithoutNaN()
    {
        UniformArithmeticCrossover.Cross([1e308], [1e308], new SequenceRandomNumberGenerator(), 3, [0], [double.MaxValue], 1.0)
            .ShouldBe(new RealVector(1e308));
        UniformArithmeticCrossover.Cross([1e308], [1e308], new SequenceRandomNumberGenerator(), 2, [-double.MaxValue], [double.MaxValue], 1.0)
            .ShouldBe(new RealVector(1e308));
        UniformArithmeticCrossover.Cross([double.MaxValue], [-double.MaxValue], new SequenceRandomNumberGenerator(), 3, [-double.MaxValue], [double.MaxValue], 1.0)
            .ShouldBe(new RealVector(double.MaxValue));
    }

    [Fact]
    public void SimulatedBinary_CombinesAnOverflowingSpreadInOneRounding()
    {
        // u = 0.8 with contiguity 0 gives a spread factor of 2.5; the lower offspring is 0.5 * Max - 2.5 * 0.5 * Max.
        var child = SimulatedBinaryCrossover.Cross(new SequenceRandomNumberGenerator(0.8, 0.25), [0], [double.MaxValue], 0)[0];

        (child / (-0.75 * double.MaxValue)).ShouldBe(1.0, 1e-12);
    }

    [Fact]
    public void SimulatedBinary_ReproducesSubnormalParentsForASpreadFactorOfOne()
    {
        SimulatedBinaryCrossover.Cross(new SequenceRandomNumberGenerator(0.5, 0.25), [double.Epsilon], [2 * double.Epsilon], 2)
            .ShouldBe(new RealVector(double.Epsilon));
        SimulatedBinaryCrossover.Cross(new SequenceRandomNumberGenerator(0.5, 0.75), [double.Epsilon], [2 * double.Epsilon], 2)
            .ShouldBe(new RealVector(2 * double.Epsilon));
    }

    // At contiguity -1 a draw above 0.5 gives infinite spread. Equal parents still have zero distance.
    [Theory]
    [InlineData(double.Epsilon)]
    [InlineData(double.MaxValue)]
    [InlineData(-double.MaxValue)]
    public void SimulatedBinary_KeepsEqualParentsEvenAtInfiniteSpread(double value)
    {
        SimulatedBinaryCrossover.Cross(new SequenceRandomNumberGenerator(0.75, 0.5), [value], [value], -1)
            .ShouldBe(new RealVector(value));
    }

    [Fact]
    public void SimulatedBinary_MatchesReferenceExample()
    {
        var child = SimulatedBinaryCrossover.Cross(new SequenceRandomNumberGenerator(0.3, 0.9, 0.7, 0.2, 0.8, 0.1, 0.2, 0.3, 0.4, 0.8, 0.7), first, second, 0.3);
        double[] expected = [0.644880972204315, 0.0488239539275703, 0.3, 0.5, 0.1];
        for (var i = 0; i < expected.Length; i++)
            child[i].ShouldBe(expected[i], 1e-12);
        first.ShouldBe(new RealVector(0.2, 0.2, 0.3, 0.5, 0.1));
        second.ShouldBe(new RealVector(0.4, 0.1, 0.3, 0.2, 0.8));
    }

    [Theory]
    [InlineData(0.0, 0.0, 1.0)]
    [InlineData(0.5, 0.0, 0.0)]
    [InlineData(0.5, 0.9, 2.0)]
    [InlineData(0.875, 0.0, -1.0)]
    [InlineData(0.875, 0.9, 3.0)]
    public void SimulatedBinary_ContractsExpandsAndIsSymmetricWhenCrossing(double spread, double side, double expected)
    {
        var forward = SimulatedBinaryCrossover.Cross(new SequenceRandomNumberGenerator(spread, side), [0], [2], 1);
        var reverse = SimulatedBinaryCrossover.Cross(new SequenceRandomNumberGenerator(spread, side), [2], [0], 1);
        forward[0].ShouldBe(expected, 1e-12);
        reverse.ShouldBe(forward);
    }

    [Fact]
    public void SimulatedBinary_SkippedPositionsRetainFirstParent()
    {
        SimulatedBinaryCrossover.Cross(new SequenceRandomNumberGenerator(0.5, 0.99), [1, 2], [3, 4], 2)
            .ShouldBe(new RealVector(1, 2));
    }

    [Fact]
    public void SinglePoint_MatchesReferenceAndClampsInheritedValues()
    {
        SinglePointCrossover.Cross([0.2, 0.2, 0.3, 0.5, 0.1], [0.4, 0.1, 0.3, 0.2, 0.8], new SequenceRandomNumberGenerator(0.5), [0], [1])
            .ShouldBe(new RealVector(0.2, 0.2, 0.3, 0.2, 0.8));
        SinglePointCrossover.Cross([-3, 2], [3, 4], new SequenceRandomNumberGenerator(), [-1], [1], 1)
            .ShouldBe(new RealVector(-1, 1));
        SinglePointCrossover.Cross([-3, 2], [3, 4], new SequenceRandomNumberGenerator(), [double.NegativeInfinity], [double.PositiveInfinity], 1)
            .ShouldBe(new RealVector(-3, 4));
    }

    [Fact]
    public void SinglePoint_ValidatesAllInputsBeforeRandomness()
    {
        var random = new SequenceRandomNumberGenerator();
        Should.Throw<ArgumentException>(() => SinglePointCrossover.Cross([0, 1], [0, 1], random, [-1, -1, -1], [1]));
        Should.Throw<ArgumentException>(() => SinglePointCrossover.Cross([0, 1], [0, 1], random, [-1, 2], [1, 1]));
        Should.Throw<ArgumentException>(() => SinglePointCrossover.Cross([0, 1], [0, 1], random, [-1], [1], -1));
        Should.Throw<ArgumentException>(() => SinglePointCrossover.Cross([0, 1], [0, 1], random, [-1], [1], 3));
        SinglePointCrossover.Cross([0.3], [0.9], random, [-1], [1]).ShouldBe(new RealVector(0.3));
    }

    private static ICrossoverExecutor<RealVector> Resolve(IOperator<Crossover, RealVector> configuration)
    {
        var problem = FuncProblem.Create((RealVector candidate) => candidate.Sum(), space, SingleObjective.Minimize);
        return ResolutionScope.Create().For<RealVector, BoundedRealVectorSearchSpace, IProblem<RealVector, BoundedRealVectorSearchSpace>>(problem)
            .Resolve(configuration);
    }

    private static void AssertNear(RealVector actual, RealVector expected)
    {
        actual.Count.ShouldBe(expected.Count);
        for (var i = 0; i < actual.Count; i++)
            actual[i].ShouldBe(expected[i], 1e-12);
    }
}
