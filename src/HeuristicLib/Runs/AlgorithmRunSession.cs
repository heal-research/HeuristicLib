namespace HEAL.HeuristicLib;

internal sealed class AlgorithmRunSession<TCandidate, TSearchSpace, TProblem, TSearchState>(
    Func<CancellationToken, AlgorithmRun<TCandidate, TSearchSpace, TProblem, TSearchState>> createRun, TSearchState? initialState)
    : RunSession<AlgorithmRun<TCandidate, TSearchSpace, TProblem, TSearchState>>(createRun)
    where TSearchSpace : class, ISearchSpace<TCandidate>
    where TProblem : class, IProblem<TCandidate, TSearchSpace>
    where TSearchState : class, ISearchState
{
    // Only the first stream accepts it. The run keeps it from then on.
    private TSearchState? startState = initialState;

    private protected override RunLifecycleState RunState => Run.LifecycleState;

    private protected override async Task ReadRunAsync()
    {
        // Cleared first, so that a session that ends here does not keep it.
        var firstState = startState;
        startState = null;
        var stream = Run.Stream(firstState);
        await foreach (var _ in stream.WithCancellation(CancellationToken).ConfigureAwait(false))
        {
            AnnounceState();
            // Algorithms compute without awaiting, so a run would otherwise keep its pool thread until it ends. Experiments
            // yield for the same reason.
            await Task.Yield();
            // Leaving the stream pauses the run. A request through the run itself would be lost before the first read.
            if (PauseRequested)
                break;
        }
    }
}
