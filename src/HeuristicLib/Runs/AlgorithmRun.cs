using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib;

public abstract class AlgorithmRun
{
    private readonly Lock sync = new();
    private readonly ResolutionScope scope;
    private readonly IConfigurationNode configuration;
    private RunLifecycleState lifecycleState = RunLifecycleState.Ready;
    private Exception? failure;
    private bool pauseRequested;

    /// <summary>The current state of the run, which can be read from any thread.</summary>
    /// <remarks>
    /// The run is still <see cref="RunLifecycleState.Running"/> while it cleans up. Once it is
    /// <see cref="RunLifecycleState.Completed"/>, <see cref="RunLifecycleState.Canceled"/> or
    /// <see cref="RunLifecycleState.Failed"/>, its results no longer change.
    /// </remarks>
    public RunLifecycleState LifecycleState
    {
        get
        {
            lock (sync)
                return lifecycleState;
        }
    }

    /// <summary>The exception that ended the run as <see cref="RunLifecycleState.Failed"/>, or null in every other state.</summary>
    /// <remarks>
    /// The caller who starts or reads the stream gets the same exception, and an experiment wraps it in an
    /// <c>ExperimentTrialException</c>. Can be read from any thread.
    /// </remarks>
    public Exception? Failure
    {
        get
        {
            lock (sync)
                return failure;
        }
    }

    protected AlgorithmRun(ResolutionScope scope, IConfigurationNode configuration)
    {
        this.scope = scope;
        this.configuration = configuration;
    }

    /// <summary>Asks the active stream to end after the state of the iteration in progress.</summary>
    /// <remarks>
    /// The iteration in progress finishes, and its state is delivered. The stream then ends normally and the run is
    /// <see cref="RunLifecycleState.Paused"/>, so <c>Complete</c> returns that state, and a new stream resumes the run. The
    /// request is checked between states, so it cannot end an iteration that never finishes; cancel the run's token for
    /// that. A canceled token takes precedence over the request. A request while no stream is active has no effect. Can be
    /// called from any thread.
    /// </remarks>
    public void RequestPause()
    {
        lock (sync)
        {
            if (lifecycleState == RunLifecycleState.Running)
                pauseRequested = true;
        }
    }

    private protected bool PauseRequested
    {
        get
        {
            lock (sync)
                return pauseRequested;
        }
    }

    /// <summary>Returns this run's result of the configuration, such as the accumulator of a counter.</summary>
    /// <remarks>
    /// Creates the root scope's result on first lookup. It can be read before, during and after execution, also after
    /// a failure; the result type defines whether live reads are safe. Analyzer results span every Cycle turn.
    /// </remarks>
    /// <param name="configuration">The result-producing configuration, identified by reference.</param>
    /// <exception cref="InvalidOperationException">
    /// The configuration holds substitutions that place it, and the run's
    /// algorithm provably does not hold it, so it would read empty; or result construction recursively requests itself.
    /// A reachable declared delegate prevents proving absence, so the placement check permits it, unless its parameter
    /// sets <see cref="IParameter.StopsWalk"/>.
    /// </exception>
    public TResult Result<TResult>(IConfigurationNode<TResult> configuration) where TResult : class, IRunResult
    {
        RequireHeld(configuration);
        return scope.RunResult(configuration);
    }

    internal void RequireHeld(IConfigurationNode node)
    {
        if (node is ISubstitution substitution && substitution.Expand().Count > 0 && !MayHold(configuration, node))
            throw new InvalidOperationException($"This run's algorithm does not hold the {ExecutionSignature.Name(node.GetType())}, so its result would stay empty. " +
                "Place it with algorithm.CreateRun(problem, random, [substitution]), or with Substitute for a configuration you keep, " +
                "and check that the configuration holds what it observes, such as an evaluator of its candidate type.");
    }

    // Whether the graph below the root holds the value, or a delegate could have placed it unseen. Nothing counts where walks stop.
    private static bool MayHold(IConfigurationNode root, object value)
    {
        var seen = new HashSet<IConfigurationNode>(ReferenceEqualityComparer.Instance);
        var pending = new Stack<IConfigurationNode>([root]);
        while (pending.TryPop(out var node))
        {
            if (!seen.Add(node))
                continue;
            // A list holds its elements without being one itself.
            if (ReferenceEquals(node, value))
                return true;
            foreach (var parameter in node.GetParameters().Where(static parameter => !parameter.StopsWalk))
            {
                // The declared type decides, as for a substitution. A setting typed as object can hold a delegate, but is no place for one.
                if (parameter.ValueType.IsAssignableTo(typeof(Delegate)) && parameter.GetValue(node) is not null)
                    return true;
                foreach (var child in parameter.GetChildren(node))
                    pending.Push(child);
            }
        }
        return false;
    }

