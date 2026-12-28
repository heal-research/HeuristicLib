using System.Runtime.CompilerServices;

namespace HEAL.HeuristicLib;

/// <summary>Executes one run in the background and lets any number of callers control and observe it.</summary>
/// <remarks>
/// The run continues when its observers leave. Its last state can be read at any time, and so can every result that supports
/// reads during execution. Control the run only through the session: a caller who reads the stream of the run, or of an
/// experiment's trial, takes it away from the session, which can then end as <see cref="RunLifecycleState.Failed"/>. All
/// members can be called from any thread. A session needs no disposal. Cancel a paused run that is no longer needed, because
/// only that lets its algorithm clean up.
/// </remarks>
public abstract class RunSession
{
    // Guards the fields. No code of an operator, an observer or a caller runs while it is held. PauseRun is the only call into
    // the run. It just sets a flag under the run's own lock, and nothing calls the session while that lock is held.
    private readonly Lock sync = new();

    // Passed to the run.
#pragma warning disable S2930 // a caller can cancel at any time, and there is no timer or link to release
    private readonly CancellationTokenSource cancellation = new();
#pragma warning restore S2930

    private RunLifecycleState state = RunLifecycleState.Ready;
    private Exception? failure;
    private bool pauseRequested;

    // The callbacks that operators and problems registered on the token. Null until a caller cancels.
    private Task? cancellationCallbacks;

    // Counts the changes, so that an observer knows whether it has seen the newest one.
    private long version = 1;

    // Wakes everyone who waits for the next change. It knows no observers, so none has to unsubscribe. Null while nobody waits.
    private TaskCompletionSource? nextChange;

    private protected RunSession()
    {
    }

    /// <summary>Creates a session for an algorithm run.</summary>
    /// <param name="createRun">
    /// Creates a new run with the token that <see cref="Cancel"/> cancels. To cancel for another reason too, such as a
    /// shutdown, call <see cref="Cancel"/> then. A token linked to both would cancel the run without the session.
    /// </param>
    /// <param name="initialState">An optional state that the run starts from.</param>
    public static RunSession<AlgorithmRun<TCandidate, TSearchSpace, TProblem, TSearchState>>
        Create<TCandidate, TSearchSpace, TProblem, TSearchState>(
            Func<CancellationToken, AlgorithmRun<TCandidate, TSearchSpace, TProblem, TSearchState>> createRun,
            TSearchState? initialState = null)
        where TSearchSpace : class, ISearchSpace<TCandidate>
        where TProblem : class, IProblem<TCandidate, TSearchSpace>
        where TSearchState : class, ISearchState
    {
        return new AlgorithmRunSession<TCandidate, TSearchSpace, TProblem, TSearchState>(createRun, initialState);
    }

    /// <summary>The current status. <see cref="Follow"/> reports its changes.</summary>
    public RunStatus Status
    {
        get
        {
            lock (sync)
                return ReadStatus();
        }
    }

    /// <summary>Starts the run, continues a paused one or withdraws a pause that has not taken effect yet.</summary>
    /// <returns>False when the run has ended or was canceled. True otherwise, also when it was running already.</returns>
    public bool Start()
    {
        lock (sync)
        {
            if (ReadStatus() is { HasEnded: true } or { CancelRequested: true })
                return false;

            if (state != RunLifecycleState.Running)
            {
                Execute();
                Announce();
            }
            else if (pauseRequested)
            {
                // The run may already follow the request. ExecuteAsync then continues it.
                pauseRequested = false;
                Announce();
            }

            return true;
        }
    }

    /// <summary>Asks a running run to pause after the iteration in progress. Has no effect on a run that is not running.</summary>
    /// <remarks>
    /// An algorithm run that starts or continues from a pause computes at least one iteration, also when the request follows at
    /// once. When the pause came during the last iteration, the run then completes without another one.
    /// </remarks>
    /// <returns>False when the run has ended or was canceled. True otherwise.</returns>
    public bool RequestPause()
    {
        lock (sync)
        {
            if (ReadStatus() is { HasEnded: true } or { CancelRequested: true })
                return false;
            if (state != RunLifecycleState.Running || pauseRequested)
                return true;

            pauseRequested = true;
            // Under the lock, so that it cannot come after a later caller's withdrawal. The run would then pause for nothing.
            PauseRun();
            Announce();
            return true;
        }
    }

    /// <summary>Aborts the run, also in the middle of an iteration. Its last state and results stay readable.</summary>
    /// <remarks>
    /// Returns at once. The run ends when its operators have reacted to the token, and an operator that ignores the token keeps
    /// it <see cref="RunLifecycleState.Running"/>. The run can still end as <see cref="RunLifecycleState.Completed"/> when it was
    /// about to, and as <see cref="RunLifecycleState.Failed"/> when an operator turns the cancellation into another exception or
    /// when a run that never started cannot be built.
    /// </remarks>
    /// <returns>False when the run has ended. True otherwise, also when it was canceled before.</returns>
    public bool Cancel()
    {
        lock (sync)
        {
            if (ReadStatus().HasEnded)
                return false;
            if (cancellationCallbacks is not null)
                return true;

            // Sets the token at once and runs the callbacks on the thread pool.
            cancellationCallbacks = cancellation.CancelAsync();
            pauseRequested = false;
            // A run that is not running has to be read once more, because only that ends it and disposes its iterator. A run that
            // computes ahead stops at once, also when it was created without the token.
            if (state != RunLifecycleState.Running)
                Execute();
            else
                PauseRun();
            Announce();
            return true;
        }
    }

