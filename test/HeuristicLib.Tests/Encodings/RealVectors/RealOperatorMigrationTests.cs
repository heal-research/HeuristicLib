using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.SearchSpaces;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Operators.RealVectors;

public class RealOperatorMigrationTests
{
    [Fact]
    public void DiscreteCrossover_SelectsAmongAllParents()
    {
        RealVector first = [1, 2, 3];
        RealVector second = [4, 5, 6];
        RealVector third = [7, 8, 9];
        var result = DiscreteCrossover.Cross([first, second, third], new SequenceRandomNumberGenerator(0, 0.5, 0.9));
        result.ShouldBe(new RealVector(1, 5, 9));
        first.ShouldBe(new RealVector(1, 2, 3));
        second.ShouldBe(new RealVector(4, 5, 6));
        third.ShouldBe(new RealVector(7, 8, 9));
    }

    [Fact]
    public void DiscreteCrossover_RejectsInvalidParentsBeforeDrawingRandomness()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => DiscreteCrossover.Cross([], new SequenceRandomNumberGenerator()));
        Should.Throw<ArgumentOutOfRangeException>(() => DiscreteCrossover.Cross([[1]], new SequenceRandomNumberGenerator()));
    }

    [Fact]
    public void Crossovers_AcceptEmptyParentsWithoutDrawingRandomness()
    {
        DiscreteCrossover.Cross([[], []], new SequenceRandomNumberGenerator()).Count.ShouldBe(0);
        LocalCrossover.Cross([], [], new SequenceRandomNumberGenerator()).Count.ShouldBe(0);
    }

    [Fact]
    public void LocalCrossover_UsesAnIndependentWeightAtEachPosition()
    {
        RealVector first = [0, 4, 8];
        RealVector second = [8, 0, 4];
        var result = LocalCrossover.Cross(first, second, new SequenceRandomNumberGenerator(0, 0.25, 0.5));
        result.ShouldBe(new RealVector(8, 1, 6));
        first.ShouldBe(new RealVector(0, 4, 8));
        second.ShouldBe(new RealVector(8, 0, 4));
    }

    [Fact]
    public void UniformMutation_UsesCoordinateBoundsAndPreservesParent()
    {
        RealVector parent = [1, 12, 23];
        var result = UniformOnePositionMutator.Mutate(parent, new SequenceRandomNumberGenerator(0.5, 0.25), [0, 10, 20], [8, 18, 28]);
        result.ShouldBe(new RealVector(1, 12, 23));
        var changed = UniformOnePositionMutator.Mutate(parent, new SequenceRandomNumberGenerator(0.5, 0.5), [0, 10, 20], [8, 18, 28]);
        changed.ShouldBe(new RealVector(1, 14, 23));
        parent.ShouldBe(new RealVector(1, 12, 23));
    }

    [Fact]
    public void UniformMutation_BroadcastsBoundsAndSupportsFixedCoordinates()
    {
        UniformOnePositionMutator.Mutate([1, 2], new SequenceRandomNumberGenerator(0, 0.75), [0], [8])
            .ShouldBe(new RealVector(6, 2));
        UniformOnePositionMutator.Mutate([2], new SequenceRandomNumberGenerator(0, 0.5), [2], [2])
            .ShouldBe(new RealVector(2));
        UniformOnePositionMutator.Mutate([], new SequenceRandomNumberGenerator(), [0], [1]).Count.ShouldBe(0);
    }

    [Fact]
    public void UniformMutation_RejectsInvalidInputsBeforeDrawingRandomness()
    {
        var random = new SequenceRandomNumberGenerator();
        Should.Throw<ArgumentException>(() => UniformOnePositionMutator.Mutate([0, 0], random, [0, 0, 0], [1]));
        Should.Throw<ArgumentException>(() => UniformOnePositionMutator.Mutate([0], random, [1], [0]));
        Should.Throw<ArgumentException>(() => UniformOnePositionMutator.Mutate([], random, [1], [0]));
        Should.Throw<ArgumentException>(() => UniformOnePositionMutator.Mutate([0], random, [0], [double.PositiveInfinity]));
    }

    [Fact]
    public void ConvexSampling_DoesNotOverflowForOppositeExtremeBounds()
    {
        var result = UniformOnePositionMutator.Mutate([0], new SequenceRandomNumberGenerator(0, 0.5), [-double.MaxValue], [double.MaxValue]);
        result[0].ShouldBe(0);
        LocalCrossover.Cross([-double.MaxValue], [double.MaxValue], new SequenceRandomNumberGenerator(0.5))[0].ShouldBe(0);
    }

    [Fact]
    public void Operators_PreserveCoordinateBoundsAcrossSeeds()
    {
        var space = new BoundedRealVectorSearchSpace(3, [-10, 0, 20], [-5, 8, 20]);
        RealVector first = [-10, 8, 20];
        RealVector second = [-5, 0, 20];
        for (var seed = 0; seed < 100; seed++)
        {
            var random = RandomNumberGenerator.Create(seed);
            space.Contains(DiscreteCrossover.Cross([first, second], random)).ShouldBeTrue();
            space.Contains(LocalCrossover.Cross(first, second, random)).ShouldBeTrue();
            space.Contains(UniformOnePositionMutator.Mutate(first, random, space)).ShouldBeTrue();
        }
    }

    [Fact]
    public void Contracts_RequireFiniteBoundsForConvexSampling()
    {
        var finite = new BoundedRealVectorSearchSpace(2, [-10, 0], [0, 10]);
        var infinite = new BoundedRealVectorSearchSpace(2, double.NegativeInfinity, double.PositiveInfinity);
        SearchSpaceCompatibility.IsCompatible(new LocalCrossover(), finite).ShouldBeTrue();
        SearchSpaceCompatibility.IsCompatible(new UniformOnePositionMutator(), finite).ShouldBeTrue();
        SearchSpaceCompatibility.IsCompatible(new LocalCrossover(), infinite).ShouldBeFalse();
        SearchSpaceCompatibility.IsCompatible(new UniformOnePositionMutator(), infinite).ShouldBeFalse();
        SearchSpaceCompatibility.IsCompatible(new DiscreteCrossover(), infinite).ShouldBeTrue();
    }
}
