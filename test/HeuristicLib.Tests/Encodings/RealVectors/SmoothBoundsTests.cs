using CsCheck;
using HEAL.HeuristicLib.Encodings.RealVectors;

namespace HEAL.HeuristicLib.Tests.Genotypes.Vectors;

public class SmoothBoundsTests
{
    // The margin of these bounds is 5% of 20, so it is 1.
    private static readonly BoundedRealVectorSearchSpace Space = new(1, -10, 10);

    // Unchanged from one margin inside a bound to the other, parabolic up to the turning point one margin outside, then
    // mirrored. The parabola at lb + m - d is lb + (2m - d)² / 4m. One pass over the space is 22 wide, so the mapping
    // repeats after 44.
    [Theory]
    [InlineData(0, 0)]
    [InlineData(-10, -9.75)]
    [InlineData(-12, -9.75)]
    [InlineData(-13, -9)]
    [InlineData(-15, -7)]
    [InlineData(10, 9.75)]
    [InlineData(12, 9.75)]
    [InlineData(15, 7)]
    [InlineData(33, -10)]
    [InlineData(49, 5)]
    [InlineData(-39, 5)]
    public void Map_BendsOnlyNearTheBounds(double value, double expected)
    {
        Map(Space, value).ShouldBe(expected, 1e-12);
    }

    // One bound at -2 or 2, with a margin of 0.1, and one at 0 with the smallest margin of 0.05.
    [Theory]
    [InlineData(-2, double.PositiveInfinity, 1e6, 1e6)]
    [InlineData(-2, double.PositiveInfinity, -2, -1.975)]
    [InlineData(-2, double.PositiveInfinity, -2.1, -2)]
    [InlineData(-2, double.PositiveInfinity, -5, 0.8)]
    [InlineData(double.NegativeInfinity, 2, -1e6, -1e6)]
    [InlineData(double.NegativeInfinity, 2, 2, 1.975)]
    [InlineData(double.NegativeInfinity, 2, 2.1, 2)]
    [InlineData(double.NegativeInfinity, 2, 5, -0.8)]
    [InlineData(0, double.PositiveInfinity, 0, 0.0125)]
    [InlineData(double.NegativeInfinity, double.PositiveInfinity, 1e300, 1e300)]
    public void Map_WithAnInfiniteBound_BendsOnlyNearTheOther(double minimum, double maximum, double value, double expected)
    {
        Map(new(1, minimum, maximum), value).ShouldBe(expected, 1e-12);
    }

    // The parabola of the first theory in other units. The square of these margins leaves the range of double.
    [Theory]
    [InlineData(1e200)]
    [InlineData(1e-200)]
    public void Map_BendsTheSameWayInEveryUnit(double unit)
    {
        var space = new BoundedRealVectorSearchSpace(1, -10 * unit, 10 * unit);

        (Map(space, -10 * unit) / unit).ShouldBe(-9.75, 1e-12);
        (Map(space, 12 * unit) / unit).ShouldBe(9.75, 1e-12);
        (Map(space, Inverted(space, -9.5 * unit)) / unit).ShouldBe(-9.5, 1e-12);
        (Map(space, Inverted(space, 9.9 * unit)) / unit).ShouldBe(9.9, 1e-12);
    }

    public static TheoryData<double, double, double> ExceptionalInputs => new()
    {
        { 3, 3, 0 },
        { 1, Math.BitIncrement(1.0), double.MaxValue },
        { 0, double.Epsilon, -double.Epsilon },
        { double.MinValue, double.MaxValue, double.MaxValue },
        { 1e15, 1e15 + 1, double.MinValue },
        { -10, 10, double.NaN },
        { -10, 10, double.PositiveInfinity },
        { -10, 10, double.NegativeInfinity }
    };

    // Pin rare combinations of extreme values and narrow or overflowing intervals that sampling may miss.
    [Theory]
    [MemberData(nameof(ExceptionalInputs))]
    public void Map_StaysWithinBoundsForExceptionalInputs(double minimum, double maximum, double value)
    {
        var space = new BoundedRealVectorSearchSpace(1, minimum, maximum);

        space.Contains(Mapped(space, value)).ShouldBeTrue();
    }

    // Check both ends of each parabolic transition and their immediate floating-point neighbors.
    [Theory]
    [InlineData(-11, -10)]
    [InlineData(-9, -9)]
    [InlineData(9, 9)]
    [InlineData(11, 10)]
    public void Map_IsContinuousAtEachTransition(double point, double expected)
    {
        var tolerance = Math.BitIncrement(expected) - expected;
        Map(Space, Math.BitDecrement(point)).ShouldBe(expected, tolerance);
        Map(Space, point).ShouldBe(expected);
        Map(Space, Math.BitIncrement(point)).ShouldBe(expected, tolerance);
    }

