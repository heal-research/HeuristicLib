namespace HEAL.HeuristicLib.Tests.Optimization;

public class HyperVolumeCalculatorTests
{
    private static ObjectiveVector Vec(params double[] values) => new(values);

    private static ObjectiveDirections Obj(params ObjectiveDirection[] directions) => new(directions, new LexicographicComparer(directions));

    [Theory]
    [InlineData(ObjectiveDirection.Minimize, ObjectiveDirection.Minimize)]
    [InlineData(ObjectiveDirection.Minimize, ObjectiveDirection.Maximize)]
    [InlineData(ObjectiveDirection.Maximize, ObjectiveDirection.Minimize)]
    [InlineData(ObjectiveDirection.Maximize, ObjectiveDirection.Maximize)]
    public void Calculate_2D_ContainedRectanglesCannotReduceArea(ObjectiveDirection x, ObjectiveDirection y)
    {
        var reference = Vec(x == ObjectiveDirection.Minimize ? 2 : -2, y == ObjectiveDirection.Minimize ? 2 : -2);
        var front = new[] { Vec(0, 0), Vec(0, reference[1] / 2), Vec(reference[0] / 2, reference[1] / 2) };

        HyperVolumeCalculator.Calculate(front, reference, Obj(x, y)).ShouldBe(4);
        HyperVolumeCalculator.Calculate(front.Reverse(), reference, Obj(x, y)).ShouldBe(4);
    }

    [Fact]
    public void Calculate_2D_DuplicateWithInfiniteHeightAddsNoArea()
    {
        var point = Vec(0, 0);
        var objective = Obj(ObjectiveDirection.Minimize, ObjectiveDirection.Minimize);

        HyperVolumeCalculator.Calculate([point, point], Vec(1, double.PositiveInfinity), objective)
            .ShouldBe(double.PositiveInfinity);
    }

    [Fact]
    public void Calculate_3D_CountsOnlyTheCoveredPartOfEachSlice()
    {
        var objective = Obj(ObjectiveDirection.Minimize, ObjectiveDirection.Minimize, ObjectiveDirection.Minimize);

        // Unit-height slices with areas 1 and 4.
        HyperVolumeCalculator.Calculate([Vec(1, 1, 0), Vec(0, 0, 1)], Vec(2, 2, 2), objective).ShouldBe(5);
        // Areas 4, 6 and 6. Neither of the two new rectangles covers the whole base.
        HyperVolumeCalculator.Calculate([Vec(0, 2, 1), Vec(2, 0, 1), Vec(1, 1, 0)], Vec(3, 3, 3), objective).ShouldBe(16);
    }

    [Fact]
    public void Calculate_2D_ZeroHeightAtInfinityDoesNotMaskAnotherRectangle()
    {
        var objective = Obj(ObjectiveDirection.Minimize, ObjectiveDirection.Minimize);
        var reference = Vec(2, double.PositiveInfinity);

        HyperVolumeCalculator.Calculate([Vec(0, double.PositiveInfinity), Vec(1, 0)], reference, objective)
            .ShouldBe(double.PositiveInfinity);
    }

    [Fact]
    public void Calculate_4D_OverlappingBoxesCountTheirIntersectionOnce()
    {
        // Each box has volume 4. Their intersection is a unit hypercube.
        var front = new[] { Vec(1, 1, 0, 0), Vec(0, 0, 1, 1) };
        HyperVolumeCalculator.Calculate(front, Vec(2, 2, 2, 2), MultiObjective.Minimize(4)).ShouldBe(7);
    }

    // The old subset counter overflowed at 33 objectives. Only two coordinates vary.
    [Theory]
    [InlineData(3)]
    [InlineData(32)]
    [InlineData(33)]
    [InlineData(34)]
    public void Calculate_UnitThicknessAxesPreserveUnionVolume(int dimensions)
    {
        var reference = Enumerable.Repeat(1.0, dimensions).ToArray();
        var first = new double[dimensions];
        var second = new double[dimensions];
        first[0] = 0.5;
        second[^1] = 0.5;
        var objective = MultiObjective.Minimize(dimensions);

        HyperVolumeCalculator.Calculate([Vec(first), Vec(second)], Vec(reference), objective).ShouldBe(0.75);
    }

    [Fact]
    public void Calculate_EmptyFront_ReturnsZero()
    {
        var hv = HyperVolumeCalculator.Calculate(
          [],
          Vec(1, 1),
          Obj(ObjectiveDirection.Minimize, ObjectiveDirection.Minimize));

        hv.ShouldBe(0.0);
    }

    [Fact]
    public void Calculate_2D_Minimization_SinglePoint_ReturnsRectangleArea()
    {
        // Rectangle from point (0.25, 0.5) to reference (1, 1):
        // width = 0.75, height = 0.5, area = 0.375
        var hv = HyperVolumeCalculator.Calculate(
          [Vec(0.25, 0.5)],
          Vec(1, 1),
          Obj(ObjectiveDirection.Minimize, ObjectiveDirection.Minimize));

        hv.ShouldBe(0.375, 1e-12);
    }

