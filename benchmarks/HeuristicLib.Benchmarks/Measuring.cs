using System.Diagnostics;
using System.Linq.Expressions;
using System.Reflection;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Diagnosers;
using BenchmarkDotNet.Engines;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Loggers;
using BenchmarkDotNet.Reports;
using BenchmarkDotNet.Running;
using BenchmarkDotNet.Toolchains.InProcess.Emit;
using HEAL.HeuristicLib.Benchmarks.Workloads;
using Perfolizer.Horology;

namespace HEAL.HeuristicLib.Benchmarks;

/// <summary>What one process found: the median time and the allocated bytes of one operation, and what the workload computed.</summary>
public sealed record Measurement(double Nanoseconds, long Bytes, ResultDigest Results);

public static class Catalog
{
    public static string[] Names { get; } = [.. All(Job.Dry).Select(Name)];

    public static BenchmarkCase Find(string name, Job job)
    {
        return All(job).SingleOrDefault(benchmark => Name(benchmark) == name) ?? throw new UsageException($"Unknown workload '{name}'.");
    }

    public static IEnumerable<BenchmarkCase> Of(Type type, Job job)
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
        return typeof(Catalog).Assembly.GetTypes()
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
}

public static class Measuring
{
    /// <summary>One second of warm-up, then five iterations of 100 ms after the two that BenchmarkDotNet adds.</summary>
    public static Job Job { get; } = BenchmarkDotNet.Jobs.Job.Default.WithLaunchCount(1).WithWarmupCount(2).WithIterationCount(5)
        .WithIterationTime(TimeInterval.FromMilliseconds(100));

    public static Measurement Measure(string workload, bool dry)
    {
        // Only Windows allows this without extra rights.
        if (OperatingSystem.IsWindows())
            Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.High;
        return Measure(Catalog.Find(workload, dry ? BenchmarkDotNet.Jobs.Job.Dry : Job), TimeSpan.FromSeconds(dry ? 0 : 1));
    }

    public static Measurement Measure(BenchmarkCase benchmark, TimeSpan warmup)
    {
        var invoke = Prepare(benchmark);
        WarmUp(invoke, warmup);
        var summary = BenchmarkRunner.Run(new BenchmarkRunInfo([benchmark], benchmark.Descriptor.Type, benchmark.Config));
        if (summary.Reports is not [{ Success: true } report])
            throw new InvalidOperationException($"BenchmarkDotNet failed: {string.Join(' ', summary.ValidationErrors)}");
        var times = report.AllMeasurements.Where(measurement => measurement.Is(IterationMode.Workload, IterationStage.Actual))
            .Select(measurement => measurement.Nanoseconds / measurement.Operations);
        // Hashed only now, so that it cannot influence the times.
        return new Measurement(
            Statistics.Median(times), report.GcStats.GetBytesAllocatedPerOperation(benchmark) ?? 0, Digest(benchmark, invoke));
    }

    /// <summary>Hashes what a first invocation computes, and checks that an invocation after the warm-up computes the same.</summary>
    public static ResultDigest Digest(BenchmarkCase benchmark, Func<object?> warmedUp)
    {
        var first = ResultDigest.Of(Prepare(benchmark)());
        if (first.Rounded != ResultDigest.Of(warmedUp()).Rounded)
            throw new InvalidOperationException("Invocations of the workload compute different results, so they are not the same work.");
        return first;
    }

    /// <summary>A call of the workload on a new instance of its class, after its setup.</summary>
    public static Func<object?> Prepare(BenchmarkCase benchmark)
    {
        var instance = Activator.CreateInstance(benchmark.Descriptor.Type)!;
        foreach (var parameter in benchmark.Parameters.Items)
            benchmark.Descriptor.Type.GetProperty(parameter.Name)!.SetValue(instance, parameter.Value);
        benchmark.Descriptor.GlobalSetupMethod?.Invoke(instance, null);
        var call = Expression.Call(Expression.Constant(instance), benchmark.Descriptor.WorkloadMethod);
        return Expression.Lambda<Func<object?>>(Expression.Convert(call, typeof(object))).Compile();
    }

    /// <summary>
    /// Runs the workload for a fixed time before BenchmarkDotNet chooses its number of invocations. The runtime compiles hot code
    /// several times while a program runs. A genetic algorithm was steady for a second at 2.4 times its final time, so steady
    /// iterations do not prove that the code is ready.
    /// </summary>
    private static void WarmUp(Func<object?> invoke, TimeSpan duration)
    {
        // At least once: an exception of the workload surfaces here with its own message, which BenchmarkDotNet would swallow.
        var watch = Stopwatch.StartNew();
        do
            _ = invoke();
        while (watch.Elapsed < duration);
    }
}
