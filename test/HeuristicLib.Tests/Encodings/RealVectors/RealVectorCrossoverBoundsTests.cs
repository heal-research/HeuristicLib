using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Tests.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Operators.RealVectors;

// Every child value lies beyond its bound, so the child equals the bounds: the upper ones at the first two positions and
// the lower ones at the others. All bounds differ, so reading another coordinate's bound changes the child.
public class RealVectorCrossoverBoundsTests
{
    private static readonly BoundedRealVectorSearchSpace SearchSpace = new(4, [-1, 0, -2.5, -3.5], [7.5, 8.5, 9, 9.5]);
    private static readonly RealVector ClampedChild = [7.5, 8.5, -2.5, -3.5];

    // The blends extend the interval of the parents by ten times their distance, and each position takes one draw.
    [Fact]
    public void BlendCrossovers_ClampEachPositionToItsOwnBounds()
    {
        double[] draws = [Boundaries.JustBelowOne, Boundaries.JustBelowOne, 0, 0];

        new BlendAlphaCrossover { Alpha = 10 }.CrossParents(ExtrapolatedParents, new SequenceRandomNumberGenerator(draws), SearchSpace)
            .ShouldBe(ClampedChild);
        new BlendAlphaBetaCrossover { Alpha = 10, Beta = 10 }.CrossParents(ExtrapolatedParents, new SequenceRandomNumberGenerator(draws), SearchSpace)
            .ShouldBe(ClampedChild);
    }

    // With the factor 0.8 the values are 9 and -4.
    [Fact]
    public void HeuristicCrossover_ClampsEachPositionToItsOwnBounds()
    {
        new HeuristicCrossover().CrossParents(ExtrapolatedParents, new SequenceRandomNumberGenerator(0.8), SearchSpace)
            .ShouldBe(ClampedChild);
    }

    // With the weight 2 the values are 10 and -5.
    [Fact]
    public void UniformArithmeticCrossover_ClampsEachPositionToItsOwnBounds()
    {
        new UniformArithmeticCrossover { Alpha = 2 }.CrossParents(ExtrapolatedParents, new SequenceRandomNumberGenerator(), SearchSpace)
            .ShouldBe(ClampedChild);
    }

    // The cut after the second position takes values of both parents, which lie outside the bounds.
    [Fact]
    public void SinglePointCrossover_ClampsEachPositionToItsOwnBounds()
    {
        SinglePointCrossover.Cross([10, 11, 0, 0], [0, 0, -10, -11], new SequenceRandomNumberGenerator(), SearchSpace.Minimum, SearchSpace.Maximum, 2)
            .ShouldBe(ClampedChild);
    }

    private static Parents<RealVector> ExtrapolatedParents => Parents.From(new RealVector(5, 5, 0, 0), new RealVector(0, 0, 5, 5));
}
