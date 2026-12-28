namespace HEAL.HeuristicLib.Tests.Evolutionary;

public sealed class AgingSchemeTests
{
    // Table 1 of Hornby (2006). Its last polynomial limit is printed as 49, but the scheme is stated as n^2.
    public static TheoryData<string, AgingScheme, double[]> Schemes => new()
    {
        { "linear", AgingScheme.Linear, [1, 2, 3, 4, 5, 6, 7] },
        { "Fibonacci", AgingScheme.Fibonacci, [1, 2, 3, 5, 8, 13, 21] },
        { "polynomial", AgingScheme.Polynomial, [1, 2, 4, 9, 16, 25, 36] },
        { "exponential", AgingScheme.Exponential, [1, 2, 4, 8, 16, 32, 64] }
    };

    [Theory]
    [MemberData(nameof(Schemes))]
    public void GetAgeLimit_MatchesThePublishedTable(string name, AgingScheme scheme, double[] expected)
    {
        Enumerable.Range(0, 7).Select(scheme.GetAgeLimit).ShouldBe(expected, name);
    }

    [Fact]
    public void GetAgeLimit_KeepsGrowingPastTheIntegerRange()
    {
        // The square of this layer and the power of two for layer 31 both exceed int.MaxValue.
        AgingScheme.Polynomial.GetAgeLimit(46_341).ShouldBe(2_147_488_281.0);
        AgingScheme.Exponential.GetAgeLimit(31).ShouldBe(2_147_483_648.0);
    }
}
