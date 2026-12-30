using System.Reflection;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Diagnosers;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Loggers;
using BenchmarkDotNet.Running;
using BenchmarkDotNet.Toolchains.InProcess.Emit;
using Perfolizer.Horology;

namespace HEAL.HeuristicLib.Benchmarks;

/// <summary>What one process found: the median time and the allocated bytes of one operation.</summary>
public sealed record Measurement(double Nanoseconds, long? Bytes, string Affinity);

public static class Measuring
{
    public static string[] Names { get; } = [.. All(Job.Dry).Select(Name)];

    private static BenchmarkCase Find(string name, Job job)
    {
        return All(job).SingleOrDefault(benchmark => Name(benchmark) == name) ?? throw new UsageException($"Unknown workload '{name}'.");
    }

    private static IEnumerable<BenchmarkCase> Of(Type type, Job job)
    {
        var config = ManualConfig.CreateEmpty()
            .AddLogger(NullLogger.Instance)
            .AddDiagnoser(MemoryDiagnoser.Default)
            .WithOptions(ConfigOptions.DisableLogFile)
            // The runner starts a process per measurement. BenchmarkDotNet would build and start another one inside it.
            .AddJob(job.WithToolchain(InProcessEmitToolchain.DontLogOutput));
        return BenchmarkConverter.TypeToBenchmarks(type, config).BenchmarksCases;
    }

    private static IEnumerable<BenchmarkCase> All(Job job)
    {
        return typeof(Measuring).Assembly.GetTypes()
            .Where(type => type.GetMethods().Any(method => method.GetCustomAttribute<BenchmarkAttribute>() is not null))
            .OrderBy(type => type.Name, StringComparer.Ordinal)
            .SelectMany(type => Of(type, job));
    }

    private static string Name(BenchmarkCase benchmark)
    {
        var parameters = string.Join(", ", benchmark.Parameters.Items.Select(parameter => $"{parameter.Name}: {parameter.Value}"));
        var name = $"{benchmark.Descriptor.Type.Name}.{benchmark.Descriptor.WorkloadMethod.Name}";
        return parameters.Length == 0 ? name : $"{name}({parameters})";
    }

    public static Measurement Run(string workload)
    {
        // Tiered compilation can leave algorithm runs at twice their steady time after ten warm-up iterations.
        // Give the runtime time to optimize hot methods before collecting the five measured iterations.
        var job = Job.Default.WithLaunchCount(1).WithWarmupCount(60).WithIterationCount(5)
            .WithIterationTime(TimeInterval.FromMilliseconds(100));
        var benchmark = Find(workload, job);
        var summary = BenchmarkRunner.Run(new BenchmarkRunInfo([benchmark], benchmark.Descriptor.Type, benchmark.Config));
        if (summary.Reports is not [{ Success: true, ResultStatistics: { } statistics } report])
            throw new InvalidOperationException($"BenchmarkDotNet failed for {workload}. {string.Join(' ', summary.ValidationErrors)}");
        using var process = System.Diagnostics.Process.GetCurrentProcess();
        var affinity = OperatingSystem.IsWindows() ? $"0x{process.ProcessorAffinity:X}" : "inherited";
        return new Measurement(statistics.Median, report.GcStats.GetBytesAllocatedPerOperation(benchmark), affinity);
    }
}
