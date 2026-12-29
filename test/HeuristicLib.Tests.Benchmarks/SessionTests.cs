using System.Diagnostics;

namespace HEAL.HeuristicLib.Tests.Benchmarks;

// Runs whole calls of dry and compare in a miniature repository, whose library says how fast it is. Each call builds one or
// two programs, so these tests are explicit.
public sealed class SessionTests : IDisposable
{
    private readonly MiniatureRepository repository = new();
    private readonly Process process = Process.GetCurrentProcess();
    private readonly nint cores;

    public SessionTests()
    {
        if (OperatingSystem.IsWindows())
            cores = process.ProcessorAffinity;
    }

    public void Dispose()
    {
        // A comparison restricts its own process to the fast cores.
        if (OperatingSystem.IsWindows())
            process.ProcessorAffinity = cores;
        process.Dispose();
        repository.Dispose();
    }

    [Fact(Explicit = true)]
    public void Compare_MeasuresTheWorkingTreeAgainstTheBase()
    {
        var fast = Builds.Git(repository.Root, "rev-parse", "HEAD");
        repository.Write(MiniatureRepository.Library, MiniatureRepository.LibraryWith(nanoseconds: 200));

        Run("compare", "--base", fast, "*.Add").ShouldBe(1);

        var folder = Reports().ShouldHaveSingleItem();
        var report = File.ReadAllText(Path.Combine(folder, "report.md"));
        report.ShouldContain($"- Base {fast[..9]}, candidate {fast[..9]} with uncommitted changes\n");
        report.ShouldContain("| VectorBenchmarks.Add | 100.0 ns | 200.0 ns | 2.000 (2.000 to 2.000) | 8 | **slower**, measured again |");
        var lines = File.ReadAllLines(Path.Combine(folder, "measurements.jsonl"));
        // Five rounds, then ten, with two versions.
        lines.Length.ShouldBe(30);
        if (OperatingSystem.IsWindows())
            lines.ShouldAllBe(line => line.Contains($"a on {FastCores.Mask ?? cores} with 0"));
    }

    [Fact(Explicit = true)]
    public void Dry_FailsWhenTheResultsDifferOrAWorkloadFails()
    {
        repository.Write(MiniatureRepository.Library, MiniatureRepository.LibraryWith(nanoseconds: 100, result: "b"));
        Run("dry", "--base", "HEAD", "*.Add").ShouldBe(2);
        repository.Write(MiniatureRepository.Library, MiniatureRepository.LibraryWith(nanoseconds: -1));
        Run("dry", "--base", "HEAD", "*.Add").ShouldBe(2);
        const string noise = "static Library() { System.Console.WriteLine(\"noise\"); }";
        repository.Write(MiniatureRepository.Library, MiniatureRepository.LibraryWith(nanoseconds: 100, members: noise));
        Run("dry", "--base", "HEAD", "*.Add").ShouldBe(2);

        Reports().ShouldBeEmpty();
    }

    [Fact(Explicit = true)]
    public void WorkloadFileThatDoesNotCompileAgainstTheBase_IsReplacedOrLeftOut()
    {
        // First.cs has an older version in the base, Second.cs has none, and Größe.cs compiles against the base.
        const string added = "public const string Added = \"SelectionBenchmarks.Tournament\";";
        repository.Write(MiniatureRepository.Library, MiniatureRepository.LibraryWith(nanoseconds: 100, members: added));
        repository.WriteWorkload("First", "\"VectorBenchmarks.Add\" + Library.Added[..0]");
        repository.WriteWorkload("Second", "Library.Added");
        repository.WriteWorkload("Größe", "\"VectorBenchmarks.OrderCross\"");

        Run("compare", "--base", "HEAD", "*.Add", "*.Tournament", "*.OrderCross").ShouldBe(0);

        var report = File.ReadAllText(Path.Combine(Reports().ShouldHaveSingleItem(), "report.md"));
        report.ShouldContain("- First.cs does not compile against the base, which uses its own version.\n");
        report.ShouldContain("- Second.cs does not compile against the base, which goes without it.\n");
        report.ShouldContain("- The base does not have SelectionBenchmarks.Tournament.\n");
        report.ShouldContain("2 within 10%.");
        Should.Throw<UsageException>(() => Run("compare", "--base", "HEAD", "*.Tournament")).Message.ShouldContain("none of these");
    }

    [Fact(Explicit = true)]
    public void LibraryThatDoesNotBuild_IsRejectedWithItsErrors()
    {
        var good = Builds.Git(repository.Root, "rev-parse", "HEAD");
        repository.Write(MiniatureRepository.Library, "broken");
        Should.Throw<UsageException>(() => Run("dry", "--base", "missing")).Message.ShouldContain("no revision 'missing'");
        Should.Throw<UsageException>(() => Run("dry", "--base", good)).Message.ShouldContain("The working tree does not build:");

        var broken = repository.Commit();
        repository.Write(MiniatureRepository.Library, MiniatureRepository.LibraryWith(nanoseconds: 100));

        Should.Throw<UsageException>(() => Run("dry", "--base", broken))
            .Message.ShouldMatch($"(?s)The base {broken[..9]} does not build:.*Library\\.cs");
    }

    private int Run(params string[] arguments)
    {
        return Session.Run(new Options(arguments), repository.Root, TestContext.Current.CancellationToken);
    }

    private string[] Reports()
    {
        var folder = Path.Combine(repository.Root, "artifacts", "benchmarks");
        return Directory.Exists(folder) ? Directory.GetDirectories(folder) : [];
    }
}
