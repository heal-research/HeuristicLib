using HEAL.HeuristicLib.Encodings.IntegerVectors;
using HEAL.HeuristicLib.Tests.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Operators.IntegerVectors;

// Every child value lies beyond its bound, so the child equals the bounds: the upper ones at the first two positions and
// the lower ones at the others. All bounds differ, so reading another coordinate's bound changes the child.
public class IntegerVectorCrossoverBoundsTests
{
    private static readonly IntegerVectorSearchSpace SearchSpace = new(4, [-1, 0, -2, -3], [7, 8, 9, 10]);
    private static readonly IntegerVector ClampedChild = [7, 8, -2, -3];

    // The blends extend the interval of the parents by ten times their distance, and each position takes one draw.
    [Fact]
    public void RoundedBlendCrossovers_ClampEachPositionToItsOwnBounds()
    {
        double[] draws = [Boundaries.JustBelowOne, Boundaries.JustBelowOne, 0, 0];

        new RoundedBlendAlphaCrossover { Alpha = 10 }.CrossParents(ExtrapolatedParents, new SequenceRandomNumberGenerator(draws), SearchSpace)
            .ShouldBe(ClampedChild);
        new RoundedBlendAlphaBetaCrossover { Alpha = 10, Beta = 10 }.CrossParents(ExtrapolatedParents, new SequenceRandomNumberGenerator(draws), SearchSpace)
            .ShouldBe(ClampedChild);
    }

    // With the factor 0.8 the values are 9 and -4.
    [Fact]
    public void RoundedHeuristicCrossover_ClampsEachPositionToItsOwnBounds()
    {
        new RoundedHeuristicCrossover().CrossParents(ExtrapolatedParents, new SequenceRandomNumberGenerator(0.8), SearchSpace)
            .ShouldBe(ClampedChild);
    }

    // With the weight 2 the values are 10 and -5.
    [Fact]
    public void RoundedUniformArithmeticCrossover_ClampsEachPositionToItsOwnBounds()
    {
        new RoundedUniformArithmeticCrossover { Alpha = 2 }.CrossParents(ExtrapolatedParents, new SequenceRandomNumberGenerator(), SearchSpace)
            .ShouldBe(ClampedChild);
    }

    // The average never leaves the interval of the parents, so parents outside the bounds reach the clamp.
    [Fact]
    public void RoundedLocalCrossover_ClampsEachPositionToItsOwnBounds()
    {
        var parents = Parents.From(new IntegerVector(12, 12, -12, -12), new IntegerVector(14, 14, -14, -14));

        new RoundedLocalCrossover().CrossParents(parents, new SequenceRandomNumberGenerator(0.5, 0.5, 0.5, 0.5), SearchSpace)
            .ShouldBe(ClampedChild);
    }

    private static Parents<IntegerVector> ExtrapolatedParents => Parents.From(new IntegerVector(5, 5, 0, 0), new IntegerVector(0, 0, 5, 5));
}
