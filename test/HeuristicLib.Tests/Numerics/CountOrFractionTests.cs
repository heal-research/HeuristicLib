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
}
