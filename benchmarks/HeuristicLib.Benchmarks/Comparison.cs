using System.Text.Json;

namespace HEAL.HeuristicLib.Benchmarks;

public static class Comparison
{
    public static int Run(CompareOptions options, string command, string folder, CancellationToken stop)
    {
        var root = Builds.Git(folder, "rev-parse", "--show-toplevel");
        var commit = Builds.Resolve(root, options.Base);
        var work = Directory.CreateTempSubdirectory("hlib-benchmarks-").FullName;
        try
        {
            var candidate = Builds.Candidate(root, work, stop);
            var baseline = Builds.Base(root, commit, work, stop);
            var (code, catalog, error) = Builds.Execute(work, "dotnet", [candidate.Program, "catalog"], stop);
            if (code != 0)
                throw new UsageException($"Cannot list benchmarks. {error}");
            var workloads = options.Select(JsonSerializer.Deserialize<string[]>(catalog)!);
            var affinity = FastCores.Pin(options.UseFastCores);
            var output = Path.Combine(root, "artifacts", "benchmarks", DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            Directory.CreateDirectory(output);
            using var report = new StreamWriter(Path.Combine(output, "report.md")) { AutoFlush = true };
            using var samples = new StreamWriter(Path.Combine(output, "measurements.jsonl")) { AutoFlush = true };

            void Write(string line)
            {
                Console.WriteLine(line);
                report.WriteLine(line);
            }

            Console.WriteLine(output);
            Write($"`{command}`");
            Write($"\nBase {baseline.Source}, candidate {candidate.Source}, {options.Rounds} rounds, affinity {affinity}.");
            Write($"Runtime {Environment.Version}, {Environment.OSVersion}, threshold {options.Threshold:P2}.\n");
            Write("| Workload | Base ns | Candidate ns | Ratio (95% interval) | Bytes/op | Verdict |");
            Write("| --- | ---: | ---: | --- | --- | --- |");
            var slower = false;
            foreach (var workload in workloads)
            {
                var before = new List<Measurement>();
                var after = new List<Measurement>();
                for (var round = 1; round <= options.Rounds; round++)
                {
                    // Reverse the order each round to share drift between the two builds.
                    foreach (var build in round % 2 == 1 ? new[] { baseline, candidate } : new[] { candidate, baseline })
                    {
                        var value = Measure(build, workload, stop);
                        if (affinity != "inherited" && value.Affinity != affinity)
                            throw new UsageException($"Expected affinity {affinity}, got {value.Affinity}.");
                        samples.WriteLine(JsonSerializer.Serialize(new { build.Name, workload, round, value }));
                        (build == baseline ? before : after).Add(value);
                    }
                }
                double[] first = [.. before.Select(m => m.Nanoseconds)];
                double[] second = [.. after.Select(m => m.Nanoseconds)];
                var ratio = Statistics.Compare(first, second);
                var verdict = Statistics.Judge(ratio, options.Threshold);
                slower |= verdict == Verdict.Slower;
                Write($"| {workload} | {Statistics.Median(first):F2} | {Statistics.Median(second):F2} | " +
                    $"{ratio.Estimate:F3} ({ratio.Low:F3} to {ratio.High:F3}) | {Bytes(before)} to {Bytes(after)} | {verdict} |");
            }
            return slower ? 1 : 0;
        }
        finally
        {
            try
            {
                Directory.Delete(work, recursive: true);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // A locked file must not replace the comparison's exit code or the original failure.
                Console.Error.WriteLine($"Could not remove temporary benchmark directory '{work}'. {error.Message}");
            }
        }
    }

    private static string Bytes(List<Measurement> values)
    {
        return values.Any(m => m.Bytes is null) ? "?" : Statistics.Median(values.Select(m => (double)m.Bytes!.Value)).ToString();
    }

    private static Measurement Measure(Build build, string workload, CancellationToken stop)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(stop);
        limit.CancelAfter(TimeSpan.FromMinutes(10));
        try
        {
            var (code, output, error) = Builds.Execute(
                Path.GetDirectoryName(build.Program)!, "dotnet", [build.Program, "measure", workload], limit.Token);
            if (code == 0 && JsonSerializer.Deserialize<Measurement>(output) is { Nanoseconds: > 0 } value)
                return value;
            throw new UsageException($"{build.Name} failed to measure {workload}. {error}");
        }
        catch (OperationCanceledException) when (!stop.IsCancellationRequested)
        {
            throw new UsageException($"{build.Name} timed out measuring {workload}.");
        }
        catch (JsonException)
        {
            throw new UsageException($"{build.Name} wrote invalid output measuring {workload}.");
        }
    }
}
