using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;



namespace HEAL.HeuristicLib.Samples.RestApi;

/// <summary>Keeps the host's runs in memory and decides how many of them execute at once.</summary>
public sealed class RunStore(RunLimits limits) : IDisposable
{
    private readonly Lock sync = new();
    private readonly SemaphoreSlim slots = new(limits.ParallelRuns);

    // In the order of submission.
    private readonly List<HostedRun> runs = [];

    public ValueArray<HostedRun> All
    {
        get
        {
            lock (sync)
                return [.. runs];
        }
    }

    public HostedRun? Find(Guid id)
    {
        lock (sync)
            return runs.Find(run => run.Id == id);
    }

    /// <summary>Stores a run and queues it.</summary>
    /// <returns>Null when the store is full of unfinished runs.</returns>
    public HostedRun? Submit(RunRequest request, IAlgorithm<RealVector, PopulationState<RealVector>> algorithm, TestFunctionProblem problem)
    {
        var run = new HostedRun(request, algorithm, problem, slots, limits.ExecutionTime);
        lock (sync)
        {
            if (runs.Count >= limits.StoredRuns)
            {
                var oldest = runs.Find(stored => stored.IsFinished);
                if (oldest is null)
                    return null;
                runs.Remove(oldest);
            }
            runs.Add(run);
        }

        run.Start();
        return run;
    }

    public bool Remove(Guid id)
    {
        HostedRun? run;
        lock (sync)
        {
            run = runs.Find(stored => stored.Id == id);
            if (run is null)
                return false;
            runs.Remove(run);
        }

        run.Cancel();
        return true;
    }

    /// <summary>Cancels every run when the server stops.</summary>
    public void Dispose()
    {
        foreach (var run in All)
            run.Cancel();
    }
}
