namespace HEAL.HeuristicLib.Tests.Benchmarks;

public class OptionsTests
{
    [Fact]
    public void Compare_HasTenPercentByDefault()
    {
        var options = Parse(["compare", "--base", "main"]);

        (options.Rounds, options.Base, options.Threshold, options.UseFastCores).ShouldBe((5, "main", 0.1, false));
        options.Patterns.ShouldBeEmpty();
    }

    [Fact]
    public void ValuesAndPatterns_AreReadInAnyOrder()
    {
        var options = Parse(["compare", "*.Add", "Selection*", "--threshold", "2.5", "--fast-cores", "--base", "v1"]);

        options.Base.ShouldBe("v1");
        options.Threshold.ShouldBe(0.025, 1e-15);
        options.UseFastCores.ShouldBeTrue();
        options.Patterns.ShouldBe(["*.Add", "Selection*"]);
    }

    [Theory]
    [InlineData("compare --help", 0)]
    [InlineData("compare --version", 0)]
    [InlineData("measure", 2)]
    [InlineData("measure VectorBenchmarks.Add extra", 2)]
    [InlineData("catalog extra", 2)]
    [InlineData("unknown", 2)]
    [InlineData("compare", 2)]
    [InlineData("compare --base", 2)]
    [InlineData("compare --base main --treshold 5", 2)]
    [InlineData("compare --base main --threshold 5%", 2)]
    [InlineData("compare --base main --rounds abc", 2)]
    public void HelpAndParseErrors_ExitBeforeBuilding(string arguments, int expected)
    {
        Commands.Run(arguments.Split(' '), "missing-folder", TestContext.Current.CancellationToken).ShouldBe(expected);
    }

    [Theory]
    [InlineData("compare --base main --threshold 0", "--threshold needs")]
    [InlineData("compare --base main --threshold NaN", "--threshold needs")]
    [InlineData("compare --base main --threshold Infinity", "--threshold needs")]
    [InlineData("compare --base HEAD --rounds 3", "--rounds needs")]
    [InlineData("compare --base HEAD --rounds 21", "--rounds needs")]
    public void InvalidCalls_AreRejectedWithTheirReason(string arguments, string message)
    {
        Should.Throw<UsageException>(() => Commands.Parse(arguments.Split(' '))).Message.ShouldContain(message);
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

    private static CompareOptions Parse(string[] arguments)
    {
        return Commands.Parse(arguments).Value.ShouldBeOfType<CompareOptions>();
    }

    private static string[] Select(string patterns)
    {
        var options = Parse(["compare", "--base", "HEAD", .. patterns.Split(' ', StringSplitOptions.RemoveEmptyEntries)]);
        return options.Select(["A.Add", "A.Cross(N: 2)", "B.Add"]);
    }
}
