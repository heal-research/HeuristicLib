using System.Diagnostics;
using System.Globalization;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;

namespace HEAL.HeuristicLib.Samples.RestApi;

/// <summary>A run that belongs to the host. It continues while no client watches it.</summary>
/// <remarks>
/// The host is the only reader of the run's stream. Clients read the status and the recorded results instead, so any number
/// of them can follow the run without slowing it.
/// </remarks>
public sealed class HostedRun
{
    private readonly Lock sync = new();
    private readonly AlgorithmRun<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem, PopulationState<RealVector>> run;
    private readonly RunRequest request;
    private readonly int seed;
    private readonly SemaphoreSlim slots;
    private readonly TimeSpan executionTime;
    private readonly Stopwatch executing = new();

    // Never disposed, because a client can cancel at any time. Each execution stops its timer.
#pragma warning disable S2930
    private readonly CancellationTokenSource abort = new();
#pragma warning restore S2930

    private RunStatus status = RunStatus.Queued;
    private string? message;
    private bool pauseRequested;
    private bool cancelRequested;

    // Whether a task waits for a slot. A queued run that is paused and resumed keeps its place in the queue.
    private bool waiting;

    public HostedRun(
        RunRequest request,
        IAlgorithm<RealVector, PopulationState<RealVector>> algorithm,
        TestFunctionProblem problem,
        SemaphoreSlim slots,
        TimeSpan executionTime)
    {
        this.request = request;
        this.slots = slots;
        this.executionTime = executionTime;
        seed = request.Seed ?? System.Random.Shared.Next();
        (run, Results) = RecordedResults.Attach(algorithm, problem.Objective.Directions[0], substitutions =>
            algorithm.CreateRun(problem, RandomNumberGenerator.Create(seed), substitutions, cancellationToken: abort.Token));
    }

    public Guid Id { get; } = Guid.CreateVersion7();

    public RecordedResults Results { get; }

    public RunInfo Info
    {
        get
        {
            lock (sync)
                return new RunInfo(Id, status, message, request.Problem, seed, request.Configuration);
        }
    }

    public bool IsFinished
    {
        get
        {
            lock (sync)
                return IsFinal(status);
        }
    }

    public static bool IsFinal(RunStatus status) => status is RunStatus.Completed or RunStatus.Canceled or RunStatus.Failed;

    /// <summary>Queues the run, or continues a paused one. Withdraws a pause that has not taken effect yet.</summary>
    /// <returns>False when the run has finished.</returns>
    public bool Start()
    {
        lock (sync)
        {
            if (IsFinal(status))
                return false;
            pauseRequested = false;
            if (status == RunStatus.Paused)
                status = RunStatus.Queued;
            if (status == RunStatus.Queued && !waiting)
            {
                waiting = true;
                _ = Task.Run(ExecuteAsync, CancellationToken.None);
            }
            return true;
        }
    }

    /// <summary>Pauses a queued run at once and a running one after the iteration in progress.</summary>
    /// <returns>False when the run has finished.</returns>
    public bool Pause()
    {
        lock (sync)
        {
            if (IsFinal(status))
                return false;
            if (status == RunStatus.Queued)
                status = RunStatus.Paused;
            else if (status == RunStatus.Running)
                pauseRequested = true;
            return true;
        }
    }

    /// <summary>Aborts the run, also in the middle of an iteration. Its results so far stay readable.</summary>
    /// <returns>False when the run has finished.</returns>
    public bool Cancel()
    {
        lock (sync)
        {
            if (IsFinal(status))
                return false;
            cancelRequested = true;
            if (status != RunStatus.Running)
                status = RunStatus.Canceled;
        }

        // Outside the lock, because cancellation runs the callbacks of operators and problems.
        abort.Cancel();
        return true;
    }

    private async Task ExecuteAsync()
    {
        await slots.WaitAsync(CancellationToken.None);
        try
        {
            if (!TryBegin())
                return;

            var (result, reason) = await ExecuteUntilPausedAsync();
            End(result, reason);
        }
        finally
        {
            slots.Release();
        }
    }

    private bool TryBegin()
    {
        lock (sync)
        {
            waiting = false;
            if (status != RunStatus.Queued)
                return false;
            status = RunStatus.Running;
            executing.Start();
            return true;
        }
    }

    private void End(RunStatus result, string? reason)
    {
        lock (sync)
        {
            executing.Stop();
            // A request can arrive after the run has left its stream to pause.
            (status, message) = result == RunStatus.Paused && cancelRequested ? (RunStatus.Canceled, null) : (result, reason);
            if (status == RunStatus.Paused && !pauseRequested)
                Start();
        }
    }

    private async Task<(RunStatus Status, string? Message)> ExecuteUntilPausedAsync()
    {
        var remaining = executionTime - executing.Elapsed;
        abort.CancelAfter(remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero);
        try
        {
            // Reads states until one arrives after a pause request. Leaving the stream then pauses the run, and a new stream
            // continues it.
            await run.Stream().FirstOrDefaultAsync(_ => PauseRequested, CancellationToken.None);

            return run.LifecycleState switch
            {
                RunLifecycleState.Completed => (RunStatus.Completed, null),
                RunLifecycleState.Canceled => Canceled(),
                _ => (RunStatus.Paused, null)
            };
        }
        catch (OperationCanceledException) when (abort.IsCancellationRequested)
        {
            return Canceled();
        }
        catch (Exception exception)
        {
            return (RunStatus.Failed, exception.Message);
        }
        finally
        {
            abort.CancelAfter(Timeout.InfiniteTimeSpan);
        }
    }

    private bool PauseRequested
    {
        get
        {
            lock (sync)
                return pauseRequested;
        }
    }

    private (RunStatus Status, string? Message) Canceled()
    {
        lock (sync)
            return (RunStatus.Canceled, cancelRequested ? null : string.Create(CultureInfo.InvariantCulture, $"The run reached the host's limit of {executionTime.TotalSeconds} seconds."));
    }
}