    // Equal bounds, neighboring numbers, bounds whose distance overflows, and ordinary ones.
    [Fact]
    public void Map_StaysWithinAnyBounds()
    {
        (double Minimum, double Maximum)[] bounds = [(3, 3), (0, 0), (1, Math.BitIncrement(1.0)), (0, double.Epsilon), (double.MinValue, double.MaxValue), (-10, 10), (1e15, 1e15 + 1), (0, double.PositiveInfinity)];

        double[] special = [double.NaN, double.PositiveInfinity, double.NegativeInfinity, double.MaxValue, double.MinValue, double.Epsilon];
        var values = Gen.Frequency((4, Gen.Double), (4, Gen.Double[-20, 20]), (1, Gen.Int[0, special.Length - 1].Select(i => special[i])));
        Should.NotThrow(() => Gen.Select(Gen.Int[0, bounds.Length - 1], values).Sample((index, value) =>
        {
            var space = new BoundedRealVectorSearchSpace(1, bounds[index].Minimum, bounds[index].Maximum);
            space.Contains(Mapped(space, value)).ShouldBeTrue();
        }));
    }

    [Fact]
    public void Invert_FindsAPointThatMapsToTheCandidate()
    {
        Should.NotThrow(() => Gen.Double[-10, 10].Sample(value => Map(Space, Inverted(Space, value)).ShouldBe(value, 1e-12)));
        foreach (var bound in (double[])[-10, 10])
            Map(Space, Inverted(Space, bound)).ShouldBe(bound);
    }

    [Theory]
    [InlineData(-12, -10)]
    [InlineData(12, 10)]
    public void Invert_ClampsACandidateOutsideTheBounds(double value, double expected)
    {
        Map(Space, Inverted(Space, value)).ShouldBe(expected);
    }

    // A period is 44, and half of it lies on each side of the center.
    [Fact]
    public void Recenter_MovesAPointNextToTheBoundsWithoutChangingItsCandidate()
    {
        Should.NotThrow(() => Gen.Double[-1e6, 1e6].Sample(value =>
        {
            var recentered = Recentered(Space, value);
            Math.Abs(recentered).ShouldBeLessThanOrEqualTo(22.0);
            Map(Space, recentered).ShouldBe(Map(Space, value), 1e-8);
        }));
        Recentered(Space, 12.5).ShouldBe(12.5);
    }

    // Subtracting a rounded number of periods from such a point would leave only rounding error.
    [Theory]
    [InlineData(1e20)]
    [InlineData(-3e25)]
    public void Recenter_KeepsTheCandidateOfAPointFarAway(double value)
    {
        Map(Space, Recentered(Space, value)).ShouldBe(Map(Space, value), 1e-12);
    }

    // Nothing repeats without two bounds. Equal bounds leave one value.
    [Theory]
    [InlineData(0, double.PositiveInfinity, -1e6, -1e6)]
    [InlineData(double.NegativeInfinity, double.PositiveInfinity, 1e6, 1e6)]
    [InlineData(double.MinValue, double.MaxValue, 1e6, 1e6)]
    [InlineData(3, 3, 1e6, 3)]
    public void Recenter_WithoutAPeriod_KeepsThePointOrTheOnlyValue(double minimum, double maximum, double value, double expected)
    {
        Recentered(new(1, minimum, maximum), value).ShouldBe(expected);
    }

    [Fact]
    public void Map_UsesTheBoundsOfEachVariable()
    {
        new SmoothBounds(new(2, new RealVector(-10, 0), new RealVector(10, 100))).Map([-11, 105]).ShouldBe(new RealVector(-10, 100));
    }

    private static RealVector Mapped(BoundedRealVectorSearchSpace space, double value)
    {
        return new SmoothBounds(space).Map([value]);
    }

    private static double Map(BoundedRealVectorSearchSpace space, double value)
    {
        return Mapped(space, value)[0];
    }

    private static double Recentered(BoundedRealVectorSearchSpace space, double value)
    {
        return new SmoothBounds(space).Recenter(new RealVector(value))[0];
    }

    private static double Inverted(BoundedRealVectorSearchSpace space, double value)
    {
        return new SmoothBounds(space).Invert(new RealVector(value))[0];
    }
}
