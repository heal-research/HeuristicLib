using System.Diagnostics;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace HEAL.HeuristicLib.Benchmarks;

/// <summary>A published benchmark program. Source says what it was built from.</summary>
public sealed record Build(string Name, string Program, string Source);

public static class Builds
{
    public const string Project = "benchmarks/HeuristicLib.Benchmarks";

    private static readonly Regex workloadError =
        new(@"Workloads[\\/](\w+\.cs)\(\d+,\d+\): error CS", RegexOptions.None, TimeSpan.FromSeconds(10));

    public static Build Candidate(string root, string work, CancellationToken stop)
    {
        // Read before building, because a later commit is not what was measured.
        var source = Git(root, "rev-parse", "HEAD")[..9];
        if (Git(root, "status", "--porcelain").Length > 0)
            source += " with uncommitted changes";
        var program = Path.Combine(work, "candidate");
        return Publish(root, program, stop) is string errors
            ? throw new UsageException($"The working tree does not build:\n{Shorten(errors)}")
            : new Build("candidate", Path.Combine(program, "HeuristicLib.Benchmarks.dll"), source);
    }

    /// <summary>
    /// Builds a commit with the candidate's benchmark project, so that an edited workload cannot look like a slower library.
    /// A workload file that does not compile against the commit is replaced by the commit's own version, or left out.
    /// </summary>
    public static Build Base(string root, string commit, string work, out IReadOnlyList<string> notes, CancellationToken stop)
    {
        // An export instead of a Git worktree, which would stay registered in the repository when the runner is killed.
        var archive = Path.Combine(work, "base.zip");
        var source = Path.Combine(work, "source");
        Git(root, "archive", "--format=zip", $"--output={archive}", commit);
        ZipFile.ExtractToDirectory(archive, source);

        var project = Path.Combine(source, Project);
        var own = Path.Combine(work, "own");
        if (Directory.Exists(project))
            Directory.Move(project, own);
        // Git otherwise writes names with special characters as escape sequences.
        string[] list = ["-c", "core.quotePath=false", "ls-files", "--cached", "--others", "--exclude-standard", "--", Project];
        var files = Git(root, list).Split('\n');
        foreach (var file in files.Where(file => File.Exists(Path.Combine(root, file))))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(source, file))!);
            File.Copy(Path.Combine(root, file), Path.Combine(source, file));
        }

        var program = Path.Combine(work, "base");
        var replaced = new SortedDictionary<string, string>();
        while (Publish(source, program, stop) is string errors)
        {
            string[] broken = [.. workloadError.Matches(errors).Select(match => match.Groups[1].Value).Distinct()];
            if (broken.Length == 0)
                throw new UsageException($"The base {commit[..9]} does not build:\n{Shorten(errors)}");
            Console.WriteLine($"Building the base again without the candidate's {string.Join(", ", broken)}:\n{Shorten(errors)}");
            foreach (var file in broken)
            {
                var target = Path.Combine(project, "Workloads", file);
                var original = Path.Combine(own, "Workloads", file);
                File.Delete(target);
                var hasOriginal = File.Exists(original);
                if (hasOriginal)
                    File.Move(original, target);
                var remedy = hasOriginal ? "uses its own version" : "goes without it";
                replaced[file] = $"{file} does not compile against the base, which {remedy}.";
            }
        }
        notes = [.. replaced.Values];
        return new Build("base", Path.Combine(program, "HeuristicLib.Benchmarks.dll"), commit[..9]);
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

    // Returns the output of a build that fails, and null for one that succeeds.
    private static string? Publish(string source, string target, CancellationToken stop)
    {
        Console.WriteLine($"Building {source}");
        // Build servers would outlive the build, keep files of the temporary folder open and take time from the measurements.
        string[] arguments =
        [
            "publish", Project, "--configuration", "Release", "--output", target, "-p:RunAnalyzers=false",
            "--disable-build-servers", "--nologo", "--verbosity", "quiet"
        ];
        var (code, output, error) = Execute(source, "dotnet", arguments, stop);
        return code == 0 ? null : output + error;
    }

    private static string Shorten(string errors)
    {
        var lines = errors.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        return string.Join('\n', lines.Where(line => line.Contains("error", StringComparison.OrdinalIgnoreCase)).Distinct().Take(3));
    }
}
