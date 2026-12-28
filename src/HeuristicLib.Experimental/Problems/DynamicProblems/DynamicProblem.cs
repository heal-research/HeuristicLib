using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Problems;

namespace HEAL.HeuristicLib.DynamicProblems;

/// <summary>
/// A problem whose environment changes while the run searches it.
/// </summary>
public interface IDynamicProblem<TCandidate, out TSearchSpace> : IProblem<TCandidate, TSearchSpace>
    where TSearchSpace : class, ISearchSpace<TCandidate>
{
    /// <summary>
    /// Decides when this problem's environment is due to advance.
    /// </summary>
    IEpochSchedule EpochSchedule { get; }

    /// <summary>
    /// The environment version currently in effect, which is the number of updates that have been applied.
    /// </summary>
    /// <remarks>
    /// Compare this value with a previously recorded epoch to detect applied updates. Pending updates do not change it.
    /// </remarks>
    int CurrentEpoch { get; }
}

/// <summary>
/// A problem whose environment changes while the run searches it.
/// </summary>
/// <remarks>
/// The environment advances in epochs its <see cref="IEpochSchedule"/> decides, and <see cref="UpdatePolicy"/> decides how
/// much work finishes before a due update is applied. Batching a problem's own evaluation is what gives it those boundaries, which
/// is why this does not inherit the batching of <see cref="SingleSolutionProblem{TSelf, TCandidate, TSearchSpace}"/>. One
/// evaluation is always scored by exactly one environment: an update waits behind the evaluations in flight, and the
/// ones that follow wait behind it.
/// </remarks>
public abstract class DynamicProblem<TSelf, TCandidate, TSearchSpace> :
    Problem<TSelf, TCandidate, TSearchSpace>,
    IDynamicProblem<TCandidate, TSearchSpace>,
    IUpdateRequestable,
    IIterationUpdatable,
    IDisposable
    where TSelf : Problem<TSelf, TCandidate, TSearchSpace>
    where TSearchSpace : class, ISearchSpace<TCandidate>
{
    private readonly ReaderWriterLockSlim rwLock = new();
    private readonly Lock epochLock = new();
    private readonly UpdatePolicy updatePolicy;
    private int pendingUpdates;
    private bool disposed;

    protected DynamicProblem(ObjectiveDirections objective, TSearchSpace searchSpace, IRandomNumberGenerator environmentRandom, IEpochSchedule epochSchedule, UpdatePolicy updatePolicy = UpdatePolicy.AfterEachEvaluation) : base(objective, searchSpace)
    {
        this.updatePolicy = updatePolicy;
        EpochSchedule = epochSchedule;
        EnvironmentRandom = environmentRandom;
    }

    /// <summary>The most batch items processed at once: 1 processes them in order, -1 lets the runtime decide, as for <see cref="ParallelOptions.MaxDegreeOfParallelism"/>.</summary>
    /// <remarks>
    /// Any value but 1 needs an update policy other than <see cref="UpdatePolicy.AfterEachEvaluation"/>. Updates between the
    /// evaluations of a parallel batch would let the timing of the threads decide which environment scores a candidate.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">The value is 0 or less than -1.</exception>
    /// <exception cref="ArgumentException">The value is not 1 and updates are applied after each evaluation.</exception>
    public int MaxDegreeOfParallelism
    {
        get;
        init
        {
            BatchExecution.ThrowIfInvalidMaxDegreeOfParallelism(value);
            if (value != 1 && updatePolicy == UpdatePolicy.AfterEachEvaluation)
                throw new ArgumentException($"A dynamic problem that applies updates after each evaluation cannot evaluate in parallel, but the maximum degree of parallelism is {value}. Use UpdatePolicy.AfterEachBatchEvaluation or a maximum degree of parallelism of 1.", nameof(value));
            field = value;
        }
    } = 1;

    public IEpochSchedule EpochSchedule { get; }

    /// <summary>
    /// The environment version currently in effect, which is the number of updates that have been applied.
    /// </summary>
    private int currentEpoch;

    public int CurrentEpoch => Volatile.Read(ref currentEpoch);

    protected IRandomNumberGenerator EnvironmentRandom { get; }

    /// <summary>
    /// Evaluates one batch of candidates, checking the token before each.
    /// </summary>
    public sealed override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        // BatchExecution checks cancellation per item. An empty batch still applies a pending update.
        if (candidates.Count != 0)
            cancellationToken.ThrowIfCancellationRequested();

        // Reads as the wrong end, but this is what "after each batch" means: the update is postponed past the batch
        // and everything following it, and here is the last moment it can still be postponed to. Applying it here
        // rather than when the previous batch ended leaves that batch readable against the environment that scored it.
        ApplyUpdatesDueAt(UpdatePolicy.AfterEachBatchEvaluation);

        return BatchExecution.Execute(
            candidates,
            (problem: this, cancellationToken),
            static (candidate, itemRandom, state) => state.problem.EvaluateInBatch(candidate, itemRandom, state.cancellationToken),
            random,
            MaxDegreeOfParallelism,
            cancellationToken);
    }

    /// <summary>
    /// Evaluates one candidate of a batch. Private, because evaluating outside a batch would skip the boundaries the
    /// update policy applies its updates at.
    /// </summary>
    // this method will be called in parallel
    private ObjectiveVector EvaluateInBatch(TCandidate candidate, IRandomNumberGenerator random, CancellationToken cancellationToken)
    {
        ApplyUpdatesDueAt(UpdatePolicy.AfterEachEvaluation);

        // Counted under the read lock, so the recorded environment version is the one that scores this candidate. An
        // update taking the write lock cannot interleave between counting and scoring.
        rwLock.EnterReadLock();
        try
        {
            return Evaluate(candidate, random, ReportEvaluation(), cancellationToken);
        }
        finally
        {
            rwLock.ExitReadLock();
        }
    }

    /// <summary>
    /// Asks the schedule whether an epoch has ended, and applies what is due when this boundary is the one the update
    /// policy waits for.
    /// </summary>
    /// <remarks>
    /// Asking here rather than only where work is reported is what lets a schedule end an epoch on something other than
    /// the work itself, such as elapsed time: nothing has to be evaluated for the problem to notice.
    /// </remarks>
    private void ApplyUpdatesDueAt(UpdatePolicy boundary)
    {
        lock (epochLock)
        {
            TakeDueEpochs();
        }

        if (updatePolicy == boundary)
        {
            ApplyPendingUpdates();
        }
    }

    /// <summary>
    /// Turns the epochs the schedule says have ended into pending updates.
    /// </summary>
    private void TakeDueEpochs() => pendingUpdates += EpochSchedule.TakeDueEpochs();

    /// <summary>
    /// Scores one candidate against the environment version <paramref name="epoch"/> names. Protected, because calling
    /// it from outside would score a candidate the epoch schedule never counted.
    /// </summary>
    protected abstract ObjectiveVector Evaluate(TCandidate candidate, IRandomNumberGenerator random, int epoch);

    /// <summary>Scores one candidate against the environment version <paramref name="epoch"/> names and can be canceled.</summary>
    /// <remarks>
    /// Override this when evaluating one candidate takes long, such as a simulation, and pass the token on or check it
    /// regularly with <see cref="CancellationToken.ThrowIfCancellationRequested"/>. By default it evaluates without the token.
    /// </remarks>
    protected virtual ObjectiveVector Evaluate(TCandidate candidate, IRandomNumberGenerator random, int epoch, CancellationToken cancellationToken) => Evaluate(candidate, random, epoch);

    void IIterationUpdatable.CompleteIteration()
    {
        if (updatePolicy == UpdatePolicy.AfterEachIteration)
        {
            ApplyPendingUpdates();
        }
    }

    protected virtual void Dispose(bool disposing)
    {
        if (disposed)
            return;
        if (!disposing)
            return;
        disposed = true;
        rwLock.Dispose();
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected abstract void Update();

    /// <summary>
    /// Makes an update due regardless of what the schedule would have decided, and starts a new epoch.
    /// </summary>
    /// <remarks>
    /// The update policy still decides when it is applied. Use <see cref="UpdateOnce"/> to advance and apply in one go.
    /// </remarks>
    internal void RequestUpdate()
    {
        lock (epochLock)
        {
            pendingUpdates++;
            EpochSchedule.Restart();
        }
    }

    void IUpdateRequestable.RequestUpdate(int expectedEpoch)
    {
        lock (epochLock)
        {
            if (CurrentEpoch == expectedEpoch)
                RequestUpdate();
        }
    }


    /// <summary>
    /// Applies the updates that are due, advancing <see cref="CurrentEpoch"/> once for each applied update.
    /// </summary>
    internal void ApplyPendingUpdates()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (pendingUpdates == 0)
        {
            return; // pre-check
        }

        rwLock.EnterWriteLock();
        try
        {
            lock (epochLock)
            {
                while (pendingUpdates > 0)
                {
                    Update();
                    pendingUpdates--;
                    Interlocked.Increment(ref currentEpoch);
                }
            }
        }
        finally
        {
            rwLock.ExitWriteLock();
        }
    }

    /// <summary>
    /// Advances the environment and applies the update immediately, bypassing the schedule.
    /// </summary>
    /// <remarks>
    /// Internal, because when the environment advances is the schedule's decision. This exists for driving a problem
    /// deterministically in a test, which the schedule cannot express: it is asked whether an epoch has ended only while
    /// the problem evaluates a batch, so it has no way to say "now" between batches.
    /// </remarks>
    internal void UpdateOnce()
    {
        RequestUpdate();
        ApplyPendingUpdates();
    }

    /// <summary>
    /// Reports one evaluation to the schedule and returns the environment version scoring it.
    /// </summary>
    private int ReportEvaluation()
    {
        lock (epochLock)
        {
            EpochSchedule.RecordProgress();
            TakeDueEpochs();

            return CurrentEpoch;
        }
    }
}

/// <summary>
/// Lets this assembly make an update due on a dynamic problem it knows only through <see cref="IDynamicProblem{TCandidate, TSearchSpace}"/>.
/// </summary>
/// <remarks>
/// Internal for the reason <c>RequestUpdate</c> is: when the environment advances is the schedule's decision.
/// </remarks>
internal interface IUpdateRequestable
{
    void RequestUpdate(int expectedEpoch);
}

/// <summary>
/// Lets <see cref="IterationUpdatingAlgorithm{TCandidate, TSearchState}"/> end an iteration on the dynamic problem of the
/// call it wraps, which it knows only by the run's problem type.
/// </summary>
/// <remarks>
/// Internal, because an iteration ends when the algorithm yields a state, not when a caller says so.
/// </remarks>
internal interface IIterationUpdatable
{
    /// <summary>Applies the pending updates if the update policy waits for the end of an iteration.</summary>
    void CompleteIteration();
}
