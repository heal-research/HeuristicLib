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
    public void MultiObjective_SumsNormalizedGapsAndKeepsExtremesOfEitherObjective()
    {
        // Only (5, 4) is interior on both axes. Its neighbors span 8/10 and 14/20.
        var population = new[] { OV(0, 14), OV(2, 0), OV(5, 4), OV(10, 20) };

        var distances = CrowdingDistance.CalculateCrowdingDistances(population);

        distances.ShouldBe([double.PositiveInfinity, double.PositiveInfinity, 1.5, double.PositiveInfinity]);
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
    public void NaNObjectiveValue_IsIgnoredWithoutAffectingFiniteDistances()
    {
        var pop = new[] { OV(double.NaN, 1.0), OV(1.0, 1.0), OV(2.0, 1.0), OV(3.0, 1.0) };

        var d = CrowdingDistance.CalculateCrowdingDistances(pop);

        d.ShouldBe([0.0, double.PositiveInfinity, 1.0, double.PositiveInfinity]);
    }

    [Fact]
    public void FiniteRangeWiderThanTheDoubleRange_NormalizesWideAndNarrowGaps()
    {
        // The range is twice MaxValue. The interior neighbors span a quarter and three eighths of it.
        var population = new[] { OV(double.MinValue), OV(double.MinValue / 2), OV(0.0), OV(double.MaxValue) };

        var distances = CrowdingDistance.CalculateCrowdingDistances(population);

        distances.ShouldBe([double.PositiveInfinity, 0.5, 0.75, double.PositiveInfinity]);
    }

    [Fact]
    public void Replace_WhenAFiniteFrontIsWiderThanTheDoubleRange_KeepsBothExtremes()
    {
        var offspring = new[]
        {
            EvaluatedCandidate.From("middle", new ObjectiveVector(0.0, 0.0)),
            EvaluatedCandidate.From("left", new ObjectiveVector(double.MinValue, double.MaxValue)),
            EvaluatedCandidate.From("right", new ObjectiveVector(double.MaxValue, double.MinValue))
        };

        var result = ParetoCrowdingReplacer.Replace([], offspring, MultiObjective.Minimize(2), 2, dominateOnEqualities: false);

        result.Select(candidate => candidate.Candidate).ShouldBe(["left", "right"], ignoreOrder: true);
    }

    [Fact]
    public void InfiniteRange_ContributesNoDistance()
    {
        // Obj 0 has infinite range and must neither yield NaN nor mark its endpoints as infinite.
        // Obj 1 spans [0, 10], leaving index 0 at (5 - 0) / 10 = 0.5 and index 3 at (10 - 2) / 10 = 0.8.
        var pop = new[]
        {
            OV(double.NegativeInfinity, 2.0),
            OV(1.0, 0.0),
            OV(2.0, 10.0),
            OV(double.PositiveInfinity, 5.0)
        };

        var d = CrowdingDistance.CalculateCrowdingDistances(pop);

        d[0].ShouldBe(0.5, tolerance: 1e-12);
        d[1].ShouldBe(double.PositiveInfinity);
        d[2].ShouldBe(double.PositiveInfinity);
        d[3].ShouldBe(0.8, tolerance: 1e-12);
    }

    // ---------------- helpers ----------------

    private static EvaluatedCandidate<T> Sol<T>(params double[] objs) => new(default!, new ObjectiveVector(objs));
}
