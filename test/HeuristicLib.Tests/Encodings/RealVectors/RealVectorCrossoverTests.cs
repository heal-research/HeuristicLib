using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.SearchSpaces;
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
    public void BlendAlpha_IsParentSymmetricAndKeepsFixedCoordinatesFixed()
    {
        RealVector left = [-1, 2, 7];
        RealVector right = [1, 4, 7];
        var domain = new BoundedRealVectorSearchSpace(3, new RealVector(-1, 2, 7), new RealVector(1, 4, 7));
        for (var seed = 0; seed < 100; seed++)
        {
            var result = BlendAlphaCrossover.Cross(left, right, RandomNumberGenerator.Create(seed), domain);
            result.ShouldBe(BlendAlphaCrossover.Cross(right, left, RandomNumberGenerator.Create(seed), domain));
            domain.Contains(result).ShouldBeTrue();
            result[2].ShouldBe(7);
        }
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
    public void ExpandedIntervals_AreValidatedBeforeDrawingForAnyCoordinate()
    {
        var random = new SequenceRandomNumberGenerator();
        RealVector lower = [-double.MaxValue];
        RealVector upper = [double.MaxValue];
        Should.Throw<ArgumentException>(() => BlendAlphaCrossover.Cross([0, -double.MaxValue], [1, double.MaxValue], random, lower, upper));
        Should.Throw<ArgumentException>(() => BlendAlphaBetaCrossover.Cross([0, -double.MaxValue], [1, double.MaxValue], random, lower, upper));
        Should.Throw<ArgumentException>(() => HeuristicCrossover.Cross([0, -double.MaxValue], [1, double.MaxValue], random, lower, upper));
    }

    [Fact]
    public void InvalidStaticInputs_FailBeforeRandomness()
    {
        var random = new SequenceRandomNumberGenerator();
        Should.Throw<ArgumentOutOfRangeException>(() => BlendAlphaBetaCrossover.Cross([0], [1], random, [-1], [1], 0, -1));
        UniformArithmeticCrossover.Cross([0], [1], random, 0.5, [-1], [1], -1).ShouldBe(new RealVector(0));
        UniformArithmeticCrossover.Cross([0], [1], random, 0.5, [-1], [1], 1.5).ShouldBe(new RealVector(0.5));
    }

    [Fact]
    public void EmptyParents_DoNotDrawRandomness()
    {
        var random = new SequenceRandomNumberGenerator();
        DiscreteCrossover.Cross([[], []], random).Count.ShouldBe(0);
        LocalCrossover.Cross([], [], random).Count.ShouldBe(0);
        BlendAlphaCrossover.Cross([], [], random, [-1], [1]).Count.ShouldBe(0);
        BlendAlphaBetaCrossover.Cross([], [], random, [-1], [1]).Count.ShouldBe(0);
        HeuristicCrossover.Cross([], [], random, [-1], [1]).Count.ShouldBe(0);
        RandomConvexCrossover.Cross([], [], random).Count.ShouldBe(0);
        UniformArithmeticCrossover.Cross([], [], random, 0.5, [-1], [1], 1).Count.ShouldBe(0);
    }

    [Fact]
    public void Configurations_ValidateDuringResolutionAndAfterWith()
    {
        Should.Throw<InvalidOperationException>(() => CreateScope().Resolve(new BlendAlphaCrossover { Alpha = -1 }));
        Should.Throw<InvalidOperationException>(() => CreateScope().Resolve(new BlendAlphaBetaCrossover { Beta = double.NaN }));
        var original = new UniformArithmeticCrossover();
        CreateScope().Resolve(original with { Positions = 1.5 }).ShouldNotBeNull();
        CreateScope().Resolve(original).ShouldNotBeNull();
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void BlendConfigurations_RejectEveryInvalidNumericParameter(double value)
    {
        Should.Throw<InvalidOperationException>(() => CreateScope().Resolve(new BlendAlphaCrossover { Alpha = value }));
        Should.Throw<InvalidOperationException>(() => CreateScope().Resolve(new BlendAlphaBetaCrossover { Alpha = value }));
        Should.Throw<InvalidOperationException>(() => CreateScope().Resolve(new BlendAlphaBetaCrossover { Beta = value }));
    }

    [Fact]
    public void Crossovers_StayWithinBoundsAcrossSeeds()
    {
        var coordinateSpace = new BoundedRealVectorSearchSpace(3, [-10, 0, 20], [-5, 8, 20]);
        RealVector lower = [-10, 8, 20];
        RealVector upper = [-5, 0, 20];
        for (var seed = 0; seed < 50; seed++)
        {
            var random = RandomNumberGenerator.Create(seed);
            space.Contains(BlendAlphaCrossover.Cross(first, second, random, space, 10)).ShouldBeTrue();
            space.Contains(BlendAlphaBetaCrossover.Cross(first, second, random, space, 10, 20)).ShouldBeTrue();
            space.Contains(HeuristicCrossover.Cross(first, second, random, space)).ShouldBeTrue();
            space.Contains(RandomConvexCrossover.Cross(first, second, random)).ShouldBeTrue();
            space.Contains(UniformArithmeticCrossover.Cross(first, second, random, space, alpha: -5, positions: 0.5)).ShouldBeTrue();
            coordinateSpace.Contains(DiscreteCrossover.Cross([lower, upper], random)).ShouldBeTrue();
            coordinateSpace.Contains(LocalCrossover.Cross(lower, upper, random)).ShouldBeTrue();
        }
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
        UniformArithmeticCrossover.Cross([0, 10], [10, 0], new SequenceRandomNumberGenerator(), 0.5, [-100], [100], 0.0)
            .ShouldBe(new RealVector(0, 10));
        UniformArithmeticCrossover.Cross([0, 10], [10, 0], new SequenceRandomNumberGenerator(0.5), 0.5, [-100], [100], 1)
            .ShouldBe(new RealVector(0, 5));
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

    [Theory]
    [InlineData(double.Epsilon)]
    [InlineData(double.MaxValue)]
    [InlineData(-double.MaxValue)]
    public void SimulatedBinary_KeepsEqualParentsAtTheExtremesOfTheRange(double value)
    {
        for (var seed = 0; seed < 16; seed++)
            SimulatedBinaryCrossover.Cross(RandomNumberGenerator.Create(seed), [value], [value], 2).ShouldBe(new RealVector(value));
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
    public void SimulatedBinary_HandlesEmptyAndLargeEqualParents()
    {
        SimulatedBinaryCrossover.Cross(new SequenceRandomNumberGenerator(), [], [], 2).ShouldBeEmpty();
        SimulatedBinaryCrossover.Cross(new SequenceRandomNumberGenerator(0.5, 0), [double.MaxValue], [double.MaxValue], 2)[0]
            .ShouldBe(double.MaxValue);
    }

    [Fact]
    public void BoundedSimulatedBinary_RespectsFixedAndCoordinateBoundsAcrossSeeds()
    {
        var coordinateSpace = new BoundedRealVectorSearchSpace(3, [-1, 10, 7], [1, 20, 7]);
        RealVector lower = [-1, 20, 7];
        RealVector upper = [1, 10, 7];
        for (var seed = 0; seed < 100; seed++)
        {
            var (left, right) = Sbx.CrossSbx(lower, upper, coordinateSpace, 15, 1, 0.5, RandomNumberGenerator.Create(seed));
            coordinateSpace.Contains(left).ShouldBeTrue();
            coordinateSpace.Contains(right).ShouldBeTrue();
            left[2].ShouldBe(7);
            right[2].ShouldBe(7);
        }

        lower.ShouldBe(new RealVector(-1, 20, 7));
        upper.ShouldBe(new RealVector(1, 10, 7));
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
        SinglePointCrossover.Cross([], [], random, [-1], [1]).ShouldBeEmpty();
        SinglePointCrossover.Cross([0.3], [0.9], random, [-1], [1]).ShouldBe(new RealVector(0.3));
    }

    private static ResolutionScope<RealVector, BoundedRealVectorSearchSpace, IProblem<RealVector, BoundedRealVectorSearchSpace>> CreateScope()
    {
        var problem = FuncProblem.Create((RealVector candidate) => candidate.Sum(), space, SingleObjective.Minimize);
        return ResolutionScope.Create().For<RealVector, BoundedRealVectorSearchSpace, IProblem<RealVector, BoundedRealVectorSearchSpace>>(problem);
    }

    private static void AssertNear(RealVector actual, RealVector expected)
    {
        actual.Count.ShouldBe(expected.Count);
        for (var i = 0; i < actual.Count; i++)
            actual[i].ShouldBe(expected[i], 1e-12);
    }
}
