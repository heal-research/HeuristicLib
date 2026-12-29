using System.Text.Json;

namespace HEAL.HeuristicLib.Benchmarks;

/// <summary>One call of dry or compare: builds the programs, measures them, reports and cleans up.</summary>
public static class Session
{
    private static readonly TimeSpan longestProcess = TimeSpan.FromMinutes(2);

    /// <param name="options">The parsed options.</param>
    /// <param name="folder">Any folder of the repository.</param>
    /// <param name="stop">Ends the measurement early.</param>
    /// <returns>0 when nothing is slower, 1 when a workload is slower, 2 when a workload failed or the results differ.</returns>
    public static int Run(Options options, string folder, CancellationToken stop)
    {
        var workloads = options.Select(Catalog.Names);
        // Without a base, this program is all that needs to run.
        if (options.Base is not string revision)
            return Dry([new Build("candidate", typeof(Session).Assembly.Location, "")], workloads, stop);
        var root = Builds.Git(folder, "rev-parse", "--show-toplevel");
        var commit = Builds.Resolve(root, revision);
        // The programs lie outside the source tree, so later edits cannot reach them.
        var work = Directory.CreateTempSubdirectory("hlib-benchmarks-").FullName;
        try
        {
            var candidate = Builds.Candidate(root, work, stop);
            var baseline = Builds.Base(root, commit, work, out var notes, stop);
            if (notes.Count > 0)
            {
                var list = Builds.Execute(work, "dotnet", [baseline.Program, "list"], stop).Output;
                var known = list.Split('\n', StringSplitOptions.TrimEntries);
                notes = [.. notes, .. workloads.Except(known).Select(workload => $"The base does not have {workload}.")];
                workloads = [.. workloads.Intersect(known)];
            }
            foreach (var note in notes)
                Console.WriteLine(note);
            if (workloads.Length == 0)
                throw new UsageException("The base has none of these workloads.");
            return options.IsDry
                ? Dry([baseline, candidate], workloads, stop)
                : Compare(options, root, baseline, candidate, notes, workloads, stop);
        }
        finally
        {
            Delete(work);
        }
    }

    /// <summary>Measures a workload in a fresh process, so that no measurement shares compiled code or memory with another.</summary>
    /// <exception cref="MeasurementException">The process failed or took longer than the limit.</exception>
    public static Measurement Measure(Build build, string workload, bool dry, TimeSpan limit, CancellationToken stop)
    {
        string[] arguments = [build.Program, "measure", workload, .. dry ? ["dry"] : (string[])[]];
        using var source = CancellationTokenSource.CreateLinkedTokenSource(stop);
        source.CancelAfter(limit);
        try
        {
            var (code, output, error) = Builds.Execute(Path.GetDirectoryName(build.Program)!, "dotnet", arguments, source.Token);
            return code == 0
                ? JsonSerializer.Deserialize<Measurement>(output)!
                : throw new MeasurementException($"exit code {code}. {error.Trim()}");
        }
        catch (JsonException)
        {
            throw new MeasurementException("it wrote more than its measurement to the console");
        }
        catch (OperationCanceledException)
        {
            stop.ThrowIfCancellationRequested();
            throw new MeasurementException($"no result after {limit.TotalSeconds} seconds");
        }
    }

    private static int Dry(Build[] builds, string[] workloads, CancellationToken stop)
    {
        var comparison = new Comparison(
            builds, (build, workload) => Measure(build, workload, dry: true, longestProcess, stop), TextWriter.Null);
        var different = comparison.Check(workloads, stop);
        Console.WriteLine($"{workloads.Length - comparison.Failures.Count} of {workloads.Length} workloads run.");
        foreach (var workload in different)
            Console.WriteLine($"{workload} gives different results in the two versions.");
        return comparison.Failures.Count > 0 || different.Length > 0 ? 2 : 0;
    }

    private static int Compare(
        Options options, string root, Build baseline, Build candidate, IReadOnlyList<string> notes, string[] workloads,
        CancellationToken stop)
    {
        var output = Path.Combine(root, "artifacts", "benchmarks", DateTime.Now.ToString("yyyyMMdd-HHmmss"));
        Directory.CreateDirectory(output);
        // Both are inherited by the measuring processes. Set after the builds, which may use every core.
        FastCores.Use();
        // The runtime otherwise waits for a quiet moment before it recompiles hot code, which in some processes comes too late.
        Environment.SetEnvironmentVariable("DOTNET_TC_CallCountingDelayMs", "0");
        using var lines = new StreamWriter(Path.Combine(output, "measurements.jsonl")) { AutoFlush = true };
        var comparison = new Comparison(
            [baseline, candidate], (build, workload) => Measure(build, workload, dry: false, longestProcess, stop), lines);
        var results = comparison.Run(workloads, options.Threshold);

        var report = Report.Write(options, baseline, candidate, notes, comparison, results);
        File.WriteAllText(Path.Combine(output, "report.md"), report);
        Console.WriteLine($"\n{report}\nWritten to {output}");
        if (comparison.Failures.Count > 0 || results.Any(result => result.Verdict == Verdict.DifferentResults))
            return 2;
        return results.Any(result => result.Verdict == Verdict.Slower) ? 1 : 0;
    }

    private static void Delete(string work)
    {
        try
        {
            Directory.Delete(work, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // A finished comparison matters more than a leftover folder.
            Console.WriteLine($"Delete {work} yourself: {exception.Message}");
        }
    }
}
