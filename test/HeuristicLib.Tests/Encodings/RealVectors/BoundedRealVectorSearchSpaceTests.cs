using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Tests.TestSupport;

namespace HEAL.HeuristicLib.Tests.SearchSpaces.Vectors;

public class BoundedRealVectorSearchSpaceTests
{
    [Theory]
    [InlineData(2, 3)]
    [InlineData(3, 2)]
    [InlineData(4, 3)]
    [InlineData(3, 4)]
    public void Constructor_RejectsEitherIncompatibleBoundLength(int minimumCount, int maximumCount)
    {
        var minimum = RealVector.Create(new double[minimumCount]);
        var maximum = RealVector.Create(new double[maximumCount]);

        Should.Throw<ArgumentException>(() => new BoundedRealVectorSearchSpace(3, minimum, maximum));
    }

    [Theory]
    [InlineData(false, false, 1.0, 4.0)]
    [InlineData(true, false, 0.0, 4.0)]
    [InlineData(false, true, 1.0, 10.0)]
    [InlineData(true, true, 0.0, 10.0)]
    public void GetBounds_BroadcastsEachBoundIndependently(bool scalarMinimum, bool scalarMaximum, double expectedMinimum, double expectedMaximum)
    {
        var minimum = scalarMinimum ? new RealVector(0) : new RealVector(0, 1, 2);
        var maximum = scalarMaximum ? new RealVector(10) : new RealVector(10, 4, 12);
        var space = new BoundedRealVectorSearchSpace(3, minimum, maximum);

        space.GetMinimum(1).ShouldBe(expectedMinimum);
        space.GetMaximum(1).ShouldBe(expectedMaximum);
    }

    [Theory]
    [InlineData(double.NegativeInfinity, false)]
    [InlineData(Boundaries.JustBelowOne, false)]
    [InlineData(1.0, true)]
    [InlineData(2.5, true)]
    [InlineData(4.0, true)]
    [InlineData(4.000000000000001, false)] // Math.BitIncrement(4.0)
    [InlineData(double.PositiveInfinity, false)]
    [InlineData(double.NaN, false)]
    public void MembershipAndInvariants_UseInclusiveBoundsForEachPosition(double secondValue, bool expected)
    {
        var space = new BoundedRealVectorSearchSpace(3, new RealVector(0, 1, 2), new RealVector(10, 4, 12));
        var candidate = new RealVector(0, secondValue, 12);

        space.Contains(candidate).ShouldBe(expected);
        space.Invariants.All(invariant => invariant.Holds(candidate)).ShouldBe(expected);
    }

    [Theory]
    [InlineData(new[] { 0.0, 5.5, 10.0 }, true)]
    [InlineData(new[] { -1.0, 5.0, 10.0 }, false)]
    [InlineData(new[] { 0.0, 5.0, 11.0 }, false)]
    [InlineData(new[] { 0.0, 5.0 }, false)]
    [InlineData(new[] { 0.0, 5.0, 10.0, 5.0 }, false)]
    public void MembershipAndInvariants_BroadcastScalarBoundsAndRequireExactLength(double[] values, bool expected)
    {
        var space = new BoundedRealVectorSearchSpace(3, 0.0, 10.0);
        var candidate = RealVector.Create(values);

        space.Contains(candidate).ShouldBe(expected);
        space.Invariants.All(invariant => invariant.Holds(candidate)).ShouldBe(expected);
    }
}
