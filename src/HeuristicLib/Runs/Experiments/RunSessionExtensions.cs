using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib.Experiments;

/// <summary>Adds experiments to <c>RunSession.Create</c>.</summary>
public static class RunSessionExtensions
{
    extension(RunSession)
    {
        /// <summary>Creates a session for an experiment. The trials of its <c>Run</c> show their states and results.</summary>
        /// <param name="createRun">
        /// Creates a new experiment run with the token that <see cref="RunSession.Cancel"/> cancels, as for an algorithm run.
        /// </param>
        /// <param name="maxDegreeOfParallelism">
        /// How many trials may run at once: 1, the default, runs them one after another, and -1 runs one trial per processor.
        /// </param>
        /// <param name="initialState">An optional starting state for every trial.</param>
        /// <remarks>
        /// Trials run ahead of the session. An experiment that is asked to pause right after its start can therefore pause
        /// before its first iteration or after a few more. A canceled experiment can end as
        /// <see cref="RunLifecycleState.Canceled"/> although all its trials have completed or one has failed, so read the failures
        /// from the trials. When a trial ends or fails, <see cref="RunSession.Follow"/> reports it with the next change, such as
        /// the next state of another trial.
        /// </remarks>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxDegreeOfParallelism"/> is 0 or less than -1.</exception>
        public static RunSession<ExperimentRun<TCandidate, TSearchSpace, TProblem, TSearchState, TAlgorithm>>
            Create<TCandidate, TSearchSpace, TProblem, TSearchState, TAlgorithm>(
                Func<CancellationToken, ExperimentRun<TCandidate, TSearchSpace, TProblem, TSearchState, TAlgorithm>> createRun,
                int maxDegreeOfParallelism = 1, TSearchState? initialState = null)
            where TSearchSpace : class, ISearchSpace<TCandidate>
            where TProblem : class, IProblem<TCandidate, TSearchSpace>
            where TSearchState : class, ISearchState
            where TAlgorithm : class, IAlgorithm<TCandidate, TSearchState>
        {
            // The run checks this too, but only when the session reads it, where the caller no longer sees the exception.
            BatchExecution.ThrowIfInvalidMaxDegreeOfParallelism(maxDegreeOfParallelism);
            return new ExperimentRunSession<TCandidate, TSearchSpace, TProblem, TSearchState, TAlgorithm>(
                createRun, maxDegreeOfParallelism, initialState);
        }
    }
}

internal sealed class ExperimentRunSession<TCandidate, TSearchSpace, TProblem, TSearchState, TAlgorithm>(
    Func<CancellationToken, ExperimentRun<TCandidate, TSearchSpace, TProblem, TSearchState, TAlgorithm>> createRun,
    int maxDegreeOfParallelism, TSearchState? initialState)
    : RunSession<ExperimentRun<TCandidate, TSearchSpace, TProblem, TSearchState, TAlgorithm>>(createRun)
    where TSearchSpace : class, ISearchSpace<TCandidate>
    where TProblem : class, IProblem<TCandidate, TSearchSpace>
    where TSearchState : class, ISearchState
    where TAlgorithm : class, IAlgorithm<TCandidate, TSearchState>
{
    // Only the first stream accepts it. The run keeps it from then on.
    private TSearchState? startState = initialState;

    private protected override RunLifecycleState RunState => Run.LifecycleState;

    private protected override async Task ReadRunAsync()
    {
        // Cleared first, so that a session that ends here does not keep it.
        var firstState = startState;
        startState = null;
        var stream = Run.Stream(maxDegreeOfParallelism, firstState);
        // Observers read the trials. The stream only tells the session that something has changed. It is read to its end after
        // a pause, because the trials can have completed meanwhile, and the experiment has then completed too.
        await using var changes = stream.WithCancellation(CancellationToken).ConfigureAwait(false).GetAsyncEnumerator();
        while (true)
        {
            var next = changes.MoveNextAsync();
            // The experiment accepts requests once its stream is read. This repeats one that came earlier and was lost.
            if (PauseRequested)
                Run.RequestPause();
            if (!await next)
                break;
            AnnounceState();
        }
    }

    private protected override void PauseRun() => Run.RequestPause();
}
