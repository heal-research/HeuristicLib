namespace HEAL.HeuristicLib.Tests.Optimization;

public class CrowdingDistanceTests
{
    // Up to two points are all extremes. With three distinct points the middle spans the full range.
    [Theory]
    [InlineData(new double[0], new double[0])]
    [InlineData(new[] { 5.0 }, new[] { double.PositiveInfinity })]
    [InlineData(new[] { 0.0, 5.0 }, new[] { double.PositiveInfinity, double.PositiveInfinity })]
    [InlineData(new[] { 5.0, 0.0, 10.0 }, new[] { 1.0, double.PositiveInfinity, double.PositiveInfinity })]
    [InlineData(new[] { 5.0, 5.0, 5.0 }, new[] { 0.0, 0.0, 0.0 })]
    public void SingleObjective_NormalizesInteriorDistancesInInputOrder(double[] values, double[] expected)
    {
        var population = values.Select(value => OV(value)).ToArray();

        CrowdingDistance.CalculateCrowdingDistances(population).ShouldBe(expected);
    }

    [Fact]
    public void MultiObjective_ExtremeInAnyObjective_IsInfinity()
    {
        // p0 is min in obj0
        // p2 is max in obj0
        // p1 is min in obj1  -> should become infinity even though it's interior in obj0
        var pop = new[] {
      OV(0.0, 5.0), // extreme in obj0
      OV(5.0, 0.0), // extreme in obj1 (min)
      OV(10.0, 10.0) // extreme in obj0 and obj1 (max)
    };

        var d = CrowdingDistance.CalculateCrowdingDistances(pop);

        double.IsPositiveInfinity(d[0]).ShouldBeTrue();
        double.IsPositiveInfinity(d[1]).ShouldBeTrue(); // key check
        double.IsPositiveInfinity(d[2]).ShouldBeTrue();
    }

    [Fact]
    public void TiedExtremes_LeaveOneBoundaryPointPerEnd()
    {
        var population = new[] { OV(0), OV(0), OV(5), OV(10), OV(10) };

        var distances = CrowdingDistance.CalculateCrowdingDistances(population);

        // Equal points can exchange places during sorting.
        distances[..2].Order().ShouldBe([0.5, double.PositiveInfinity]);
        distances[2].ShouldBe(1.0);
        distances[3..].Order().ShouldBe([0.5, double.PositiveInfinity]);
    }

    private static ObjectiveVector OV(params double[] values) => new(values);

    [Fact]
    public void Replace_WhenFrontMustBeTruncated_KeepsBothCrowdingExtremes()
    {
        // Need to select 3 individuals in total
        var previous = new[] {
      Sol<int>(11, 12), // dominated by all (put junk here)
      Sol<int>(34, 23), Sol<int>(14, 11)
    };

        // A trade-off front of 4 mutually non-dominated points (for minimization):
        // extremes: (0,10) and (10,0) should get ∞ crowding distance
        var offspring = new[] {
      Sol<int>(0.0, 10.0), // extreme
      Sol<int>(3.0, 7.0), // internal
      Sol<int>(7.0, 3.0), // internal
      Sol<int>(10.0, 0.0) // extreme
    };

        var replacer = new ParetoCrowdingReplacer<int>(true);
        var objective = MultiObjective.Create(false, false);

        var result = replacer.Replace(previous, offspring, objective, previous.Length, null!).ToList();

        result.Count.ShouldBe(3);

        // Both extremes must be present in the selected set
        result.ShouldContain(offspring[0]);
        result.ShouldContain(offspring[^1]);
    }

    [Fact]
    public void NaNObjectiveValue_DoesNotBecomeABoundaryPoint()
    {
        var pop = new[] { OV(double.NaN, 1.0), OV(1.0, 1.0), OV(2.0, 1.0), OV(3.0, 1.0) };

        var d = CrowdingDistance.CalculateCrowdingDistances(pop);

        d[0].ShouldBe(0.0);
        d[1].ShouldBe(double.PositiveInfinity);
        d[3].ShouldBe(double.PositiveInfinity);
    }

    [Fact]
    public void NaNObjectiveValue_LeavesTheOtherDistancesIntact()
    {
        var pop = new[] { OV(double.NaN, 1.0), OV(1.0, 1.0), OV(2.0, 1.0), OV(3.0, 1.0) };

        var d = CrowdingDistance.CalculateCrowdingDistances(pop);

        d[2].ShouldBe(1.0, tolerance: 1e-12);
    }

    [Fact]
    public void InfiniteRange_ContributesNoDistance()
    {
        var pop = new[] { OV(double.NegativeInfinity, 1.0), OV(1.0, 1.0), OV(2.0, 1.0), OV(double.PositiveInfinity, 1.0) };

        var d = CrowdingDistance.CalculateCrowdingDistances(pop);

        d.ShouldAllBe(value => !double.IsNaN(value));
    }

    // ---------------- helpers ----------------

    private static EvaluatedCandidate<T> Sol<T>(params double[] objs) => new(default!, new ObjectiveVector(objs));
}
