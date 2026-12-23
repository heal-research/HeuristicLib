using System.IO.Compression;
using System.Text.RegularExpressions;

namespace HEAL.HeuristicLib.Tests.Packaging;

// These tests pack the solution. Run them with --explicit only.
public sealed partial class PackageConsumerTests(LocalPackages packages) : IClassFixture<LocalPackages>
{
    [Theory(Explicit = true)]
    [InlineData("CoreOnly")]
    [InlineData("WithAnalyzers")]
    [InlineData("ImageProgram")]
    public async Task Consumer_BuildsAndRuns(string project)
    {
        var (exitCode, log) = await packages.RunConsumerCommandAsync("run", "--project", project);

        exitCode.ShouldBe(0, log);
    }

    // A build does not run code fixes, so no consumer project notices when their assembly is missing.
    [Fact(Explicit = true)]
    public async Task AnalyzerPackage_ContainsTheAnalyzersCodeFixesAndGenerator()
    {
        await using var package = await ZipFile.OpenReadAsync(
            await packages.GetPackagePathAsync("HEAL.HeuristicLib.Analyzers"), TestContext.Current.CancellationToken);

        package.Entries.Select(entry => entry.FullName).Where(name => name.EndsWith(".dll", StringComparison.Ordinal)).ShouldBe(
        [
            "analyzers/dotnet/cs/HEAL.HeuristicLib.Analyzers.CodeFixes.dll",
            "analyzers/dotnet/cs/HEAL.HeuristicLib.Analyzers.Diagnostics.dll",
            "analyzers/dotnet/cs/HEAL.HeuristicLib.Analyzers.Generators.dll"
        ], ignoreOrder: true);
    }

    [Fact(Explicit = true)]
    public async Task Violations_ReportsExactlyTheRulesNamedInItsComments()
    {
        var source = await File.ReadAllLinesAsync(
            Path.Combine(LocalPackages.ConsumersPath, "Violations", "Violations.cs"),
            TestContext.Current.CancellationToken);
        var expected = source.Index()
            .Select(line => (Number: line.Index + 1, Rule: RuleComment().Match(line.Item)))
            .Where(line => line.Rule.Success)
            .Select(line => $"Violations.cs({line.Number}): error {line.Rule.Groups["id"].Value}")
            .ToArray();

        var (exitCode, log) = await packages.RunConsumerCommandAsync("build", "Violations", "-tl:off");
        // The build summary repeats every diagnostic.
        var actual = Diagnostic().Matches(log)
            .Select(match => $"{Path.GetFileName(match.Groups["origin"].Value)}({match.Groups["line"].Value}): {match.Groups["code"].Value}")
            .Distinct()
            .ToArray();

        expected.ShouldNotBeEmpty();
        exitCode.ShouldNotBe(0, log);
        actual.ShouldBe(expected, ignoreOrder: true, log);
    }

    [GeneratedRegex(@"// (?<id>HLib\d+)$")]
    private static partial Regex RuleComment();

    // Matches diagnostics of every origin, such as the compiler, NuGet and MSBuild: "origin(line,column): error ID: message".
    [GeneratedRegex(@"^\s*(?<origin>.+?)(?:\((?<line>\d+),\d+\))?\s*: (?<code>(?:error|warning) \w*)\s*:", RegexOptions.Multiline)]
    private static partial Regex Diagnostic();
}
