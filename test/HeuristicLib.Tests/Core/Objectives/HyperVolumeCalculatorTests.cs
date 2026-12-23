using CsCheck;

namespace HEAL.HeuristicLib.Tests.Core.Objectives;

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
    public void Calculate_2D_MergedStripsCanSpanMoreThanDoubleMaxValue()
    {
        var points = new[] { Vec(-double.MaxValue, 0), Vec(0, -double.Epsilon) };
        var reference = Vec(double.MaxValue, 0.25);
        HyperVolumeCalculator.Calculate(points, reference, MultiObjective.Minimize(2)).ShouldBe(double.MaxValue / 2);
    }

    [Fact]
    public void Calculate_2D_OverflowingHeightCanHaveFiniteAreaWithMaximization()
    {
        var reference = Vec(0.5, -double.MaxValue);
        HyperVolumeCalculator.Calculate([Vec(0, double.MaxValue)], reference, MultiObjective.Create(false, true))
            .ShouldBe(double.MaxValue);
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
    public void Calculate_3D_ReplacesEqualWidthsAndMultipleSkylineSteps()
    {
        var points = new[] { Vec(-1, -3, -4), Vec(-2, -2, -3), Vec(-3, -1, -2), Vec(-3, -4, -1) };
        // Cross-sectional areas from the deepest box to the origin are 3, 5, 6 and 12.
        HyperVolumeCalculator.Calculate(points, Vec(0, 0, 0), MultiObjective.Minimize(3)).ShouldBe(26);
    }

    [Fact]
    public void Calculate_4D_IntermediateOverflowDoesNotHideFiniteVolume()
    {
        var points = new[] { Vec(-1e200, -1e200, -1, -2e-200), Vec(-2e200, -1e200, -1, -1e-200) };
        var volume = HyperVolumeCalculator.Calculate(points, Vec(0, 0, 0, 0), MultiObjective.Minimize(4));
        (volume / 1e200).ShouldBe(3, 1e-14);
    }

    [Fact]
    public void Calculate_ThinBoxesOnOppositeAxesKeepTheirVolume()
    {
        var points = new[] { Vec(-1e200, -1e-200, -1), Vec(-1e-200, -1e200, -1) };
        // Each box has unit volume. Their overlap is smaller than double.Epsilon.
        HyperVolumeCalculator.Calculate(points, Vec(0, 0, 0), MultiObjective.Minimize(3)).ShouldBe(2, 1e-14);
    }

    [Fact]
    public void Calculate_ExactProductsOutsideTheDoubleRangeRoundToZeroOrInfinity()
    {
        var points = new[] { Vec(0, 0, 0) };
        var objective = MultiObjective.Minimize(3);
        HyperVolumeCalculator.Calculate(points, Vec(double.Epsilon, double.Epsilon, 1), objective).ShouldBe(0);
        HyperVolumeCalculator.Calculate(points, Vec(double.MaxValue, 2, 1), objective).ShouldBe(double.PositiveInfinity);
    }

    [Fact]
    public void Calculate_RoundsSubnormalVolumesToEven()
    {
        var points = new[] { Vec(0, 0, 0) };
        var objective = MultiObjective.Minimize(3);
        HyperVolumeCalculator.Calculate(points, Vec(double.Epsilon, 0.5, 1), objective).ShouldBe(0);
        HyperVolumeCalculator.Calculate(points, Vec(double.Epsilon, 1.5, 1), objective).ShouldBe(2 * double.Epsilon);
        HyperVolumeCalculator.Calculate(points, Vec(double.Epsilon, 2.5, 1), objective).ShouldBe(2 * double.Epsilon);
    }

    [Fact]
    public void Calculate_RoundsHalfwayVolumeUpToTheNextPowerOfTwo()
    {
        // The stored double for 4/3 times 1.5 is exactly halfway between 2 and its predecessor.
        // The first two widths force exact arithmetic before the third restores the scale.
        var reference = Vec(Math.ScaleB(4.0 / 3, -600), Math.ScaleB(1, -600), Math.ScaleB(1.5, 600));

        HyperVolumeCalculator.Calculate([Vec(0, 0, 0)], reference, MultiObjective.Minimize(3))
            .ShouldBe(Math.ScaleB(2, -600));
    }

    [Fact]
    public void Calculate_3D_FiniteEndpointsCanSpanMoreThanDoubleMaxValue()
    {
        var volume = HyperVolumeCalculator.Calculate([Vec(-double.MaxValue, 0, 0)],
            Vec(double.MaxValue, 0.5, 1), MultiObjective.Minimize(3));
        volume.ShouldBe(double.MaxValue);
    }

    [Fact]
    public void Calculate_StaircaseFrontAddsOneStripPerPoint()
    {
        const int count = 50;
        const int dimensions = 8;
        var points = Enumerable.Range(0, count).Select(i =>
        {
            var coordinates = Enumerable.Repeat((double)i, dimensions).ToArray();
            coordinates[1] = count - 1 - i;
            return Vec(coordinates);
        });
        var reference = Vec(Enumerable.Repeat((double)count, dimensions).ToArray());
        var expected = Enumerable.Range(1, count).Sum(width => Math.Pow(width, dimensions - 1));
        HyperVolumeCalculator.Calculate(points, reference, MultiObjective.Minimize(dimensions)).ShouldBe(expected);
    }

    [Fact]
    public void Calculate_4D_OverlappingBoxesCountTheirIntersectionOnce()
    {
        // Each box has volume 4. Their intersection is a unit hypercube.
        var front = new[] { Vec(1, 1, 0, 0), Vec(0, 0, 1, 1) };
        HyperVolumeCalculator.Calculate(front, Vec(2, 2, 2, 2), MultiObjective.Minimize(4)).ShouldBe(7);
    }

    // A unit-thickness axis leaves volume unchanged, including across the 32-bit boundary.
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

    // A NaN on any axis invalidates the reference even for empty or duplicate fronts.
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void Calculate_RejectsNaNReferenceCoordinates(int dimensions)
    {
        var point = Vec(new double[dimensions]);
        var objective = MultiObjective.Minimize(dimensions);
        for (var axis = 0; axis < dimensions; axis++)
        {
            var coordinates = Enumerable.Repeat(1.0, dimensions).ToArray();
            coordinates[axis] = double.NaN;
            var reference = Vec(coordinates);
            foreach (var count in new[] { 0, 1, 2 })
                Should.Throw<ArgumentException>(() => HyperVolumeCalculator.Calculate(
                    Enumerable.Repeat(point, count), reference, objective)).ParamName.ShouldBe("referencePoint");
        }
    }

    [Fact]
    public void Calculate_ContainedBoxesDoNotSplitTheSmallestRepresentableVolume()
    {
        HyperVolumeCalculator.Calculate([Vec(0, 0), Vec(0.5, 0)], Vec(1, double.Epsilon),
            MultiObjective.Minimize(2)).ShouldBe(double.Epsilon);
        HyperVolumeCalculator.Calculate([Vec(0, 0, 0), Vec(0, 0, 0.5)], Vec(1, double.Epsilon, 1),
            MultiObjective.Minimize(3)).ShouldBe(double.Epsilon);
    }

    [Fact]
    public void Calculate_InfiniteExtentNeedsPositiveThicknessOnEveryAxis()
    {
        var reference = Vec(1e-200, 1e-200, double.PositiveInfinity);
        var flat = Vec(0, 0, double.PositiveInfinity);
        var objective = MultiObjective.Minimize(3);

        HyperVolumeCalculator.Calculate([flat], reference, objective).ShouldBe(0);
        HyperVolumeCalculator.Calculate([flat, Vec(0, 0, 0)], reference, objective).ShouldBe(double.PositiveInfinity);
    }

    // The grid covers both sweeps and WFG with up to five axes.
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void Calculate_IntegerBoxesMatchCoveredUnitCells(int dimensions)
    {
        var reference = Vec(Enumerable.Repeat(3.0, dimensions).ToArray());
        var objective = MultiObjective.Minimize(dimensions);
        var cells = Enumerable.Range(0, (int)Math.Pow(3, dimensions)).Select(index =>
        {
            var corner = new int[dimensions];
            for (var i = 0; i < dimensions; i++, index /= 3)
                corner[i] = index % 3;
            return corner;
        }).ToArray();

        Gen.Int[0, 3].Array[dimensions].Array[1, 8].Sample(rows =>
        {
            var points = rows.Select(row => new ObjectiveVector(row.Select(x => (double)x))).ToArray();
            var expected = cells.Count(cell => rows.Any(row => Covers(row, cell)));
            HyperVolumeCalculator.Calculate(points, reference, objective).ShouldBe(expected);
            HyperVolumeCalculator.Calculate(points.Reverse().Append(points[0]), reference, objective).ShouldBe(expected);

            if (dimensions < 3)
                return;

            // The first two widths force overflow or underflow in a double product.
            // The third leaves each unit cell with a representable volume of 2^200 or 2^-200.
            foreach (var sign in new[] { 1, -1 })
            {
                ObjectiveVector Scale(ObjectiveVector point)
                {
                    var coordinates = point.ToArray();
                    coordinates[0] = Math.ScaleB(coordinates[0], sign * 600);
                    coordinates[1] = Math.ScaleB(coordinates[1], sign * 600);
                    coordinates[2] = Math.ScaleB(coordinates[2], sign * -1000);
                    return new ObjectiveVector(coordinates);
                }

                HyperVolumeCalculator.Calculate(points.Select(Scale), Scale(reference), objective)
                    .ShouldBe(Math.ScaleB(expected, sign * 200));
            }
        });

        static bool Covers(int[] point, int[] cell)
        {
            for (var i = 0; i < point.Length; i++)
                if (point[i] > cell[i])
                    return false;
            return true;
        }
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