    [Fact]
    public void Calculate_2D_Minimization_TwoNonDominatedPoints_ReturnsUnionArea()
    {
        // Points: (0.2, 0.8), (0.6, 0.3), reference: (1, 1)
        //
        // Expected:
        // [0.2..0.6] * [0.8..1.0] = 0.4 * 0.2 = 0.08
        // [0.6..1.0] * [0.3..1.0] = 0.4 * 0.7 = 0.28
        // total = 0.36
        var hv = HyperVolumeCalculator.Calculate(
          [Vec(0.6, 0.3), Vec(0.2, 0.8)],
          Vec(1, 1),
          Obj(ObjectiveDirection.Minimize, ObjectiveDirection.Minimize));

        hv.ShouldBe(0.36, 1e-12);
    }

    [Fact]
    public void Calculate_2D_IgnoresPointsThatDoNotDominateReference()
    {
        var hv = HyperVolumeCalculator.Calculate(
          [
            Vec(0.25, 0.5),
        Vec(1.2, 0.5), // does not dominate reference in minimization
        Vec(0.5, 1.1) // does not dominate reference in minimization
          ],
          Vec(1, 1),
          Obj(ObjectiveDirection.Minimize, ObjectiveDirection.Minimize));

        hv.ShouldBe(0.375, 1e-12);
    }

    [Fact]
    public void Calculate_2D_Maximization_SinglePoint_ReturnsRectangleArea()
    {
        // Maximization: reference must be dominated by front point.
        // Rectangle from reference (0, 0) to point (0.4, 0.75):
        // area = 0.3
        var hv = HyperVolumeCalculator.Calculate(
          [Vec(0.4, 0.75)],
          Vec(0, 0),
          Obj(ObjectiveDirection.Maximize, ObjectiveDirection.Maximize));

        hv.ShouldBe(0.3, 1e-12);
    }

    [Fact]
    public void Calculate_MoreThanTwoDimensions_WithMaximization_Throws()
    {
        var ex = Should.Throw<NotSupportedException>(() =>
          HyperVolumeCalculator.Calculate(
            [Vec(1, 1, 1)],
            Vec(0, 0, 0),
            Obj(
              ObjectiveDirection.Maximize,
              ObjectiveDirection.Maximize,
              ObjectiveDirection.Maximize)));

        ex.Message.ShouldContain("more than two dimensions");
    }

    [Fact]
    public void Calculate_3D_Minimization_SinglePoint_ReturnsCuboidVolume()
    {
        // Cuboid from point (0.2, 0.3, 0.4) to reference (1, 1, 1):
        // 0.8 * 0.7 * 0.6 = 0.336
        var hv = HyperVolumeCalculator.Calculate(
          [Vec(0.2, 0.3, 0.4)],
          Vec(1, 1, 1),
          Obj(
            ObjectiveDirection.Minimize,
            ObjectiveDirection.Minimize,
            ObjectiveDirection.Minimize));

        hv.ShouldBe(0.336, 1e-12);
    }

    [Fact]
    public void Calculate_3D_Minimization_PointsOnSameSweepLevel_ReturnsUnionVolume()
    {
        var objective = Obj(ObjectiveDirection.Minimize, ObjectiveDirection.Minimize, ObjectiveDirection.Minimize);
        var hv = HyperVolumeCalculator.Calculate([Vec(0.2, 0.8, 0.5), Vec(0.8, 0.2, 0.5)], Vec(1, 1, 1), objective);

        hv.ShouldBe(0.14, 1e-12);
    }

    [Fact]
    public void Calculate_3D_Minimization_PointsOnDifferentSweepLevels_ReturnsUnionVolume()
    {
        var objective = Obj(ObjectiveDirection.Minimize, ObjectiveDirection.Minimize, ObjectiveDirection.Minimize);
        var hv = HyperVolumeCalculator.Calculate([Vec(0.2, 0.8, 0.4), Vec(0.8, 0.2, 0.6)], Vec(1, 1, 1), objective);

        hv.ShouldBe(0.144, 1e-12);
    }

    [Fact]
    public void Calculate_3D_Minimization_PointOnReferenceSweepLevel_AddsNoVolume()
    {
        var objective = Obj(ObjectiveDirection.Minimize, ObjectiveDirection.Minimize, ObjectiveDirection.Minimize);
        var hv = HyperVolumeCalculator.Calculate([Vec(0.2, 0.8, 0.5), Vec(0.8, 0.2, 1.0)], Vec(1, 1, 1), objective);

        hv.ShouldBe(0.08, 1e-12);
    }
}
