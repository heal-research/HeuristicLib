using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.Tests.Numerics;

public sealed class CountOrFractionTests
{
    [Fact]
    public void AnInteger_ConvertsToACount()
    {
        CountOrFraction value = 3;

        value.IsCount.ShouldBeTrue();
        value.IsFraction.ShouldBeFalse();
        value.Count.ShouldBe(3);
        value.Fraction.ShouldBeNull();
        value.ShouldBe(CountOrFraction.FromCount(3));
    }

    [Fact]
    public void ADouble_ConvertsToAFraction()
    {
        CountOrFraction value = 0.05;

        value.IsFraction.ShouldBeTrue();
        value.IsCount.ShouldBeFalse();
        value.Fraction.ShouldBe(0.05);
        value.Count.ShouldBeNull();
        value.ShouldBe(CountOrFraction.FromFraction(0.05));
    }

    [Fact]
    public void OneAndOnePointZero_AreDistinctInEqualityAndText()
    {
        CountOrFraction one = 1;
        CountOrFraction onePointZero = 1.0;

        one.ShouldNotBe(onePointZero);
        one.ToString().ShouldBe("1");
        onePointZero.ToString().ShouldBe("1.0");
        CountOrFraction.FromCount(0).ShouldNotBe(CountOrFraction.FromFraction(0.0));
    }

    [Fact]
    public void EqualValues_AreEqualAndHashAlike()
    {
        CountOrFraction.FromFraction(0.25).ShouldBe(CountOrFraction.FromFraction(0.25));
        CountOrFraction.FromFraction(0.25).GetHashCode().ShouldBe(CountOrFraction.FromFraction(0.25).GetHashCode());
        CountOrFraction.FromCount(2).GetHashCode().ShouldBe(CountOrFraction.FromCount(2).GetHashCode());
        CountOrFraction.FromFraction(double.NaN).ShouldBe(CountOrFraction.FromFraction(double.NaN));
        CountOrFraction.FromCount(2).ShouldNotBe(CountOrFraction.FromCount(3));
    }

    [Fact]
    public void TheDefaultValue_IsACountOfZero()
    {
        default(CountOrFraction).ShouldBe(CountOrFraction.FromCount(0));
        default(CountOrFraction).ToString().ShouldBe("0");
    }

    [Fact]
    public void TheTypeStoresUnusualValuesUnchanged()
    {
        CountOrFraction.FromCount(-4).Count.ShouldBe(-4);
        CountOrFraction.FromFraction(2.5).Fraction.ShouldBe(2.5);
        CountOrFraction.FromFraction(1e-7).ToString().ShouldBe("1E-07");
        CountOrFraction.FromFraction(double.PositiveInfinity).ToString().ShouldBe("Infinity");
    }

    // count: unchanged for every reference count, including negative counts and counts above the reference
    [Theory]
    [InlineData(int.MinValue)]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(int.MaxValue)]
    public void ToCount_ReturnsACountUnchanged(int count)
    {
        CountOrFraction.FromCount(count).ToCount(0).ShouldBe(count);
        CountOrFraction.FromCount(count).ToCount(5).ShouldBe(count);
    }

    // fraction: 0 for NaN or fraction <= 0; the share rounded up for fraction > 0, which is a multiple above 1.0
    [Theory]
    [InlineData(double.NaN, 100, 0)]
    [InlineData(double.NegativeInfinity, 100, 0)]
    [InlineData(-0.5, 100, 0)]
    [InlineData(0.0, 100, 0)]
    [InlineData(double.Epsilon, 1, 1)]
    [InlineData(0.05, 1, 1)]
    [InlineData(0.05, 19, 1)]
    [InlineData(0.05, 20, 1)]
    [InlineData(0.05, 21, 2)]
    [InlineData(0.05, 50, 3)]
    [InlineData(1.0, 100, 100)]
    [InlineData(2.5, 15, 38)]
    public void ToCount_RoundsAPositiveShareUp(double fraction, int referenceCount, int expected)
    {
        CountOrFraction.FromFraction(fraction).ToCount(referenceCount).ShouldBe(expected);
    }

    // Each product or quotient is inexact in binary, and the shares are whole numbers.
    [Theory]
    [InlineData(0.07, 100, 7)]
    [InlineData(1.0 / 11, 11, 1)]
    [InlineData(5.0 / 6, 6, 5)]
    [InlineData(0.1, int.MaxValue - 7, 214748364)]
    public void ToCount_DoesNotRoundAWholeShareUp(double fraction, int referenceCount, int expected)
    {
        CountOrFraction.FromFraction(fraction).ToCount(referenceCount).ShouldBe(expected);
    }

    [Fact]
    public void ToCount_RecoversEveryCountFromItsShare()
    {
        for (var referenceCount = 1; referenceCount <= 200; referenceCount++)
        {
            for (var count = 0; count <= referenceCount; count++)
                CountOrFraction.FromFraction((double)count / referenceCount).ToCount(referenceCount).ShouldBe(count);
        }
    }

    // The tolerance is far below one element, so a share slightly above a whole number still rounds up.
    [Fact]
    public void ToCount_RoundsASmallExcessUp()
    {
        CountOrFraction.FromFraction(0.500001).ToCount(1_000_000).ShouldBe(500_001);
        CountOrFraction.FromFraction(0.5000001).ToCount(1_000_000).ShouldBe(500_001);
    }

    [Theory]
    [InlineData(1.0, int.MaxValue)]
    [InlineData(2.0, int.MaxValue)]
    [InlineData(double.MaxValue, 100)]
    [InlineData(double.PositiveInfinity, 1)]
    public void ToCount_LimitsAShareToTheLargestInteger(double fraction, int referenceCount)
    {
        CountOrFraction.FromFraction(fraction).ToCount(referenceCount).ShouldBe(int.MaxValue);
    }

    [Theory]
    [InlineData(0.5)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NaN)]
    public void ToCount_OfNoElements_IsZero(double fraction)
    {
        CountOrFraction.FromFraction(fraction).ToCount(0).ShouldBe(0);
    }

    [Fact]
    public void ToCount_RejectsANegativeReferenceCount()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => CountOrFraction.FromCount(1).ToCount(-1));
        Should.Throw<ArgumentOutOfRangeException>(() => CountOrFraction.FromFraction(0.5).ToCount(-1));
    }
}