    protected ResolutionScope? BeginExecutionSegment()
    {
        lock (sync)
        {
            if (!CanStart())
                return null;

            lifecycleState = RunLifecycleState.Running;
            pauseRequested = false;
            return scope;
        }
    }

    // Checks without reserving the run. False for a completed run, which has nothing left to stream.
    private protected bool CanStart()
    {
        lock (sync)
        {
            if (lifecycleState == RunLifecycleState.Completed)
                return false;
            if (lifecycleState == RunLifecycleState.Running)
                throw new InvalidOperationException("This run already has an active execution stream.");
            if (lifecycleState is not (RunLifecycleState.Ready or RunLifecycleState.Paused))
                throw new InvalidOperationException($"A run cannot continue while its lifecycle state is {lifecycleState}.");
            return true;
        }
    }

    // Releases the run after its executors are built, before a stream reads it.
    private protected void ExecutionPrepared() => TransitionFromRunning(RunLifecycleState.Ready);

    protected void ExecutionCompleted() => TransitionFromRunning(RunLifecycleState.Completed);

    protected void ExecutionCanceled()
    {
        lock (sync)
        {
            if (lifecycleState is RunLifecycleState.Running or RunLifecycleState.Paused)
                lifecycleState = RunLifecycleState.Canceled;
        }
    }

    protected void ExecutionFailed(Exception exception) => TransitionFromRunning(RunLifecycleState.Failed, exception);

    protected void ExecutionPaused() => TransitionFromRunning(RunLifecycleState.Paused);

    private void TransitionFromRunning(RunLifecycleState next, Exception? exception = null)
    {
        lock (sync)
        {
            if (lifecycleState != RunLifecycleState.Running)
                return;
            lifecycleState = next;
            failure = exception;
        }
    }
}


