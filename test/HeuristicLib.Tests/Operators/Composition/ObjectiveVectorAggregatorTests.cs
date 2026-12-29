namespace HEAL.HeuristicLib.Tests.Composition.Operators;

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

    // Sums 3, 2, 4 and 5 under equal weights. Each objective's best value alone would form (0, 0), which no repetition
    // produced. Of the two middle vectors of four, the median takes the worse one.
    [Fact]
    public void RankedAggregators_TakeAVectorARepetitionProduced()
    {
        var directions = MultiObjective.WeightedSum([ObjectiveDirection.Minimize, ObjectiveDirection.Minimize], weights: null);
        ObjectiveVector[] objectiveVectors = [new(0.0, 3.0), new(2.0, 0.0), new(1.0, 3.0), new(4.0, 1.0)];

        ObjectiveVectorAggregation.Best.Aggregate(objectiveVectors, directions).ShouldBe(new ObjectiveVector(2.0, 0.0));
        ObjectiveVectorAggregation.Median.Aggregate(objectiveVectors, directions).ShouldBe(new ObjectiveVector(1.0, 3.0));
        ObjectiveVectorAggregation.Worst.Aggregate(objectiveVectors, directions).ShouldBe(new ObjectiveVector(4.0, 1.0));
    }

    [Fact]
    public void RankedAggregators_RequireATotalOrder()
    {
        var directions = MultiObjective.Minimize(2);
        ObjectiveVector[] objectiveVectors = [new(0.0, 1.0), new(1.0, 0.0)];

        IObjectiveVectorAggregator[] ranked = [ObjectiveVectorAggregation.Median, ObjectiveVectorAggregation.Best, ObjectiveVectorAggregation.Worst];
        ranked.ShouldAllBe(aggregator => aggregator.RequiresTotalOrder);
        foreach (var aggregator in ranked)
            Should.Throw<InvalidOperationException>(() => aggregator.Aggregate(objectiveVectors, directions));
    }

    // The mean estimates the expected outcome, which no single repetition has to produce.
    [Fact]
    public void Mean_ServesAnObjectiveWithoutATotalOrder()
    {
        ObjectiveVectorAggregation.Mean.RequiresTotalOrder.ShouldBeFalse();
        ObjectiveVectorAggregation.Mean.Aggregate([new(0.0, 1.0), new(1.0, 0.0)], MultiObjective.Minimize(2)).ShouldBe(new ObjectiveVector(0.5, 0.5));
    }

    [Fact]
    public void Median_PreservesInputOrderAmongTiedVectors()
    {
        var directions = MultiObjective.WeightedSum([ObjectiveDirection.Minimize, ObjectiveDirection.Minimize], weights: null);
        // Sums are 3, 3, 3, 3; stable ordering keeps index 2 as the upper middle element.
        ObjectiveVector[] objectiveVectors = [new(0.0, 3.0), new(1.0, 2.0), new(2.0, 1.0), new(3.0, 0.0)];

        ObjectiveVectorAggregation.Median.Aggregate(objectiveVectors, directions).ShouldBe(new ObjectiveVector(2.0, 1.0));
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
