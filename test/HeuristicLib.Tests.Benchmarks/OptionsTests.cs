namespace HEAL.HeuristicLib.Tests.Benchmarks;

public class OptionsTests
{
    [Fact]
    public void Compare_HasTenPercentByDefault()
    {
        var options = new Options(["compare", "--base", "main"]);

        (options.IsDry, options.Base, options.Threshold, options.UseFastCores).ShouldBe((false, "main", 0.1, false));
        options.Patterns.ShouldBeEmpty();
    }

    [Fact]
    public void ValuesAndPatterns_AreReadInAnyOrder()
    {
        var options = new Options(["compare", "*.Add", "Selection*", "--threshold", "2.5", "--fast-cores", "--base", "v1"]);

        options.Base.ShouldBe("v1");
        options.Threshold.ShouldBe(0.025, 1e-15);
        options.UseFastCores.ShouldBeTrue();
        options.Patterns.ShouldBe(["*.Add", "Selection*"]);
        options.Arguments.ShouldBe("compare *.Add Selection* --threshold 2.5 --fast-cores --base v1");
    }

    [Fact]
    public void Dry_NeedsNoBase()
    {
        var options = new Options(["dry", "*.Add"]);

        (options.IsDry, options.Base).ShouldBe((true, null));
    }

    // threshold: positive and finite.
    [Theory]
    [InlineData("compare", "needs --base")]
    [InlineData("compare --base", "--base needs a value")]
    [InlineData("compare --base main --treshold 5", "no option --treshold")]
    [InlineData("compare --base main --threshold 0", "--threshold needs")]
    [InlineData("compare --base main --threshold NaN", "--threshold needs")]
    [InlineData("compare --base main --threshold Infinity", "--threshold needs")]
    [InlineData("compare --base main --threshold 5%", "--threshold needs")]
    [InlineData("dry --threshold 5", "no option --threshold")]
    [InlineData("dry --fast-cores", "no option --fast-cores")]
    public void InvalidCalls_AreRejectedWithTheirReason(string arguments, string message)
    {
        Should.Throw<UsageException>(() => new Options(arguments.Split(' '))).Message.ShouldContain(message);
    }

    [Theory]
    [InlineData("", "A.Add|A.Cross(N: 2)|B.Add")]
    [InlineData("A.Add", "A.Add")]
    [InlineData("*.Add", "A.Add|B.Add")]
    [InlineData("B.* A.Cross(N:*", "A.Cross(N: 2)|B.Add")]
    public void Select_KeepsTheOrderOfTheList(string patterns, string expected)
    {
        Select(patterns).ShouldBe(expected.Split('|'));
    }

    // The pattern must match the whole name, and a misspelled name must not vanish behind a valid one.
    [Theory]
    [InlineData("Add", "'Add'")]
    [InlineData("a.add", "'a.add'")]
    [InlineData("A.Add A.Ad", "'A.Ad'")]
    public void Select_RejectsWhatMatchesNothing(string patterns, string message)
    {
        Should.Throw<UsageException>(() => Select(patterns)).Message.ShouldContain(message);
    }

    private static string[] Select(string patterns)
    {
        var options = new Options(["dry", .. patterns.Split(' ', StringSplitOptions.RemoveEmptyEntries)]);
        return options.Select(["A.Add", "A.Cross(N: 2)", "B.Add"]);
    }
}
