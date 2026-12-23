namespace HEAL.HeuristicLib.Tests.Core.Objectives;

public class ObjectiveDirectionsTests
{
    [Fact]
    public void Constructor_SnapshotsDirections()
    {
        var directions = new List<ObjectiveDirection> { ObjectiveDirection.Minimize };
        var objectives = new ObjectiveDirections(directions, totalOrderComparer: null);

        directions[0] = ObjectiveDirection.Maximize;

        objectives.Directions.ShouldBe([ObjectiveDirection.Minimize]);
    }

    [Fact]
    public void HasTotalOrder_IsFalseOnlyWithoutATotalOrderComparer()
    {
        SingleObjective.Minimize.HasTotalOrder.ShouldBeTrue();
        MultiObjective.WeightedSum([ObjectiveDirection.Minimize, ObjectiveDirection.Maximize], null).HasTotalOrder.ShouldBeTrue();
        MultiObjective.Minimize(2).HasTotalOrder.ShouldBeFalse();
        MultiObjective.Minimize(2).TotalOrderComparer.ShouldBeNull();
    }

    [Fact]
    public void GetRequiredTotalOrder_ReturnsTheTotalOrderComparerAndThrowsWithoutOne()
    {
        SingleObjective.Minimize.GetRequiredTotalOrder().ShouldBeSameAs(SingleObjective.Minimize.TotalOrderComparer);
        Should.Throw<InvalidOperationException>(() => MultiObjective.Minimize(2).GetRequiredTotalOrder());
    }

    [Fact]
    public void ObjectiveValue_UnknownDirection_ThrowsInvalidOperationException()
    {
        var direction = (ObjectiveDirection)int.MaxValue;
        var value = new ObjectiveValue(1.0);

        Should.Throw<InvalidOperationException>(() => value.CompareTo(value, direction));
        Should.Throw<InvalidOperationException>(() => ObjectiveValue.BestValue(direction));
        Should.Throw<InvalidOperationException>(() => ObjectiveValue.WorstValue(direction));
    }

    [Fact]
    public void ObjectiveVector_UnknownDirection_ThrowsInvalidOperationException()
    {
        var direction = (ObjectiveDirection)int.MaxValue;
        var objective = new ObjectiveDirections([direction], totalOrderComparer: null);

        Should.Throw<InvalidOperationException>(() =>
            new ObjectiveVector(1.0).CompareTo(new ObjectiveVector(2.0), objective));
    }

    [Fact]
    public void ObjectiveVectorSequenceExtensions_UseTotalOrderComparer()
    {
        var objective = new ObjectiveDirections(
            [ObjectiveDirection.Minimize],
            new LexicographicComparer([ObjectiveDirection.Minimize]));
        ObjectiveVector[] values = [new(4.0), new(1.0), new(3.0), new(2.0)];

        values.Best(objective).ShouldBe(new ObjectiveVector(1.0));
        values.Worst(objective).ShouldBe(new ObjectiveVector(4.0));
        values.Median(objective).ShouldBe(new ObjectiveVector(3.0));
        values.Mean().ShouldBe(new ObjectiveVector(2.5));
    }

    [Fact]
    public void Mean_StaysRepresentableWhenACoordinateSumOverflows()
    {
        // Coordinates: identical maxima, a mixed-sign sequence whose prefix overflows (exact mean MaxValue / 3),
        // ordinary values and a genuine infinity.
        ObjectiveVector[] values =
        [
            new(double.MaxValue, double.MaxValue, 1.0, double.PositiveInfinity),
            new(double.MaxValue, double.MaxValue, 2.0, 1.0),
            new(double.MaxValue, double.MinValue, 6.0, 1.0)
        ];

        values.Mean().ShouldBe(new ObjectiveVector(double.MaxValue, double.MaxValue / 3, 3.0, double.PositiveInfinity));
    }

    [Fact]
    public void ObjectiveVectorSequenceExtensions_EmptySequence_Throw()
    {
        var objective = new ObjectiveDirections(
            [ObjectiveDirection.Minimize],
            new LexicographicComparer([ObjectiveDirection.Minimize]));
        var values = Array.Empty<ObjectiveVector>();

        Should.Throw<InvalidOperationException>(() => values.Best(objective));
        Should.Throw<InvalidOperationException>(() => values.Worst(objective));
        Should.Throw<InvalidOperationException>(() => values.Median(objective));
        Should.Throw<InvalidOperationException>(() => values.Mean());
    }
}
