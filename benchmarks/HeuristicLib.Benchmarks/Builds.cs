using System.Diagnostics;
using System.IO.Compression;
using System.Text;

namespace HEAL.HeuristicLib.Benchmarks;

/// <summary>A published benchmark program. Source says what it was built from.</summary>
public sealed record Build(string Name, string Program, string Source);

public static class Builds
{
    public const string Project = "benchmarks/HeuristicLib.Benchmarks";

    public static Build Candidate(string root, string work, CancellationToken stop)
    {
        // Read before building, because a later commit is not what was measured.
        var source = Git(root, "rev-parse", "HEAD")[..9];
        if (Git(root, "status", "--porcelain").Length > 0)
            source += " with uncommitted changes";
        return Publish("candidate", root, work, source, "The working tree does not build", stop);
    }

    /// <summary>
    /// Builds a commit with the working tree's benchmark project. Both versions must run the same benchmarks, because an older
    /// workload can return the same result with less work and look like a faster library.
    /// </summary>
    /// <exception cref="UsageException">The benchmarks do not compile against the commit.</exception>
    public static Build Base(string root, string commit, string work, CancellationToken stop)
    {
        // An export instead of a Git worktree, which would stay registered in the repository when the runner is killed.
        var archive = Path.Combine(work, "base.zip");
        var source = Path.Combine(work, "source");
        Git(root, "archive", "--format=zip", $"--output={archive}", commit);
        ZipFile.ExtractToDirectory(archive, source);

        var project = Path.Combine(source, Project);
        if (Directory.Exists(project))
            Directory.Delete(project, recursive: true);
        var files = Git(root, "ls-files", "-z", "--cached", "--others", "--exclude-standard", "--", Project).Split('\0');
        // Git also lists the files that were deleted since the last commit.
        foreach (var file in files.Where(file => File.Exists(Path.Combine(root, file))))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(source, file))!);
            File.Copy(Path.Combine(root, file), Path.Combine(source, file));
        }
        var failure = $"The base {commit[..9]} does not build with the benchmarks of the working tree, which both versions must run";
        return Publish("base", source, work, commit[..9], failure, stop);
    }

    /// <summary>The commit that a branch, a tag or an abbreviation names.</summary>
    public static string Resolve(string root, string revision)
    {
        var (code, output, _) = Execute(root, "git", ["rev-parse", "--verify", "--quiet", revision + "^{commit}"]);
        return code == 0 ? output.Trim() : throw new UsageException($"This repository has no revision '{revision}'.");
    }

    public static string Git(string folder, params string[] arguments)
    {
        var (code, output, error) = Execute(folder, "git", arguments);
        return code == 0 ? output.Trim() : throw new UsageException($"git {string.Join(' ', arguments)} failed:\n{error}");
    }

    /// <summary>Runs a program to its end, or kills it when the token is canceled.</summary>
    public static (int ExitCode, string Output, string Error) Execute(
        string folder, string program, IReadOnlyList<string> arguments, CancellationToken stop = default)
    {
        var start = new ProcessStartInfo(program, arguments)
        {
            WorkingDirectory = folder,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        using var process = Process.Start(start)!;
        // Both are read at once, because a program waits when it fills the one that nobody reads.
        var output = process.StandardOutput.ReadToEndAsync(CancellationToken.None);
        var error = process.StandardError.ReadToEndAsync(CancellationToken.None);
        try
        {
            process.WaitForExitAsync(stop).GetAwaiter().GetResult();
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            process.WaitForExit();
            throw;
        }
        return (process.ExitCode, output.Result, error.Result);
    }

    private static Build Publish(string name, string folder, string work, string source, string failure, CancellationToken stop)
    {
        Console.WriteLine($"Building {folder}");
        var target = Path.Combine(work, name);
        // Build servers would outlive the build, keep files of the temporary folder open and take time from the measurements.
        string[] arguments =
        [
            "publish", Project, "--configuration", "Release", "--output", target, "--artifacts-path", Path.Combine(work, name + "-build"),
            "-p:RunAnalyzers=false",
            "--disable-build-servers", "--nologo", "--verbosity", "quiet"
        ];
        var (code, output, error) = Execute(folder, "dotnet", arguments, stop);
        return code == 0
            ? new Build(name, Path.Combine(target, "HeuristicLib.Benchmarks.dll"), source)
            : throw new UsageException($"{failure}:\n{Shorten(output + error)}");
    }

    private static string Shorten(string errors)
    {
        var lines = errors.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        return string.Join('\n', lines.Where(line => line.Contains("error", StringComparison.OrdinalIgnoreCase)).Distinct().Take(3));
    }
}
