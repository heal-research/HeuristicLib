using System.Diagnostics;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Running;

namespace HEAL.HeuristicLib.Tests.Benchmarks;

// BenchmarkDotNet counts the allocations of the whole process, so no other test may run beside these.
[CollectionDefinition(nameof(MeasuringTests), DisableParallelization = true)]
public sealed class MeasuringCollection;

[Collection(nameof(MeasuringTests))]
public class MeasuringTests
{
    private const int Operations = 1000;

    [Fact]
    public void TimeAndBytes_ArePerOperation()
    {
        var measurement = Measuring.Measure(Only(typeof(KnownWorkload), Measuring.Job), TimeSpan.Zero);

        // 2 ms for 1000 operations are at least 2 µs each. The upper bound leaves room for a busy machine.
        measurement.Nanoseconds.ShouldBeInRange(2_000, 200_000);
        // An array of bytes has 24 bytes more than its elements in a 64-bit process. The outer array adds 8 per operation and 24 once.
        measurement.Bytes.ShouldBeInRange(1000 + 24 + 8, 1000 + 24 + 8 + 1);
        measurement.Results.ShouldBe(ResultDigest.Of("done"));
    }

    [Fact]
    public void WarmUp_RunsTheWorkloadBeforeTheMeasurement()
    {
        var warmup = TimeSpan.FromMilliseconds(500);

        Measuring.Measure(Only(typeof(TracedWorkload), Job.Dry), warmup);

        // One instance warms up, one is measured, and one gives the digest.
        TracedWorkload.Setups.Count.ShouldBe(3);
        Stopwatch.GetElapsedTime(TracedWorkload.Setups[0], TracedWorkload.Setups[1]).ShouldBeGreaterThanOrEqualTo(warmup);
    }

    [Fact]
    public void WorkloadThatDoesOtherWorkInLaterCalls_IsRejected()
    {
        var drifting = Only(typeof(DriftingWorkload), Job.Dry);
        var invoke = Measuring.Prepare(drifting);
        invoke();

        Should.Throw<InvalidOperationException>(() => Measuring.Digest(drifting, invoke)).Message.ShouldContain("different results");
    }

    private static BenchmarkCase Only(Type type, Job job)
    {
        return Catalog.Of(type, job).ShouldHaveSingleItem();
    }

    public class KnownWorkload
    {
        // Public, so that the compiler cannot remove the allocations.
        public byte[][] Allocated { get; private set; } = [];

        [Benchmark(OperationsPerInvoke = Operations)]
        public string SpinAndAllocate()
        {
            var start = Stopwatch.GetTimestamp();
            Allocated = [.. Enumerable.Range(0, Operations).Select(_ => new byte[1000])];
            while (Stopwatch.GetElapsedTime(start) < TimeSpan.FromMilliseconds(2))
                Thread.SpinWait(10);
            return "done";
        }
    }

    public class TracedWorkload
    {
        public static List<long> Setups { get; } = [];

        [GlobalSetup]
        public void Setup()
        {
            Setups.Add(Stopwatch.GetTimestamp());
        }

        [Benchmark]
        public int Run()
        {
            return 1;
        }
    }

    public class DriftingWorkload
    {
        private readonly IRandomNumberGenerator random = RandomNumberGenerator.Create(42);

        [Benchmark]
        public double Draw()
        {
            return random.NextDouble();
        }
    }
}
