using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Execution;

public abstract class AlgorithmRun
{
    private readonly Lock sync = new();
    private readonly ResolutionScope scope;
    private readonly IConfigurationNode configuration;

    public RunLifecycleState LifecycleState { get; private set; } = RunLifecycleState.Ready;

    protected AlgorithmRun(ResolutionScope scope, IConfigurationNode configuration)
    {
        this.scope = scope;
        this.configuration = configuration;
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
    /// A reachable declared delegate prevents proving absence, so the placement check permits it.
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

    // Whether a declared parameter reachable from the root holds the value, or a delegate could have placed it unseen.
    private static bool MayHold(IConfigurationNode root, object value)
    {
        var seen = new HashSet<IConfigurationNode>(ReferenceEqualityComparer.Instance);
        var pending = new Stack<IConfigurationNode>([root]);
        while (pending.TryPop(out var node))
        {
            if (!seen.Add(node))
                continue;
            foreach (var parameter in node.GetParameters())
            {
                var held = parameter.GetValue(node);
                if (ReferenceEquals(held, value) || held is Delegate)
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

            LifecycleState = RunLifecycleState.Running;
            return scope;
        }
    }

    // Checks without reserving the run. False for a completed run, which has nothing left to stream.
    private protected bool CanStart()
    {
        lock (sync)
        {
            if (LifecycleState == RunLifecycleState.Completed)
                return false;
            if (LifecycleState == RunLifecycleState.Running)
                throw new InvalidOperationException("This run already has an active execution stream.");
            if (LifecycleState is not (RunLifecycleState.Ready or RunLifecycleState.Paused))
                throw new InvalidOperationException($"A run cannot continue while its lifecycle state is {LifecycleState}.");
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
            if (LifecycleState is RunLifecycleState.Running or RunLifecycleState.Paused)
                LifecycleState = RunLifecycleState.Canceled;
        }
    }

    protected void ExecutionFailed() => TransitionFromRunning(RunLifecycleState.Failed);

    protected void ExecutionPaused() => TransitionFromRunning(RunLifecycleState.Paused);

    private void TransitionFromRunning(RunLifecycleState next)
    {
        lock (sync)
        {
            if (LifecycleState == RunLifecycleState.Running)
                LifecycleState = next;
        }
    }
}

public sealed class AlgorithmRun<TCandidate, TSearchSpace, TProblem, TSearchState> : AlgorithmRun
    where TSearchSpace : class, ISearchSpace<TCandidate>
    where TProblem : class, IProblem<TCandidate, TSearchSpace>
    where TSearchState : class, ISearchState
{
    // The executors keep this source's token for the whole run, while every stream brings a token of its own. The source
    // holds no timer, so it needs no disposal.
    private readonly CancellationTokenSource cancellation;
    private IAlgorithmExecutor<TSearchState>? executor;
    private IAsyncEnumerator<TSearchState>? execution;

    public IAlgorithm<TCandidate, TSearchState> Algorithm { get; }

    public TProblem Problem { get; }

    public IRandomNumberGenerator Random { get; }

    /// <summary>Creates a ready run without placing substitutions or validating configuration contracts.</summary>
    /// <remarks>The executor graph is resolved on first start. Use <c>algorithm.CreateRun(...)</c> for validation and substitution placement.</remarks>
    public AlgorithmRun(IAlgorithm<TCandidate, TSearchState> algorithm, TProblem problem, IRandomNumberGenerator random)
        : this(algorithm, problem, random, TimeProvider.System)
    {
    }

    internal AlgorithmRun(IAlgorithm<TCandidate, TSearchState> algorithm, TProblem problem, IRandomNumberGenerator random,
        TimeProvider timeProvider)
        : this(algorithm, problem, random, timeProvider, new CancellationTokenSource())
    {
    }

    private AlgorithmRun(IAlgorithm<TCandidate, TSearchState> algorithm, TProblem problem, IRandomNumberGenerator random,
        TimeProvider timeProvider, CancellationTokenSource cancellation)
        : base(ResolutionScope.Create(timeProvider, cancellation.Token), algorithm)
    {
        this.cancellation = cancellation;
        Algorithm = algorithm;
        Problem = problem;
        Random = random;
    }

    /// <summary>Starts or resumes the retained execution with a single-consumer stream.</summary>
    /// <param name="initialState">An optional starting state, permitted only before execution first starts.</param>
    /// <param name="cancellationToken">
    /// Cancels the run, also in the middle of an iteration. The stream throws an <see cref="OperationCanceledException"/>
    /// that carries this token, and the run cannot continue. Canceling the token after this stream has ended has no effect.
    /// </param>
    /// <remarks>
    /// The first call builds the executors, so setup errors are thrown here. The stream reserves the run when it is first
    /// read, and a stream that is never read leaves the run as it was. Ending enumeration early pauses the run unless the
    /// token is canceled, and a new stream resumes it. Completion, cancellation and failure are terminal; results remain
    /// readable. A completed run returns an empty stream.
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    /// A stream is active, the run is canceled or failed, or a resumed run receives an initial state. Reading the stream
    /// throws it too when another stream has reserved the run in the meantime.
    /// </exception>
    public ExecutionStream<TSearchState> Stream(TSearchState? initialState = null, CancellationToken cancellationToken = default) =>
        CreateStream(initialState, cancellationToken, unstarted: false);

    // An experiment's trial must not have been started directly. Reading this stream throws then instead of resuming it.
    internal ExecutionStream<TSearchState> StreamTrial(TSearchState? initialState, CancellationToken cancellationToken) =>
        CreateStream(initialState, cancellationToken, unstarted: true);

    private ExecutionStream<TSearchState> CreateStream(TSearchState? initialState, CancellationToken cancellationToken, bool unstarted)
    {
        if (!CanStart())
            return unstarted ? throw Finished() : new(AsyncEnumerable.Empty<TSearchState>());
        if (initialState is not null && execution is not null)
            throw new InvalidOperationException("An initial state can only be supplied when a run starts.");
        if (executor is null)
            Prepare(cancellationToken);

        return new(Track(initialState, unstarted, cancellationToken), cancellationToken);
    }

    private static InvalidOperationException Finished() => new("This run has already completed.");

    // Builds the executors once. The run is reserved meanwhile, so that no other stream builds them too.
    private void Prepare(CancellationToken cancellationToken)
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

        CancellationTokenRegistration link = default;
        try
        {
            link = CancelWith(cancellationToken);
            executor = scope.Resolve<TCandidate, TSearchSpace, TProblem, TSearchState>(Algorithm, Problem);
            // Unlinked before the check, so that a cancellation the link passed on is thrown here. The executors keep the
            // run's token, which stays canceled.
            link.Unregister();
            cancellationToken.ThrowIfCancellationRequested();
        }
        catch (Exception exception)
        {
            var callerCanceled = cancellationToken.IsCancellationRequested;
            ExecutionEnded(exception, callerCanceled);
            if (callerCanceled)
                CallerCancellation.ThrowWithCallerToken(exception, cancellationToken);
            throw;
        }
        finally
        {
            link.Unregister();
        }

        ExecutionPrepared();
    }

    /// <summary>Consumes a new execution stream to its last state, resuming a paused run if necessary.</summary>
    /// <remarks>The token cancels the run as for <see cref="Stream"/>, and no state is returned then. An execution yielding no state has no last state.</remarks>
    public async Task<TSearchState> CompleteAsync(TSearchState? initialState = null, CancellationToken cancellationToken = default) =>
        await Stream(initialState, cancellationToken).LastAsync(cancellationToken);

    /// <summary>Blocks while <see cref="CompleteAsync"/> consumes execution to its last state.</summary>
    public TSearchState Complete(TSearchState? initialState = null, CancellationToken cancellationToken = default) =>
        CompleteAsync(initialState, cancellationToken).GetAwaiter().GetResult();

    private async ValueTask DisposeIteratorAsync()
    {
        var currentExecution = execution;
        execution = null;
        if (currentExecution is not null)
            await currentExecution.DisposeAsync();
    }

    // Cancels the run's token with the caller's one until unregistered, so that a token outliving its stream has no effect.
    // Disposing the registration instead would wait for a running callback, which may itself wait for this run's cleanup.
    private CancellationTokenRegistration CancelWith(CancellationToken cancellationToken) =>
        cancellationToken.UnsafeRegister(static source => ((CancellationTokenSource)source!).Cancel(), cancellation);

    // An operator can throw a cancellation of its own, such as a request timeout. That is a failure like any other. The
    // caller's token counts too, because an operator that holds it can throw before the run's token is canceled.
    private void ExecutionEnded(Exception exception, bool callerCanceled)
    {
        if (exception is OperationCanceledException && (callerCanceled || cancellation.IsCancellationRequested))
        {
            ExecutionCanceled();
            // A link may be gone before it passed the cancellation on. Awaiting it could block on a callback that waits for this run.
            _ = cancellation.CancelAsync();
        }
        else
        {
            ExecutionFailed();
        }
    }

    private async IAsyncEnumerable<TSearchState> Track(
        TSearchState? initialState,
        bool unstarted,
        CancellationToken streamCancellation,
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

        var results = scope.Results;
        CancellationTokenRegistration streamLink = default;
        CancellationTokenRegistration enumerationLink = default;
        try
        {
            streamLink = CancelWith(streamCancellation);
            enumerationLink = CancelWith(enumerationCancellation);
            IAsyncEnumerator<TSearchState>? iterator = null;

            while (true)
            {
                TSearchState state;
                try
                {
                    // The caller's tokens first: a link may not have passed their cancellation on yet.
                    streamCancellation.ThrowIfCancellationRequested();
                    enumerationCancellation.ThrowIfCancellationRequested();
                    cancellation.Token.ThrowIfCancellationRequested();
                    iterator ??= execution ??= executor!.RunStreamingAsync(Random, initialState, cancellation.Token).GetAsyncEnumerator(cancellation.Token);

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
                        break;
                    state = iterator.Current;
                }
                catch (Exception exception)
                {
                    // Classified once: a cancellation during the cleanup does not turn a failure into one.
                    var callerCanceled = CallerCanceled();
                    ExecutionEnded(exception, callerCanceled);
                    await DisposeIteratorAsync().AsTask().ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
                    if (callerCanceled)
                        CallerCancellation.ThrowWithCallerToken(exception, streamCancellation, enumerationCancellation);
                    throw;
                }

                yield return state;
            }

            try
            {
                await DisposeIteratorAsync();
            }
            catch (Exception exception)
            {
                var callerCanceled = CallerCanceled();
                ExecutionEnded(exception, callerCanceled);
                if (callerCanceled)
                    CallerCancellation.ThrowWithCallerToken(exception, streamCancellation, enumerationCancellation);
                throw;
            }
            ExecutionCompleted();
        }
        finally
        {
            streamLink.Unregister();
            enumerationLink.Unregister();

            // A consumer that sees the canceled token may leave the loop itself. That cancels the run too.
            if (CallerCanceled())
            {
                ExecutionCanceled();
                // The links may be gone before they passed the cancellation on. Awaiting it could block the cleanup.
                _ = cancellation.CancelAsync();
                await DisposeIteratorAsync().AsTask().ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }
            else
            {
                ExecutionPaused();
            }
        }

        bool CallerCanceled() => streamCancellation.IsCancellationRequested || enumerationCancellation.IsCancellationRequested;
    }
}
