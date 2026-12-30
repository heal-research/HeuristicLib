namespace HEAL.HeuristicLib.Tests.Benchmarks;

// Runs whole calls of compare in a temporary Git repository. Its benchmark program is called like the real one, but
// multiplies its own work with a factor from the library instead of measuring. Each call builds up to two programs, so these
// tests are explicit.
public sealed class SessionTests : IDisposable
{
    private const string Library = "src/Library.cs";
    private const string Work = $"{Builds.Project}/Workloads/Work.cs";

    private readonly string root = Directory.CreateTempSubdirectory("hlib-benchmark-tests-").FullName;
    private readonly string commit;
    private readonly nint affinity = OperatingSystem.IsWindows() ? System.Diagnostics.Process.GetCurrentProcess().ProcessorAffinity : 0;

    public SessionTests()
    {
        Write(".gitignore", "bin/\nobj/\nartifacts/\n");
        Write(Library, LibraryWith(factor: 1));
        Write(Work, "public static class Work { public const int Nanoseconds = 100; }");
        Write($"{Builds.Project}/Program.cs", """
            if (args[0] == "catalog")
            {
                Console.WriteLine("[\"VectorBenchmarks.Add\"]");
                return;
            }
            using var process = System.Diagnostics.Process.GetCurrentProcess();
            var affinity = OperatingSystem.IsWindows() ? $"0x{process.ProcessorAffinity:X}" : "inherited";
            var measurement = new { Nanoseconds = Work.Nanoseconds * Library.Factor, Bytes = 8, Affinity = affinity };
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
        if (OperatingSystem.IsWindows())
            System.Diagnostics.Process.GetCurrentProcess().ProcessorAffinity = affinity;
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

        Run("compare", "--base", "HEAD", "--rounds", "4", "VectorBenchmarks.Add").ShouldBe(1);

        var folder = Reports().ShouldHaveSingleItem();
        var report = File.ReadAllText(Path.Combine(folder, "report.md"));
        report.ShouldContain($"Base {commit}, candidate {commit} with uncommitted changes, 4 rounds");
        report.ShouldContain("| VectorBenchmarks.Add | 300.00 | 600.00 | 2.000 (2.000 to 2.000) | 8 to 8 | Slower |");
        // Four rounds, with two versions.
        File.ReadAllLines(Path.Combine(folder, "measurements.jsonl")).Length.ShouldBe(8);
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
    public void UnknownRevisionAndBrokenWorkingTree_AreRejected()
    {
        Write(Library, "broken");

        Should.Throw<UsageException>(() => Run("compare", "--base", "missing")).Message.ShouldContain("no revision 'missing'");
        Should.Throw<UsageException>(() => Run("compare", "--base", "HEAD"))
            .Message.ShouldMatch("(?s)The working tree does not build:.*Library\\.cs");
    }

    private static string LibraryWith(int factor, string members = "")
    {
        return $"public static class Library {{ public static int Factor = {factor}; {members} }}";
    }

    private void Write(string file, string text)
    {
        var path = Path.Combine(root, file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    private int Run(params string[] arguments)
    {
        return Comparison.Run(new Options(arguments), root, TestContext.Current.CancellationToken);
    }

    private string[] Reports()
    {
        var folder = Path.Combine(root, "artifacts", "benchmarks");
        return Directory.Exists(folder) ? Directory.GetDirectories(folder) : [];
    }
}
