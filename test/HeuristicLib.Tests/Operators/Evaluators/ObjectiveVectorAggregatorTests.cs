namespace HEAL.HeuristicLib.Tests.Operators.Evaluators;

public class ObjectiveVectorAggregatorTests
{
    private static readonly ObjectiveDirections Objective = new(
        [ObjectiveDirection.Minimize],
        Comparer<ObjectiveVector>.Create(static (left, right) => left[0].CompareTo(right[0])));

    [Fact]
    public void Mean_AggregatesEveryObjectiveComponent()
    {
        var objectiveVectors = new[]
        {
            new ObjectiveVector(1.0, 10.0),
            new ObjectiveVector(3.0, 20.0),
            new ObjectiveVector(5.0, 30.0)
        };

        ObjectiveVectorAggregation.Mean.Aggregate(objectiveVectors, Objective)
            .ShouldBe(new ObjectiveVector(3.0, 20.0));
    }

    [Fact]
    public void Mean_RejectsEmptyInput()
    {
        Should.Throw<InvalidOperationException>(() =>
            ObjectiveVectorAggregation.Mean.Aggregate([], Objective));
    }

    [Fact]
    public void DirectionAwareAggregators_UseTotalObjectiveOrder()
    {
        var objectiveVectors = new[]
        {
            new ObjectiveVector(3.0),
            new ObjectiveVector(1.0),
            new ObjectiveVector(2.0)
        };

        ObjectiveVectorAggregation.Median.Aggregate(objectiveVectors, Objective).ShouldBe(new ObjectiveVector(2.0));
        ObjectiveVectorAggregation.Best.Aggregate(objectiveVectors, Objective).ShouldBe(new ObjectiveVector(1.0));
        ObjectiveVectorAggregation.Worst.Aggregate(objectiveVectors, Objective).ShouldBe(new ObjectiveVector(3.0));
    }

    // Four values per objective, so the median shows which of the two middle ones is taken. NaN is the worst value.
    [Fact]
    public void WithoutATotalOrder_DirectionAwareAggregatorsCombineEachObjectiveSeparately()
    {
        var directions = MultiObjective.Create(ObjectiveDirection.Minimize, ObjectiveDirection.Maximize);
        ObjectiveVector[] objectiveVectors = [new(3.0, 20.0), new(1.0, 10.0), new(4.0, double.NaN), new(2.0, 30.0)];

        ObjectiveVectorAggregation.Median.Aggregate(objectiveVectors, directions).ShouldBe(new ObjectiveVector(3.0, 10.0));
        ObjectiveVectorAggregation.Best.Aggregate(objectiveVectors, directions).ShouldBe(new ObjectiveVector(1.0, 30.0));
        ObjectiveVectorAggregation.Worst.Aggregate(objectiveVectors, directions).ShouldBe(new ObjectiveVector(4.0, double.NaN));
    }

    [Fact]
    public void BuiltInAggregators_HaveStructuralValueEquality()
    {
        ObjectiveVectorAggregation.Mean.ShouldBe(new MeanObjectiveVectorAggregator());
        ObjectiveVectorAggregation.Median.ShouldBe(new MedianObjectiveVectorAggregator());
        ObjectiveVectorAggregation.Best.ShouldBe(new BestObjectiveVectorAggregator());
        ObjectiveVectorAggregation.Worst.ShouldBe(new WorstObjectiveVectorAggregator());
    }
}
