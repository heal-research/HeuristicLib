using System.Diagnostics;
using System.Diagnostics.Metrics;
using Microsoft.EntityFrameworkCore;

namespace HEAL.HeuristicLib.Server;

/// <summary>The measurements for monitoring systems. Any collector for OpenTelemetry can receive them.</summary>
public sealed class ServerMetrics : IDisposable
{
    public const string Name = "HEAL.HeuristicLib.Server";

    private readonly Meter meter = new(Name);
    private readonly Counter<long> finished;
    private readonly Histogram<double> waiting;
    private readonly Histogram<double> executing;

    // The measurements are read between two checks, so they must not wait for the database.
    private Dictionary<(string Project, RunStatus Status), int> open = [];

    public ServerMetrics()
    {
        var buckets = new InstrumentAdvice<double> { HistogramBucketBoundaries = [1, 5, 15, 60, 300, 900, 3600, 4 * 3600, 24 * 3600, 7 * 24 * 3600] };
        finished = meter.CreateCounter<long>("heuristiclib.runs.finished", "{run}", "Runs that reached a final status.");
        waiting = meter.CreateHistogram("heuristiclib.runs.waiting", "s", "The time that a run waited for its program.", advice: buckets);
        executing = meter.CreateHistogram("heuristiclib.runs.execution", "s", "The time from the start of the last program to the end of a run.", advice: buckets);
        meter.CreateObservableGauge("heuristiclib.runs.open",
            () => open.Select(count => new Measurement<int>(count.Value, new TagList { { "project", count.Key.Project }, { "status", Text(count.Key.Status) } })),
            "{run}", "Unfinished runs. Every replica reports all of them.");
    }

    public void Started(StoredRun run, DateTime now)
    {
        // A program that the platform replaced by itself did not make the run wait.
        if (run.Status == RunStatus.Queued)
            waiting.Record((now - run.Queued).TotalSeconds, new TagList { { "project", run.Project } });
    }

    public void Finished(StoredRun run)
    {
        finished.Add(1, new TagList { { "project", run.Project }, { "status", Text(run.Status) } });
        if (run.Started is DateTime started && run.Finished is DateTime end)
            executing.Record((end - started).TotalSeconds, new TagList { { "project", run.Project }, { "status", Text(run.Status) } });
    }

    public async Task CountOpenAsync(RunDatabase database, CancellationToken cancellationToken)
    {
        var counts = await database.Runs
            .Where(run => run.Status == RunStatus.Queued || run.Status == RunStatus.Running)
            .GroupBy(run => new { run.Project, run.Status })
            .Select(group => new { group.Key.Project, group.Key.Status, Count = group.Count() })
            .ToListAsync(cancellationToken);
        // Keeps a combination that has no runs any more, so that the chart falls to zero.
        var next = open.Keys.ToDictionary(key => key, _ => 0);
        foreach (var count in counts)
            next[(count.Project, count.Status)] = count.Count;
        open = next;
    }

    public void Dispose() => meter.Dispose();

    private static string Text(RunStatus status) => status.ToString().ToLowerInvariant();
}