public sealed class AlgorithmRun<TCandidate, TSearchSpace, TProblem, TSearchState> : AlgorithmRun
    where TSearchSpace : class, ISearchSpace<TCandidate>
    where TProblem : class, IProblem<TCandidate, TSearchSpace>
    where TSearchState : class, ISearchState
{
    private readonly CancellationToken cancellationToken;
    private IAlgorithmExecutor<TSearchState>? executor;
    private IAsyncEnumerator<TSearchState>? execution;
    private volatile TSearchState? lastState;

    // Kept for the next stream when one ends before its first iteration.
    private TSearchState? startState;

    public IAlgorithm<TCandidate, TSearchState> Algorithm { get; }

    public TProblem Problem { get; }

    public IRandomNumberGenerator Random { get; }

    /// <summary>The last state the run yielded, or null before the first one.</summary>
    /// <remarks>
    /// Can be read from any thread, also while the run executes. It stays readable after a pause, a cancellation and a
    /// failure, so it can be a state of an unfinished search. <see cref="CompleteAsync"/> throws instead when the run is
    /// canceled or fails.
    /// </remarks>
    public TSearchState? LastState => lastState;

    /// <summary>Creates a ready run without placing substitutions or validating configuration contracts.</summary>
    /// <param name="algorithm">The algorithm to run.</param>
    /// <param name="problem">The problem to run it on.</param>
    /// <param name="random">The run's random source.</param>
    /// <param name="cancellationToken">
    /// Aborts the run, also in the middle of an iteration. Operators and problems receive this token. Reading the run
    /// then throws an <see cref="OperationCanceledException"/> that carries it, and the run cannot continue.
    /// </param>
    /// <remarks>The executor graph is resolved on first start. Use <c>algorithm.CreateRun(...)</c> for validation and substitution placement.</remarks>
    public AlgorithmRun(IAlgorithm<TCandidate, TSearchState> algorithm, TProblem problem, IRandomNumberGenerator random,
        CancellationToken cancellationToken = default)
        : this(algorithm, problem, random, TimeProvider.System, cancellationToken)
    {
    }

    internal AlgorithmRun(IAlgorithm<TCandidate, TSearchState> algorithm, TProblem problem, IRandomNumberGenerator random,
        TimeProvider timeProvider, CancellationToken cancellationToken = default)
        : base(ResolutionScope.Create(timeProvider, cancellationToken), algorithm)
    {
        this.cancellationToken = cancellationToken;
        Algorithm = algorithm;
        Problem = problem;
        Random = random;
    }

    /// <summary>Starts or resumes the retained execution with a single-consumer stream.</summary>
    /// <param name="initialState">An optional starting state, permitted only before execution first starts.</param>
    /// <remarks>
    /// The first call builds the executors, so setup errors and a cancellation of the run's token are thrown here. The
    /// stream reserves the run when it is first read, and a stream that is never read leaves the run as it was. After
    /// <see cref="AlgorithmRun.RequestPause"/>, the stream ends normally once the iteration in progress has delivered its
    /// state. Ending enumeration early pauses the run too, and a token passed to <c>WithCancellation</c> ends it with an
    /// <see cref="OperationCanceledException"/> before the next iteration starts. Before each iteration, a canceled run
    /// token takes precedence over that token, and both over a pause request. A new stream resumes a paused run.
    /// Completion, cancellation of the run's token and failure are terminal; results remain readable. A completed run
    /// returns an empty stream.
    /// <para>
    /// The thread that asks for a state computes it. Read the whole stream inside <see cref="Task.Run(Func{Task})"/> to keep
    /// the calling thread free, for example to call <see cref="AlgorithmRun.RequestPause"/> from it, or to overlap several runs.
    /// </para>
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    /// A stream is active, the run is canceled or failed, or a resumed run receives an initial state. Reading the stream
    /// throws it too when another stream has reserved the run in the meantime.
    /// </exception>
    public ExecutionStream<TSearchState> Stream(TSearchState? initialState = null) => CreateStream(initialState, unstarted: false);

    // An experiment's trial must not have been started directly. Reading this stream throws then instead of resuming it.
    internal ExecutionStream<TSearchState> StreamTrial(TSearchState? initialState) => CreateStream(initialState, unstarted: true);

    private ExecutionStream<TSearchState> CreateStream(TSearchState? initialState, bool unstarted)
    {
        if (!CanStart())
            return unstarted ? throw Finished() : new(AsyncEnumerable.Empty<TSearchState>());
        if (initialState is not null && execution is not null)
            throw new InvalidOperationException("An initial state can only be supplied when a run starts.");
        if (executor is null)
            Prepare();

        // The run's own token reaches the operators. A consumer's token arrives through GetAsyncEnumerator.
        return new(Track(initialState, unstarted, CancellationToken.None));
    }

    private static InvalidOperationException Finished() => new("This run has already completed.");

    // Builds the executors once. The run is reserved meanwhile, so that no other stream builds them too.
    private void Prepare()
    {
        var scope = BeginExecutionSegment();
        if (scope is null)
            return;
        if (executor is not null)
        {
            // Another call built them meanwhile.
            if (execution is null)
                ExecutionPrepared();
            else
                ExecutionPaused();
            return;
        }

        try
        {
            executor = scope.Resolve<TCandidate, TSearchSpace, TProblem, TSearchState>(Algorithm, Problem);
            cancellationToken.ThrowIfCancellationRequested();
        }
        catch (Exception exception)
        {
            var canceled = IsCancellation(exception);
            ExecutionEnded(exception, canceled);
            if (canceled)
                ThrowWithRunToken(exception);
            throw;
        }

        ExecutionPrepared();
    }

    /// <summary>Consumes a new execution stream and returns the run's last state, resuming a paused run if necessary.</summary>
    /// <remarks>
    /// After <see cref="AlgorithmRun.RequestPause"/>, returns the state of the iteration that was in progress, and the run is
    /// <see cref="RunLifecycleState.Paused"/>; <see cref="AlgorithmRun.LifecycleState"/> tells it from a final state. When
    /// no state is left to compute, such as on a completed run or after a pause during the last iteration, returns the last
    /// state the run yielded before. Canceling the run's token throws an <see cref="OperationCanceledException"/>, and no
    /// state is returned. A run that never yields a state has no last state.
    /// <para>
    /// The calling thread does the work, so the returned task is usually already completed. Call this method inside
    /// <see cref="Task.Run{TResult}(Func{Task{TResult}})"/> to keep that thread free, for example to call
    /// <see cref="AlgorithmRun.RequestPause"/> from it, or to overlap several runs. An algorithm that awaits, such as a
    /// <see cref="Composition.CycleAlgorithm{TCandidate,TSearchState}"/> after a cycle without any state, can continue on another thread.
    /// </para>
    /// </remarks>
    public async Task<TSearchState> CompleteAsync(TSearchState? initialState = null)
    {
        var state = await Stream(initialState).LastOrDefaultAsync(CancellationToken.None);
        return state ?? lastState ?? throw new InvalidOperationException("The algorithm did not yield a search state.");
    }

    /// <summary>Blocks while <see cref="CompleteAsync"/> consumes execution to its last state.</summary>
    /// <remarks>
    /// Do not call this method on a user interface thread. An algorithm that awaits, such as a
    /// <see cref="Composition.CycleAlgorithm{TCandidate,TSearchState}"/> after a cycle without any state, would wait forever for the
    /// thread that this method blocks.
    /// </remarks>
    public TSearchState Complete(TSearchState? initialState = null) =>
        CompleteAsync(initialState).GetAwaiter().GetResult();

    private async ValueTask DisposeIteratorAsync()
    {
        var currentExecution = execution;
        execution = null;
        if (currentExecution is not null)
            await currentExecution.DisposeAsync();
    }

    // An operator can throw a cancellation of its own, such as a request timeout. That is a failure like any other.
    private bool IsCancellation(Exception exception)
    {
        return exception is OperationCanceledException && cancellationToken.IsCancellationRequested;
    }

    private void ExecutionEnded(Exception exception, bool canceled)
    {
        if (canceled)
            ExecutionCanceled();
        else
            ExecutionFailed(exception);
    }

    // An operator can observe the run's token through a token linked to it. The caller sees the run's own token.
    private void ThrowWithRunToken(Exception exception)
    {
        if (exception is OperationCanceledException canceled && canceled.CancellationToken != cancellationToken)
            throw new OperationCanceledException(canceled.Message, canceled, cancellationToken);
    }

    private async IAsyncEnumerable<TSearchState> Track(
        TSearchState? initialState,
        bool unstarted,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken enumerationCancellation = default)
    {
        // Reserved only now, so that a stream that is never read leaves the run as it was.
        var scope = BeginExecutionSegment();
        if (scope is null && unstarted)
            throw Finished();
        if (scope is null)
            yield break;
        if (unstarted && execution is not null)
        {
            ExecutionPaused();
            throw new InvalidOperationException("This run was started outside its experiment.");
        }
        if (initialState is not null && execution is not null)
        {
            ExecutionPaused();
            throw new InvalidOperationException("An initial state can only be supplied when a run starts.");
        }

        startState = initialState ?? startState;
        var results = scope.Results;
        var delivered = false;
        // Decided once, so that a run token canceled while the stream ends cannot make its end and the state differ.
        var pausing = false;
        try
        {
            while (true)
            {
                // The strongest request decides, so that the end of the stream matches the run's state. Only the run's
                // token reaches the operators, so the enumeration's token ends the stream between states.
                cancellationToken.ThrowIfCancellationRequested();
                // A pause request counts only after a state, so that every stream delivers at least one.
                pausing = enumerationCancellation.IsCancellationRequested || (delivered && PauseRequested);
                if (pausing)
                {
                    enumerationCancellation.ThrowIfCancellationRequested();
                    yield break;
                }

                TSearchState state;
                try
                {
                    var iterator = execution ??= executor!.RunStreamingAsync(Random, startState, cancellationToken).GetAsyncEnumerator(cancellationToken);

                    bool hasNext;
                    results.EnterCall();
                    try
                    {
                        hasNext = await iterator.MoveNextAsync();
                    }
                    finally
                    {
                        results.ExitCall();
                    }

                    if (!hasNext)
                    {
                        await DisposeIteratorAsync();
                        break;
                    }
                    state = iterator.Current;
                }
                catch (Exception exception)
                {
                    // Classified before the cleanup: a cancellation during it does not turn a failure into one.
                    var canceled = IsCancellation(exception);
                    await DisposeIteratorAsync().AsTask().ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
                    ExecutionEnded(exception, canceled);
                    if (canceled)
                        ThrowWithRunToken(exception);
                    throw;
                }

                lastState = state;
                delivered = true;
                yield return state;
            }

            ExecutionCompleted();
        }
        finally
        {
            // Also reached when the run's token is seen between states, or when a consumer that sees it leaves the loop
            // itself. The run cannot continue then.
            if (!pausing && cancellationToken.IsCancellationRequested)
            {
                // Disposing the iterator ends the algorithm's calls, which analyzers record. The run ends only after that,
                // so that its results are complete for every thread that sees the end.
                await DisposeIteratorAsync().AsTask().ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
                ExecutionCanceled();
            }
            else
            {
                ExecutionPaused();
            }
        }
    }
}
