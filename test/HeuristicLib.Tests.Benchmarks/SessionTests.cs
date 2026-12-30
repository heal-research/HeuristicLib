namespace HEAL.HeuristicLib.Tests.Benchmarks;

// Runs whole calls of dry and compare in a temporary Git repository. Its benchmark program is called like the real one, but
// multiplies its own work with a factor from the library instead of measuring. Each call builds up to two programs, so these
// tests are explicit.
public sealed class SessionTests : IDisposable
{
    private const string Library = "src/Library.cs";
    private const string Work = $"{Builds.Project}/Workloads/Work.cs";

    private readonly string root = Directory.CreateTempSubdirectory("hlib-benchmark-tests-").FullName;
    private readonly string commit;

    public SessionTests()
    {
        Write(".gitignore", "bin/\nobj/\nartifacts/\n");
        Write(Library, LibraryWith(factor: 1));
        Write(Work, "public static class Work { public const int Nanoseconds = 100; }");
        Write($"{Builds.Project}/Program.cs", """
            var results = new { Exact = Library.Result, Rounded = Library.Result };
            var measurement = new { Nanoseconds = Work.Nanoseconds * Library.Factor, Bytes = 8, Results = results };
            Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(measurement));
            """);
        Write($"{Builds.Project}/HeuristicLib.Benchmarks.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings>
              </PropertyGroup>
              <ItemGroup><Compile Include="../../src/*.cs" /></ItemGroup>
            </Project>
            """);
        Builds.Git(root, "init", "--quiet");
        Builds.Git(root, "add", "--all");
        Builds.Git(
            root, "-c", "user.name=test", "-c", "user.email=test@example.org", "-c", "commit.gpgsign=false", "commit", "--quiet",
            "--message", "base");
        commit = Builds.Git(root, "rev-parse", "HEAD")[..9];
    }

    public void Dispose()
    {
        // Git writes its objects read-only.
        foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
            File.SetAttributes(file, FileAttributes.Normal);
        Directory.Delete(root, recursive: true);
    }

    [Fact(Explicit = true)]
    public void Compare_RunsTheBenchmarksOfTheWorkingTreeInBothVersions()
    {
        // The library takes twice as long, and the workload, now in another file, does three times the work.
        Write(Library, LibraryWith(factor: 2));
        File.Delete(Path.Combine(root, Work));
        Write($"{Builds.Project}/Workloads/Größe.cs", "public static class Work { public const int Nanoseconds = 300; }");

        Run("compare", "--base", "HEAD", "VectorBenchmarks.Add").ShouldBe(1);

        var folder = Reports().ShouldHaveSingleItem();
        var report = File.ReadAllText(Path.Combine(folder, "report.md"));
        report.ShouldContain($"- Base {commit}, candidate {commit} with uncommitted changes\n");
        report.ShouldContain("| VectorBenchmarks.Add | 300.0 ns | 600.0 ns | 2.000 (2.000 to 2.000) | 8 | **slower**, measured again |");
        // Five rounds, then ten, with two versions.
        File.ReadAllLines(Path.Combine(folder, "measurements.jsonl")).Length.ShouldBe(30);
    }

    [Fact(Explicit = true)]
    public void Compare_RejectsABaseThatCannotRunTheBenchmarks()
    {
        // The base has an older workload that would compile and look faster.
        Write(Library, LibraryWith(factor: 1, "public const int Added = 300;"));
        Write(Work, "public static class Work { public const int Nanoseconds = Library.Added; }");

        Should.Throw<UsageException>(() => Run("compare", "--base", "HEAD", "VectorBenchmarks.Add"))
            .Message.ShouldMatch($"(?s)The base {commit} does not build with the benchmarks of the working tree.*Work\\.cs");

        Reports().ShouldBeEmpty();
    }

    [Fact(Explicit = true)]
    public void Dry_FailsWhenTheResultsDifferOrAWorkloadFails()
    {
        Write(Library, LibraryWith(factor: 1).Replace("\"a\"", "\"b\""));
        Run("dry", "--base", "HEAD", "VectorBenchmarks.Add").ShouldBe(2);
        Write(Library, LibraryWith(factor: 1, "static Library() { Console.WriteLine(\"noise\"); }"));
        Run("dry", "--base", "HEAD", "VectorBenchmarks.Add").ShouldBe(2);

        Reports().ShouldBeEmpty();
    }

    [Fact(Explicit = true)]
    public void UnknownRevisionAndBrokenWorkingTree_AreRejected()
    {
        Write(Library, "broken");

        Should.Throw<UsageException>(() => Run("dry", "--base", "missing")).Message.ShouldContain("no revision 'missing'");
        Should.Throw<UsageException>(() => Run("dry", "--base", "HEAD"))
            .Message.ShouldMatch("(?s)The working tree does not build:.*Library\\.cs");
    }

    private static string LibraryWith(int factor, string members = "")
    {
        return $"public static class Library {{ public static int Factor = {factor}; public static string Result = \"a\"; {members} }}";
    }

    private void Write(string file, string text)
    {
        var path = Path.Combine(root, file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    private int Run(params string[] arguments)
    {
        return Session.Run(new Options(arguments), root, TestContext.Current.CancellationToken);
    }

    private string[] Reports()
    {
        var folder = Path.Combine(root, "artifacts", "benchmarks");
        return Directory.Exists(folder) ? Directory.GetDirectories(folder) : [];
    }
}
