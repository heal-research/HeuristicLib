using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Operators.RealVectors;

public class ExistingRealOperatorVerificationTests
{
    [Fact]
    public void SimulatedBinary_MatchesReferenceExample()
    {
        RealVector first = [0.2, 0.2, 0.3, 0.5, 0.1];
        RealVector second = [0.4, 0.1, 0.3, 0.2, 0.8];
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

    [Fact]
    public void BoundedSbx_RespectsFixedAndCoordinateBoundsAcrossSeeds()
    {
        var space = new BoundedRealVectorSearchSpace(3, [-1, 10, 7], [1, 20, 7]);
        RealVector first = [-1, 20, 7];
        RealVector second = [1, 10, 7];
        for (var seed = 0; seed < 100; seed++)
        {
            var (left, right) = Sbx.CrossSbx(first, second, space, 15, 1, 0.5, RandomNumberGenerator.Create(seed));
            space.Contains(left).ShouldBeTrue();
            space.Contains(right).ShouldBeTrue();
            left[2].ShouldBe(7);
            right[2].ShouldBe(7);
        }
        first.ShouldBe(new RealVector(-1, 20, 7));
        second.ShouldBe(new RealVector(1, 10, 7));
    }
}
