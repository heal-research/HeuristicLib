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

    // Inverted scalar bounds, an inverted last coordinate, and NaN on either side.
    [Theory]
    [InlineData(new[] { 1.0 }, new[] { 0.0 })]
    [InlineData(new[] { 0.0, 0.0, 2.0 }, new[] { 1.0, 1.0, 1.0 })]
    [InlineData(new[] { double.NaN }, new[] { 1.0 })]
    [InlineData(new[] { 0.0 }, new[] { 0.0, double.NaN, 1.0 })]
    public void Constructor_RejectsInvertedOrNaNBounds(double[] minimum, double[] maximum)
    {
        Should.Throw<ArgumentException>(() => new BoundedRealVectorSearchSpace(3, RealVector.Create(minimum), RealVector.Create(maximum)));
    }

    // A zero-length space still takes bounds of length 1 or of its own length 0.
    [Fact]
    public void Constructor_RejectsNonBroadcastableBoundsForZeroLength()
    {
        Should.Throw<ArgumentException>(() => new BoundedRealVectorSearchSpace(0, [0, 0], [1]));
        Should.Throw<ArgumentException>(() => new BoundedRealVectorSearchSpace(0, [0], [1, 1]));
    }

    // One row per rule: each bound's length, NaN on either side, the order at an existing coordinate, and lengths and
    // order at length 0. Valid rows cover per-coordinate, equal and infinite bounds.
    [Theory]
    [InlineData(3, new[] { 0.0, 1.0, 2.0 }, new[] { 5.0 }, true)]
    [InlineData(3, new[] { 1.0 }, new[] { 1.0 }, true)]
    [InlineData(3, new[] { double.NegativeInfinity }, new[] { double.PositiveInfinity }, true)]
    [InlineData(0, new[] { 1.0 }, new[] { 0.0 }, true)]
    [InlineData(0, new double[0], new double[0], true)]
    [InlineData(3, new[] { 0.0, 0.0 }, new[] { 1.0 }, false)]
    [InlineData(3, new[] { 0.0 }, new[] { 1.0, 1.0 }, false)]
    [InlineData(0, new[] { 0.0, 0.0 }, new[] { 1.0 }, false)]
    [InlineData(3, new[] { double.NaN }, new[] { 1.0 }, false)]
    [InlineData(3, new[] { 0.0 }, new[] { 1.0, double.NaN, 1.0 }, false)]
    [InlineData(3, new[] { 0.0, 0.0, 2.0 }, new[] { 1.0 }, false)]
    public void AreValidBounds_AnswersTheRuleTheGuardEnforces(int length, double[] minimum, double[] maximum, bool expected)
    {
        RealVector min = RealVector.Create(minimum);
        RealVector max = RealVector.Create(maximum);

        BoundedRealVectorSearchSpace.AreValidBounds(length, min, max).ShouldBe(expected);
        if (expected)
            Should.NotThrow(() => BoundedRealVectorSearchSpace.ThrowIfInvalidBounds(length, min, max));
        else
            Should.Throw<ArgumentException>(() => BoundedRealVectorSearchSpace.ThrowIfInvalidBounds(length, min, max));
    }

    // The finite rule adds infinities to the general rule: an infinite bound on either side fails only the finite rule,
    // and a general violation fails both.
    [Theory]
    [InlineData(3, new[] { -1.0 }, new[] { 1.0 }, true, true)]
    [InlineData(0, new[] { 1.0 }, new[] { 0.0 }, true, true)]
    [InlineData(3, new[] { double.NegativeInfinity }, new[] { 1.0 }, true, false)]
    [InlineData(3, new[] { 0.0 }, new[] { 1.0, double.PositiveInfinity, 1.0 }, true, false)]
    [InlineData(3, new[] { double.NaN }, new[] { 1.0 }, false, false)]
    [InlineData(3, new[] { 2.0 }, new[] { 1.0 }, false, false)]
    public void AreValidFiniteBounds_AddsFinitenessToTheGeneralRule(int length, double[] minimum, double[] maximum, bool valid, bool validFinite)
    {
        RealVector min = RealVector.Create(minimum);
        RealVector max = RealVector.Create(maximum);

        BoundedRealVectorSearchSpace.AreValidBounds(length, min, max).ShouldBe(valid);
        BoundedRealVectorSearchSpace.AreValidFiniteBounds(length, min, max).ShouldBe(validFinite);
        if (validFinite)
            Should.NotThrow(() => BoundedRealVectorSearchSpace.ThrowIfInvalidFiniteBounds(length, min, max));
        else
            Should.Throw<ArgumentException>(() => BoundedRealVectorSearchSpace.ThrowIfInvalidFiniteBounds(length, min, max));
    }

    [Fact]
    public void ThrowIfInvalidBounds_NamesTheBoundAtFault()
    {
        Should.Throw<ArgumentException>(() => BoundedRealVectorSearchSpace.ThrowIfInvalidBounds(1, [0], [double.NaN]))
            .ParamName.ShouldBe("maximum");
        Should.Throw<ArgumentException>(() => BoundedRealVectorSearchSpace.ThrowIfInvalidBounds(1, [2], [1]))
            .ParamName.ShouldBe("minimum");
        Should.Throw<ArgumentException>(() => BoundedRealVectorSearchSpace.ThrowIfInvalidFiniteBounds(1, [0], [double.PositiveInfinity]))
            .ParamName.ShouldBe("maximum");
    }

    [Fact]
    public void Constructor_IgnoresBoundOrderForZeroLength()
    {
        new BoundedRealVectorSearchSpace(0, 1, 0).Contains([]).ShouldBeTrue();
    }

    // Equal bounds hold a single point, and infinite bounds leave the space unbounded.
    [Theory]
    [InlineData(1.0, 1.0)]
    [InlineData(double.NegativeInfinity, double.PositiveInfinity)]
    public void Constructor_AcceptsEqualAndInfiniteBounds(double minimum, double maximum)
    {
        new BoundedRealVectorSearchSpace(3, minimum, maximum).Contains([minimum, minimum, maximum]).ShouldBeTrue();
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

    // The minimum override is checked first at every coordinate, then the maximum override, then the effective bounds
    // together, so the first violation in that order is reported even when a later one occurs at an earlier coordinate.
    [Theory]
    [InlineData(new[] { 0.0, -1.0 }, new[] { 2.0, 1.0 }, "minimum", "The minimum must not be below the search space minimum.")]
    [InlineData(new[] { -1.0 }, new[] { double.PositiveInfinity }, "minimum", "The minimum must not be below the search space minimum.")]
    [InlineData(new[] { 0.5 }, new[] { double.PositiveInfinity }, "maximum", "The maximum must be finite.")]
    [InlineData(null, new[] { 2.0 }, "maximum", "The maximum must not exceed the search space maximum.")]
    [InlineData(new[] { 0.75 }, new[] { 0.25 }, "minimum", "The minimum exceeds the maximum at coordinate 0.")]
    public void FindSamplingBoundsViolation_ReportsTheFirstViolatedRule(double[]? minimum, double[] maximum, string parameter, string message)
    {
        var space = new BoundedRealVectorSearchSpace(2, 0.0, 1.0);

        var violation = space.FindSamplingBoundsViolation(minimum is null ? null : new RealVector(minimum), new RealVector(maximum));

        violation.ShouldNotBeNull();
        violation.ParamName.ShouldBe(parameter);
        violation.Message.ShouldStartWith(message);
    }
}