    /// <summary>Yields the current status, then the newest one after each change, and ends with the final status.</summary>
    /// <remarks>
    /// A change is a new search state or a new status. Read the last state and the results from the run. They are at least as
    /// new as the status. Each observer reads at its own pace, and a slow one misses the changes in between. Attach an
    /// analyzer for a complete history. A pause does not end the loop, and a failed or canceled run ends it normally.
    /// <para>
    /// Leave the loop or cancel its token to stop observing. Neither affects the run. To wait for the end, use
    /// <c>await session.Follow().LastAsync()</c>. It also returns the final status when the run has already ended.
    /// </para>
    /// </remarks>
    /// <param name="cancellationToken">
    /// Ends this loop with an <see cref="OperationCanceledException"/>, such as when a connection closes.
    /// </param>
    public async IAsyncEnumerable<RunStatus> Follow([EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var seen = 0L;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            RunStatus status = default;
            Task? next = null;
            lock (sync)
            {
                if (seen == version)
                {
                    nextChange ??= new(TaskCreationOptions.RunContinuationsAsynchronously);
                    next = nextChange.Task;
                }
                else
                {
                    seen = version;
                    status = ReadStatus();
                }
            }

            if (next is not null)
            {
                await next.WaitAsync(cancellationToken).ConfigureAwait(false);
                continue;
            }

            yield return status;
            if (status.HasEnded)
                yield break;
        }
    }

    private protected CancellationToken CancellationToken => cancellation.Token;

    // The state of the run itself. It can already be paused or ended while the session still shows it as running.
    private protected abstract RunLifecycleState RunState { get; }

    // Reads the run's stream until it ends. The reader leaves it for a pause and enumerates it with the session's token, so that
    // a cancellation starts no further iteration, also when the run was created without the token.
    private protected abstract Task ReadRunAsync();

    // Asks a run that computes ahead of its reader to start no further iteration. Called while sync is held.
    private protected virtual void PauseRun()
    {
    }

    private protected bool PauseRequested
    {
        get
        {
            lock (sync)
                return pauseRequested;
        }
    }

    private protected void AnnounceState()
    {
        lock (sync)
            Announce();
    }

    // Called while sync is held, as ReadStatus and Execute are.
    private void Announce()
    {
        version++;
        nextChange?.SetResult();
        nextChange = null;
    }

    private RunStatus ReadStatus() => new(state, pauseRequested, cancellationCallbacks is not null, failure);

    private void Execute()
    {
        state = RunLifecycleState.Running;
        // On the pool, so that no work of the run happens on the caller's thread. Without the caller's execution context,
        // because the run outlives the request that started it and must not depend on who that was.
        ThreadPool.UnsafeQueueUserWorkItem(static session => _ = session.ExecuteAsync(), this, preferLocal: false);
    }

    private async Task ExecuteAsync()
    {
        // As long as nothing was read, the run rests.
        var result = RunLifecycleState.Paused;
        Exception? exception = null;
        while (!Status.CancelRequested)
        {
            (result, exception) = await ReadUntilStreamEndsAsync().ConfigureAwait(false);
            lock (sync)
            {
                // Without a request, a caller has withdrawn the pause that the run followed.
                if (cancellationCallbacks is not null || (result == RunLifecycleState.Paused && !pauseRequested))
                    continue;
                Leave(result, exception);
                return;
            }
        }

        // The callbacks are code of the run too, so the run has not ended before they have. Nothing else can change meanwhile,
        // because every request is refused now. An exception in a callback belongs to the operator that registered it.
        await cancellationCallbacks!.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        // Reading a resting run once more ends it and disposes its iterator. Not before the callbacks, because one of them
        // cancels the run's token when that is only linked to the session's.
        if (result == RunLifecycleState.Paused)
            (result, exception) = await ReadUntilStreamEndsAsync().ConfigureAwait(false);
        lock (sync)
        {
            // Still paused means that the run was created without the token. Leaving it is all the session can do.
            Leave(result == RunLifecycleState.Paused ? RunLifecycleState.Canceled : result, exception);
        }
    }

    // Called while sync is held.
    private void Leave(RunLifecycleState result, Exception? exception)
    {
        state = result;
        failure = exception;
        pauseRequested = false;
        Announce();
    }

    private async Task<(RunLifecycleState State, Exception? Failure)> ReadUntilStreamEndsAsync()
    {
        try
        {
            await ReadRunAsync().ConfigureAwait(false);
            var result = RunState;
            // Only another caller who reads the run leads here. The session would not learn when that ends, or why it failed.
            return result is RunLifecycleState.Running or RunLifecycleState.Failed
                ? (RunLifecycleState.Failed, new InvalidOperationException("The run of a session was read outside the session."))
                : (result, null);
        }
        catch (Exception exception)
        {
            // The run decides whether an exception is its cancellation or a failure, such as the timeout of an operator.
            // It is paused when the session's token ended the stream before the run's own.
            return RunState switch
            {
                RunLifecycleState.Canceled => (RunLifecycleState.Canceled, null),
                RunLifecycleState.Paused when exception is OperationCanceledException && CancellationToken.IsCancellationRequested =>
                    (RunLifecycleState.Paused, null),
                _ => (RunLifecycleState.Failed, exception)
            };
        }
    }
}

/// <summary>A session that gives access to its run, for the last state and the results of analyzers.</summary>
public abstract class RunSession<TRun> : RunSession
    where TRun : class
{
    private protected RunSession(Func<CancellationToken, TRun> createRun)
    {
        Run = createRun(CancellationToken);
    }

    /// <summary>The run that the session executes. Control it through the session only.</summary>
    public TRun Run { get; }
}
