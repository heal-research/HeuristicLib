using HEAL.HeuristicLib.Encodings.IntegerVectors;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Operators.IntegerVectors;

public class IntegerOperatorMigrationTests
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
    public void UniformMutation_UsesCoordinateBoundsAndPreservesParent()
    {
        IntegerVector parent = [1, 12, 23];
        var result = UniformOnePositionMutator.Mutate(parent, new SequenceRandomNumberGenerator(0.5, 0.5), [0, 10, 20], [9, 19, 29]);
        result.ShouldBe(new IntegerVector(1, 15, 23));
        parent.ShouldBe(new IntegerVector(1, 12, 23));
    }

    [Fact]
    public void UniformMutation_BroadcastsScalarBounds()
    {
        var result = UniformOnePositionMutator.Mutate([1, 2, 3], new SequenceRandomNumberGenerator(0, 0.99), [0], [9]);
        result.ShouldBe(new IntegerVector(9, 2, 3));
    }
}
