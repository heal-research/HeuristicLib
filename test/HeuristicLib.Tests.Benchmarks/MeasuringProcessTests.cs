namespace HEAL.HeuristicLib.Tests.Benchmarks;

// Starts the real benchmark program, which lies next to the tests.
public class MeasuringProcessTests
{
    private static readonly Build program = new("base", Path.Combine(AppContext.BaseDirectory, "HeuristicLib.Benchmarks.dll"), "");

    [Fact]
    public void Process_ReturnsItsMeasurement()
    {
        var measurement = Measure("VectorBenchmarks.Add", TimeSpan.FromMinutes(2));

        measurement.Nanoseconds.ShouldBeGreaterThan(0);
        measurement.Results.Exact.ShouldNotBeEmpty();
    }

    [Fact]
    public void ProcessThatFails_IsReportedWithItsMessage()
    {
        Should.Throw<MeasurementException>(() => Measure("Missing.Workload", TimeSpan.FromMinutes(2)))
            .Message.ShouldBe("exit code 2. Unknown workload 'Missing.Workload'.");
    }

    [Fact]
    public void ProcessThatTakesTooLong_IsStopped()
    {
        // No process starts the runtime within a millisecond.
        Should.Throw<MeasurementException>(() => Measure("VectorBenchmarks.Add", TimeSpan.FromMilliseconds(1)))
            .Message.ShouldBe("no result after 0.001 seconds");
    }

    [Fact]
    public void Stop_EndsTheProcessWithoutAFailure()
    {
        using var stop = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        Should.Throw<OperationCanceledException>(
            () => Session.Measure(program, "VectorBenchmarks.Add", dry: true, TimeSpan.FromMinutes(2), stop.Token));
    }

    [Fact]
    public async Task CanceledProgram_IsKilled()
    {
        // The program runs longer than the test waits, so waiting for its end is not enough.
        using var stop = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));
        var run = Task.Run(() => Builds.Execute(".", "git", ["-c", "alias.wait=!sleep 60", "wait"], stop.Token));

        await Should.ThrowAsync<OperationCanceledException>(() => run.WaitAsync(TimeSpan.FromSeconds(30)));
    }

    [Fact]
    public void DryWithoutABase_RunsThisProgram()
    {
        Session.Run(new Options(["dry", "VectorBenchmarks.Add"]), ".", TestContext.Current.CancellationToken).ShouldBe(0);
    }

    private static Measurement Measure(string workload, TimeSpan limit)
    {
        return Session.Measure(program, workload, dry: true, limit, TestContext.Current.CancellationToken);
    }
}
