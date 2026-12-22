using System.Runtime.CompilerServices;
using System.Threading.Channels;
using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Experiments;

public sealed class ExperimentRun<TCandidate, TSearchSpace, TProblem, TSearchState, TAlgorithm>
    where TSearchSpace : class, ISearchSpace<TCandidate>
    where TProblem : class, IProblem<TCandidate, TSearchSpace>
    where TSearchState : class, ISearchState
    where TAlgorithm : class, IAlgorithm<TCandidate, TSearchState>
{
    private readonly Lock sync = new();
    private readonly CancellationToken cancellationToken;
    private RunLifecycleState lifecycleState = RunLifecycleState.Ready;

    // Whether the active execution is a stream, which a pause ends, and whether its trials should pause.
    private bool streaming;
    private bool pauseRequested;

    // The initial state of the execution that started the experiment, for the trials that start in a later one.
    private TSearchState? startState;

    // The trials this experiment started itself. Any other trial must still be ready when its turn comes.
    private readonly bool[] startedTrials;

    // Kept across executions: a failed trial does not run again, and the experiment reports it when it ends.
    private readonly Exception?[] trialFailures;

    /// <summary>The experiment defining this run's parameter candidates, repetitions and stream setting.</summary>
    public Experiment<TCandidate, TAlgorithm, TSearchState> Experiment { get; }

    /// <summary>The problems in the order used to assign trial positions.</summary>
    public ImmutableArray<TProblem> Problems { get; }

    public IRandomNumberGenerator Random { get; }

    public ImmutableArray<ExperimentTrial<TCandidate, TSearchSpace, TProblem, TSearchState, TAlgorithm>> Trials { get; }

    public RunLifecycleState LifecycleState
    {
        get
        {
            lock (sync)
                return lifecycleState;
        }
    }

    /// <summary>Creates a run with the supplied configurations, skipping configuration validation.</summary>
    /// <param name="experiment">The experiment to run.</param>
    /// <param name="problem">The problem to run it on.</param>
    /// <param name="random">The run's random source, forked for each trial.</param>
    /// <param name="cancellationToken">
    /// Aborts every trial, also in the middle of an iteration. Each trial's run receives this token. Reading the
    /// experiment then throws an <see cref="OperationCanceledException"/> that carries it, and the experiment cannot
    /// continue.
    /// </param>
    public ExperimentRun(Experiment<TCandidate, TAlgorithm, TSearchState> experiment, TProblem problem, IRandomNumberGenerator random,
        CancellationToken cancellationToken = default)
        : this(experiment, [problem], random, null, false, cancellationToken) { }

    internal ExperimentRun(Experiment<TCandidate, TAlgorithm, TSearchState> experiment, ImmutableArray<TProblem> problems, IRandomNumberGenerator random,
        IReadOnlyList<ISubstitution>? substitutions, bool validate, CancellationToken cancellationToken)
    {
        Experiment = experiment;
        Problems = problems;
        Random = random;
        this.cancellationToken = cancellationToken;

        if (problems.IsEmpty)
            throw new ArgumentException("Supply at least one problem.", nameof(problems));

        var parameterCandidateCount = experiment.ParameterCandidateCount;
        var trials = ImmutableArray.CreateBuilder<ExperimentTrial<TCandidate, TSearchSpace, TProblem, TSearchState, TAlgorithm>>(
            checked(problems.Length * parameterCandidateCount * experiment.Repetitions));
        var parameterCandidates = experiment.DecodeAll(parameterCandidateCount);

        var algorithmsWithSubstitutions = new IAlgorithm<TCandidate, TSearchState>[parameterCandidateCount];
        for (var parameterCandidateIndex = 0; parameterCandidateIndex < parameterCandidateCount; parameterCandidateIndex++)
        {
            try
            {
                algorithmsWithSubstitutions[parameterCandidateIndex] = AlgorithmExtensions.ApplySubstitutions(parameterCandidates[parameterCandidateIndex].Algorithm, substitutions);
            }
            catch (Exception exception)
            {
                throw new ExperimentTrialException(0, parameterCandidateIndex, 0, exception);
            }
        }

        for (var problemPosition = 0; problemPosition < problems.Length; problemPosition++)
        {
            var problem = problems[problemPosition];
            var problemRandom = random.Fork(problemPosition);
            for (var parameterCandidateIndex = 0; parameterCandidateIndex < parameterCandidateCount; parameterCandidateIndex++)
            {
                var (algorithm, settings) = parameterCandidates[parameterCandidateIndex];
                if (validate)
                {
                    try
                    {
                        AlgorithmExtensions.ValidateConfiguration<TCandidate, TSearchSpace, TProblem, TSearchState>(algorithmsWithSubstitutions[parameterCandidateIndex], problem);
                    }
                    catch (Exception exception)
                    {
                        throw new ExperimentTrialException(problemPosition, parameterCandidateIndex, 0, exception);
                    }
                }

                var parameterCandidateRandom = experiment.ShareRandomStreamsAcrossParameterCandidates
                    ? problemRandom
                    : problemRandom.Fork(parameterCandidateIndex);
                for (var repetition = 0; repetition < experiment.Repetitions; repetition++)
                {
                    var trialRandom = parameterCandidateRandom.Fork(repetition);
                    AlgorithmRun<TCandidate, TSearchSpace, TProblem, TSearchState> run;
                    try
                    {
                        run = AlgorithmExtensions.CreateRunAndCheckRequiredNodes<TCandidate, TSearchSpace, TProblem, TSearchState>(
                            algorithmsWithSubstitutions[parameterCandidateIndex], problem, trialRandom, substitutions, cancellationToken);
                    }
                    catch (Exception exception)
                    {
                        throw new ExperimentTrialException(problemPosition, parameterCandidateIndex, repetition, exception);
                    }

                    trials.Add(new(problemPosition, parameterCandidateIndex, repetition, algorithm, settings, run));
                }
            }
        }

        Trials = trials.MoveToImmutable();
        trialFailures = new Exception?[Trials.Length];
        startedTrials = new bool[Trials.Length];
    }

    /// <summary>Starts or resumes the trials and streams their states as they are produced.</summary>
    /// <param name="maxDegreeOfParallelism">How many trials may run at once: 1, the default, runs them one after another, and -1 runs one trial per processor.</param>
    /// <param name="initialState">An optional starting state for every trial, permitted only before the experiment first starts.</param>
    /// <remarks>
    /// The first call builds the executors of all trials, and throws here when the run's token is canceled. A trial
    /// whose setup fails is reported as a failed trial. The stream reserves the experiment when it is first read,
    /// and a stream that is never read leaves the experiment and its trials as they were. Trials run on the thread pool
    /// and do not wait for the stream to be read.
    /// <para>
    /// After <see cref="RequestPause"/>, no further trial starts, and each active trial ends after the state of the
    /// iteration in progress. The stream ends normally once their states are delivered, and the experiment is
    /// <see cref="RunLifecycleState.Paused"/>. Ending enumeration early pauses the experiment too, once the active trials
    /// have finished their iterations, and a token passed to <c>WithCancellation</c> does the same and then throws an
    /// <see cref="OperationCanceledException"/>. Both drop the states not read yet, and the trials continue after them.
    /// Before each state, a canceled run token takes precedence over that token, and both over a pause request. A trial
    /// paused through its own run leaves the experiment paused once the other trials have ended.
    /// </para>
    /// <para>
    /// A new stream, <see cref="StartTrials"/> or <see cref="CompleteAsync"/> resumes a paused experiment: it continues
    /// the paused trials and starts the others. Trial failures are thrown together as an <see cref="AggregateException"/>
    /// in trial order when the experiment ends. Completion, cancellation of the run's token and failure are terminal; a
    /// completed experiment returns an empty stream.
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxDegreeOfParallelism"/> is 0 or less than -1.</exception>
    /// <exception cref="InvalidOperationException">
    /// An execution is active, the experiment is canceled or failed, a resumed experiment receives an initial state, or
    /// a trial was started directly before the experiment started.
    /// </exception>
    public ExecutionStream<(ExperimentTrial<TCandidate, TSearchSpace, TProblem, TSearchState, TAlgorithm> Trial, TSearchState State)> Stream(
        int maxDegreeOfParallelism = 1, TSearchState? initialState = null)
    {
        BatchExecution.ThrowIfInvalidMaxDegreeOfParallelism(maxDegreeOfParallelism);
        if (!Prepare(initialState))
            return new(AsyncEnumerable.Empty<(ExperimentTrial<TCandidate, TSearchSpace, TProblem, TSearchState, TAlgorithm> Trial, TSearchState State)>());

        // The run's own token reaches the trials. A consumer's token arrives through GetAsyncEnumerator.
        return new(StreamTrials(maxDegreeOfParallelism, initialState, CancellationToken.None));
    }

    /// <summary>Starts or resumes the trials and returns one task per trial in trial order, each with its trial's final state.</summary>
    /// <param name="maxDegreeOfParallelism">How many trials may run at once: 1, the default, runs them one after another, and -1 runs one trial per processor.</param>
    /// <param name="initialState">An optional starting state for every trial, permitted only before the experiment first starts.</param>
    /// <remarks>
    /// Returns before the trials finish, because they run on the thread pool. The first call builds the executors of all
    /// trials beforehand. Every trial runs to its end: <see cref="RequestPause"/> has no effect, and a trial paused
    /// through its own run continues. A failed trial's task throws its <see cref="ExperimentTrialException"/>. Canceling
    /// the run's token cancels the tasks of the trials that have not ended. The experiment has ended once all tasks have.
    /// A paused experiment continues, and a completed experiment returns its final states again.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxDegreeOfParallelism"/> is 0 or less than -1.</exception>
    /// <exception cref="InvalidOperationException">
    /// An execution is active, the experiment is canceled or failed, a resumed experiment receives an initial state, or
    /// a trial was started directly before the experiment started.
    /// </exception>
    public ImmutableArray<Task<(ExperimentTrial<TCandidate, TSearchSpace, TProblem, TSearchState, TAlgorithm> Trial, TSearchState State)>> StartTrials(
        int maxDegreeOfParallelism = 1, TSearchState? initialState = null)
    {
        BatchExecution.ThrowIfInvalidMaxDegreeOfParallelism(maxDegreeOfParallelism);
        if (!Prepare(initialState) || Begin(initialState, streaming: false) is not { } trials)
            return [.. Trials.Select(trial => RequireFinalState(trial, Task.FromResult(new TrialExecutionResult(trial.Run.LastState))))];

        var scheduledExecution = ScheduleTrials(trials, maxDegreeOfParallelism, null);
        return [.. scheduledExecution.TrialCompletions.Select((completion, index) => RequireFinalState(Trials[index], completion))];
    }

    /// <summary>Runs or resumes the trials to their end and returns their final states in trial order.</summary>
    /// <param name="maxDegreeOfParallelism">How many trials may run at once: 1, the default, runs them one after another, and -1 runs one trial per processor.</param>
    /// <param name="initialState">An optional starting state for every trial, permitted only before the experiment first starts.</param>
    /// <remarks>
    /// Every trial runs to its end, as with <see cref="StartTrials"/>. Trial failures are thrown together as an
    /// <see cref="AggregateException"/> in trial order once all trials have ended. Canceling the run's token throws an
    /// <see cref="OperationCanceledException"/>, and no state is returned. A completed experiment returns its final
    /// states again.
    /// </remarks>
    public async Task<ImmutableArray<(ExperimentTrial<TCandidate, TSearchSpace, TProblem, TSearchState, TAlgorithm> Trial, TSearchState State)>> CompleteAsync(
        int maxDegreeOfParallelism = 1, TSearchState? initialState = null)
    {
        var trialTasks = StartTrials(maxDegreeOfParallelism, initialState);
        // Complete and a synchronous enumeration block the caller's thread, so no await of this class resumes on its context.
        try
        {
            return [.. await Task.WhenAll(trialTasks).ConfigureAwait(false)];
        }
        catch
        {
            // Without a canceled trial, every trial has ended and a cancellation came too late to count.
            if (trialTasks.Any(task => task.IsCanceled))
                cancellationToken.ThrowIfCancellationRequested();

            var failures = trialTasks.Select(task => task.Exception).OfType<AggregateException>().SelectMany(exception => exception.InnerExceptions).ToList();
            if (failures.Count > 0)
                throw new AggregateException(failures);

            throw;
        }
    }

    /// <summary>Blocks while <see cref="CompleteAsync"/> runs the trials to their end.</summary>
    public ImmutableArray<(ExperimentTrial<TCandidate, TSearchSpace, TProblem, TSearchState, TAlgorithm> Trial, TSearchState State)> Complete(
        int maxDegreeOfParallelism = 1, TSearchState? initialState = null) =>
        CompleteAsync(maxDegreeOfParallelism, initialState).GetAwaiter().GetResult();

    /// <summary>Asks the active stream to start no further trial and to end each active trial after the state of the iteration in progress.</summary>
    /// <remarks>
    /// The stream ends normally once the active trials have delivered their states, and the experiment is
    /// <see cref="RunLifecycleState.Paused"/>. The request is checked between states, so it cannot end an iteration that
    /// never finishes; cancel the run's token for that. A request while no stream is active has no effect, also while
    /// <see cref="StartTrials"/> or <see cref="CompleteAsync"/> run their trials. Can be called from any thread.
    /// </remarks>
    public void RequestPause()
    {
        lock (sync)
        {
            if (lifecycleState == RunLifecycleState.Running && streaming)
                pauseRequested = true;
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

    // Builds the executors of the trials that have not started, so that their setup errors surface before execution.
    // The experiment is reserved meanwhile and ready again afterwards. A paused experiment has built them already. False
    // for a completed experiment.
    private bool Prepare(TSearchState? initialState)
    {
        lock (sync)
        {
            if (lifecycleState == RunLifecycleState.Completed)
                return false;
            EnsureCanStart(initialState);
            if (lifecycleState == RunLifecycleState.Paused)
                return true;
            lifecycleState = RunLifecycleState.Running;
        }

        try
        {
            for (var trialIndex = 0; trialIndex < Trials.Length; trialIndex++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var trial = Trials[trialIndex];
                if (trialFailures[trialIndex] is not null || trial.Run.LifecycleState != RunLifecycleState.Ready)
                    continue;

                try
                {
                    // Builds the trial's executors. The stream is never read, so the trial stays ready.
                    _ = trial.Run.StreamTrial(initialState);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    trialFailures[trialIndex] = TrialFailure(trial, exception);
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            TransitionFromRunning(RunLifecycleState.Canceled);
            throw;
        }
        catch
        {
            TransitionFromRunning(RunLifecycleState.Failed);
            throw;
        }

        TransitionFromRunning(RunLifecycleState.Ready);
        return true;
    }

    // Reserves the experiment and creates a stream for each trial that has not ended. Null for a completed experiment.
    private ImmutableArray<ScheduledTrial>? Begin(TSearchState? initialState, bool streaming)
    {
        lock (sync)
        {
            if (lifecycleState == RunLifecycleState.Completed)
                return null;
            EnsureCanStart(initialState);
            if (lifecycleState == RunLifecycleState.Ready)
                startState = initialState;
            lifecycleState = RunLifecycleState.Running;
            this.streaming = streaming;
            pauseRequested = false;
        }

        var trials = ImmutableArray.CreateBuilder<ScheduledTrial>(Trials.Length);
        for (var trialIndex = 0; trialIndex < Trials.Length; trialIndex++)
        {
            var trial = Trials[trialIndex];
            if (trialFailures[trialIndex] is { } failure)
            {
                trials.Add(new FailedTrial(trialIndex, failure));
                continue;
            }

            if (startedTrials[trialIndex] && trial.Run.LifecycleState == RunLifecycleState.Completed)
            {
                trials.Add(new EndedTrial(trialIndex));
                continue;
            }

            try
            {
                // Continues a trial the experiment started. Any other must not have been started directly meanwhile.
                trials.Add(new StreamedTrial(trialIndex, startedTrials[trialIndex] ? trial.Run.Stream() : trial.Run.StreamTrial(startState)));
            }
            catch (Exception exception)
            {
                trialFailures[trialIndex] = TrialFailure(trial, exception);
                trials.Add(new FailedTrial(trialIndex, trialFailures[trialIndex]!));
            }
        }

        return trials.MoveToImmutable();
    }

    private void EnsureCanStart(TSearchState? initialState)
    {
        if (lifecycleState == RunLifecycleState.Running)
            throw new InvalidOperationException("This experiment run already has an active execution.");
        if (lifecycleState is not (RunLifecycleState.Ready or RunLifecycleState.Paused))
            throw new InvalidOperationException($"An experiment run cannot continue while its lifecycle state is {lifecycleState}.");
        if (initialState is not null && lifecycleState == RunLifecycleState.Paused)
            throw new InvalidOperationException("An initial state can only be supplied when an experiment run starts.");
        if (lifecycleState == RunLifecycleState.Ready && Trials.Where((_, index) => trialFailures[index] is null).Any(trial => trial.Run.LifecycleState != RunLifecycleState.Ready))
            throw new InvalidOperationException("An experiment run cannot start after one of its trials has been started directly.");
    }

    private async IAsyncEnumerable<(ExperimentTrial<TCandidate, TSearchSpace, TProblem, TSearchState, TAlgorithm> Trial, TSearchState State)> StreamTrials(
        int maxDegreeOfParallelism, TSearchState? initialState, [EnumeratorCancellation] CancellationToken enumerationCancellation = default)
    {
        // Reserved only now, so that a stream that is never read leaves the experiment as it was. A trial started directly
        // after this fails when its worker reads it.
        if (Begin(initialState, streaming: true) is not { } trials)
            yield break;

        var channel = Channel.CreateUnbounded<(ExperimentTrial<TCandidate, TSearchSpace, TProblem, TSearchState, TAlgorithm> Trial, TSearchState State)>(
            new UnboundedChannelOptions { SingleReader = true, SingleWriter = maxDegreeOfParallelism == 1 });
        // Trials run ahead of the consumer, so its token pauses them at once, not only when it asks for the next state.
        var stopOnCancellation = enumerationCancellation.Register(RequestStop);
        var scheduledExecution = ScheduleTrials(trials, maxDegreeOfParallelism, channel.Writer);
        var ended = false;
        // Set with the exception that ends the stream, so that a token canceled after it cannot make the two differ.
        RunLifecycleState? stoppedState = null;
        try
        {
            while (await NextAsync().ConfigureAwait(false) is (var trial, var state))
                yield return (trial, state);

            ended = true;
        }
        finally
        {
            // Before the experiment can start again, which a late cancellation must not pause.
            await stopOnCancellation.DisposeAsync().ConfigureAwait(false);
            if (!ended)
            {
                // The consumer left, a token ended the stream or the workers failed. The active trials pause after their
                // current iteration, and no further trial starts.
                RequestStop();
                await scheduledExecution.WorkersCompletion.ConfigureAwait(false);
                await EndExecution(stoppedState ?? (cancellationToken.IsCancellationRequested ? RunLifecycleState.Canceled : RunLifecycleState.Paused)).ConfigureAwait(false);
            }
        }

        var endState = EndState();
        await EndExecution(endState).ConfigureAwait(false);
        // Canceled after the last check in NextAsync.
        if (endState == RunLifecycleState.Canceled)
            cancellationToken.ThrowIfCancellationRequested();
        if (endState == RunLifecycleState.Failed)
            throw new AggregateException(trialFailures.OfType<Exception>());

        async ValueTask<(ExperimentTrial<TCandidate, TSearchSpace, TProblem, TSearchState, TAlgorithm> Trial, TSearchState State)?> NextAsync()
        {
            var reader = channel.Reader;
            var completed = false;
            while (true)
            {
                // The strongest request decides, so that the end of the stream matches the experiment's state.
                cancellationToken.ThrowIfCancellationRequested();
                if (enumerationCancellation.IsCancellationRequested)
                {
                    // The active trials finish their iteration first. The run's token can still abort them meanwhile.
                    RequestStop();
                    await scheduledExecution.WorkersCompletion.ConfigureAwait(false);
                    cancellationToken.ThrowIfCancellationRequested();
                    stoppedState = RunLifecycleState.Paused;
                    enumerationCancellation.ThrowIfCancellationRequested();
                }

                if (reader.TryRead(out var entry))
                    return entry;
                if (completed)
                    return null;

                try
                {
                    // False once the workers have ended and every state is read. It throws a failure of the workers.
                    completed = !await reader.WaitToReadAsync(enumerationCancellation).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (enumerationCancellation.IsCancellationRequested)
                {
                    // Checked again in order.
                }
                catch
                {
                    stoppedState = RunLifecycleState.Failed;
                    throw;
                }
            }
        }
    }

    // Pauses the active trials of a stream after their current iteration and keeps further trials from starting.
    private void RequestStop()
    {
        lock (sync)
            pauseRequested = true;
    }

    private ScheduledExecution ScheduleTrials(ImmutableArray<ScheduledTrial> trials, int maxDegreeOfParallelism,
        ChannelWriter<(ExperimentTrial<TCandidate, TSearchSpace, TProblem, TSearchState, TAlgorithm> Trial, TSearchState State)>? progressWriter)
    {
        var completionSources = Enumerable.Range(0, trials.Length)
            .Select(_ => new TaskCompletionSource<TrialExecutionResult>(TaskCreationOptions.RunContinuationsAsynchronously))
            .ToImmutableArray();
        var outstandingTrials = trials.Count(static trial => trial is StreamedTrial);
        if (outstandingTrials == 0)
            EndWithoutStream();

        // Trials that ended before keep their outcome, also when the token is canceled now.
        foreach (var trial in trials)
        {
            if (trial is FailedTrial failedTrial)
                completionSources[trial.TrialIndex].SetException(failedTrial.Exception);
            else if (trial is EndedTrial)
                completionSources[trial.TrialIndex].SetResult(new TrialExecutionResult(Trials[trial.TrialIndex].Run.LastState));
        }

        var nextTrialIndex = -1;
        // -1 runs one trial per processor, as Parallel.ForEachAsync does, since every worker keeps its trial's work going.
        var workerCount = Math.Min(maxDegreeOfParallelism == -1 ? Environment.ProcessorCount : maxDegreeOfParallelism, trials.Length);
        // On the pool, so that no trial work runs on the caller's thread. Each worker checks the token itself.
        var workers = Enumerable.Range(0, workerCount).Select(_ => Task.Run(ExecuteTrials, CancellationToken.None)).ToArray();
        var workersCompletion = FinishWorkers(workers, completionSources, progressWriter);

        return new ScheduledExecution(completionSources.Select(source => source.Task).ToImmutableArray(), workersCompletion);

        async Task ExecuteTrials()
        {
            // A canceled token or a pause keeps the remaining trials from starting. FinishWorkers settles them.
            while (!cancellationToken.IsCancellationRequested && !PauseRequested)
            {
                var trialIndex = Interlocked.Increment(ref nextTrialIndex);
                if (trialIndex >= trials.Length)
                    return;

                if (trials[trialIndex] is not StreamedTrial streamedTrial)
                    continue;

                var completionSource = completionSources[trialIndex];
                try
                {
                    var result = await ExecuteTrial(streamedTrial, progressWriter);
                    TrialEnded();
                    completionSource.SetResult(result);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    TrialEnded();
                    completionSource.SetCanceled(cancellationToken);
                    return;
                }
                catch (Exception exception)
                {
                    TrialEnded();
                    completionSource.SetException(exception);
                }
            }
        }

        void TrialEnded()
        {
            if (Interlocked.Decrement(ref outstandingTrials) == 0)
                EndWithoutStream();
        }

        // A stream ends the experiment itself, once its states are read. Otherwise the experiment ends before the last
        // trial's task does, so that a caller who awaited the tasks finds it ended.
        void EndWithoutStream()
        {
            if (progressWriter is null)
                TransitionFromRunning(EndState());
        }
    }

    private async Task<TrialExecutionResult> ExecuteTrial(StreamedTrial streamedTrial,
        ChannelWriter<(ExperimentTrial<TCandidate, TSearchSpace, TProblem, TSearchState, TAlgorithm> Trial, TSearchState State)>? progressWriter)
    {
        var trial = Trials[streamedTrial.TrialIndex];
        var stream = streamedTrial.Stream;
        startedTrials[streamedTrial.TrialIndex] = true;
        try
        {
            while (true)
            {
                // The trial run holds the experiment's token, which aborts it.
                await foreach (var state in stream)
                {
                    progressWriter?.TryWrite((trial, state));
                    // Algorithms compute without awaiting, so a trial would otherwise keep its pool thread until it ends.
                    // With a trial on every pool thread, stream readers, pause requests and timers would have to wait.
                    await Task.Yield();
                    // Checked only now, so that a pause requested while the trial waits for a thread starts no further
                    // iteration. Leaving the loop pauses the trial after the state of its current iteration.
                    if (PauseRequested)
                        break;
                }

                // Only a stream pauses. Without one, a trial paused through its own run continues.
                if (progressWriter is not null || trial.Run.LifecycleState != RunLifecycleState.Paused)
                    break;
                stream = trial.Run.Stream();
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            var failure = TrialFailure(trial, exception);
            trialFailures[streamedTrial.TrialIndex] = failure;
            throw failure;
        }

        // A trial paused while the token is canceled ends canceled without throwing.
        if (trial.Run.LifecycleState == RunLifecycleState.Canceled)
            throw new OperationCanceledException(cancellationToken);

        return new TrialExecutionResult(trial.Run.LastState);
    }

    private static ExperimentTrialException TrialFailure(ExperimentTrial<TCandidate, TSearchSpace, TProblem, TSearchState, TAlgorithm> trial, Exception exception) =>
        new(trial.ProblemPosition, trial.ParameterCandidateIndex, trial.Repetition, exception);

    private static async Task<(ExperimentTrial<TCandidate, TSearchSpace, TProblem, TSearchState, TAlgorithm> Trial, TSearchState State)> RequireFinalState(
        ExperimentTrial<TCandidate, TSearchSpace, TProblem, TSearchState, TAlgorithm> trial, Task<TrialExecutionResult> completion)
    {
        var result = await completion.ConfigureAwait(false);
        if (result.FinalState is null)
            throw TrialFailure(trial, new InvalidOperationException("The algorithm did not yield a search state."));

        return (trial, result.FinalState);
    }

    private async Task FinishWorkers(Task[] workers, ImmutableArray<TaskCompletionSource<TrialExecutionResult>> completionSources,
        ChannelWriter<(ExperimentTrial<TCandidate, TSearchSpace, TProblem, TSearchState, TAlgorithm> Trial, TSearchState State)>? progressWriter)
    {
        Exception? workerFailure = null;
        try
        {
            await Task.WhenAll(workers).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            workerFailure = exception;
        }

        // Canceled before every trial started. A stream ends the experiment itself.
        if (progressWriter is null)
            await EndExecution(EndState()).ConfigureAwait(false);

        foreach (var completionSource in completionSources)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                completionSource.TrySetCanceled(cancellationToken);
            }
            else if (workerFailure is not null)
            {
                completionSource.TrySetException(workerFailure);
            }
            else
            {
                // Only a stream leaves trials unstarted, and it reads no trial task.
                completionSource.TrySetException(new InvalidOperationException("The experiment trial was not scheduled."));
            }

            // A stream reports the failures of its trials itself.
            if (progressWriter is not null)
                _ = completionSource.Task.Exception;
        }

        progressWriter?.TryComplete(workerFailure);
    }

    // A canceled experiment cannot continue, so its paused trials end with it. Each sees the canceled token before its
    // next iteration and disposes its iterator.
    private async Task EndExecution(RunLifecycleState endState)
    {
        if (endState == RunLifecycleState.Canceled)
        {
            foreach (var trial in Trials.Where(trial => trial.Run.LifecycleState == RunLifecycleState.Paused))
            {
                // On the pool, because disposing the iterator can await on the context of the calling thread.
                await Task.Run(() => (Task)trial.Run.CompleteAsync(), CancellationToken.None).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }
        }

        TransitionFromRunning(endState);
    }

    // An experiment ends once each of its trials has completed or failed. Until then a canceled token cancels it, and
    // otherwise it is paused.
    private RunLifecycleState EndState()
    {
        if (Trials.Where((_, index) => trialFailures[index] is null).Any(trial => trial.Run.LifecycleState != RunLifecycleState.Completed))
            return cancellationToken.IsCancellationRequested ? RunLifecycleState.Canceled : RunLifecycleState.Paused;

        return trialFailures.Any(failure => failure is not null) ? RunLifecycleState.Failed : RunLifecycleState.Completed;
    }

    private void TransitionFromRunning(RunLifecycleState next)
    {
        lock (sync)
        {
            if (lifecycleState == RunLifecycleState.Running)
                lifecycleState = next;
        }
    }

    private abstract record ScheduledTrial(int TrialIndex);
    private sealed record StreamedTrial(int TrialIndex, ExecutionStream<TSearchState> Stream) : ScheduledTrial(TrialIndex);
    private sealed record EndedTrial(int TrialIndex) : ScheduledTrial(TrialIndex);
    private sealed record FailedTrial(int TrialIndex, Exception Exception) : ScheduledTrial(TrialIndex);
    private sealed record ScheduledExecution(ImmutableArray<Task<TrialExecutionResult>> TrialCompletions, Task WorkersCompletion);
    private sealed record TrialExecutionResult(TSearchState? FinalState);
}

public sealed class ExperimentTrial<TCandidate, TSearchSpace, TProblem, TSearchState, TAlgorithm>
    where TSearchSpace : class, ISearchSpace<TCandidate>
    where TProblem : class, IProblem<TCandidate, TSearchSpace>
    where TSearchState : class, ISearchState
    where TAlgorithm : class, IAlgorithm<TCandidate, TSearchState>
{
    /// <summary>The problem this trial runs on.</summary>
    public TProblem Problem => Run.Problem;

    /// <summary>The zero-based position of the problem in the run.</summary>
    public int ProblemPosition { get; }

    /// <summary>The zero-based index of the parameter candidate across the experiment's grids.</summary>
    public int ParameterCandidateIndex { get; }

    /// <summary>The zero-based repetition index for this parameter candidate and problem.</summary>
    public int Repetition { get; }

    /// <summary>The parameter candidate before run-time substitutions are applied.</summary>
    public TAlgorithm Algorithm { get; }

    /// <summary>The varied parameters by path in first declaration order, with values read after variation and before substitutions are applied.</summary>
    /// <remarks>
    /// A descriptor dimension reports the parameter's name as its path. A list parameter reports the configuration's stored
    /// <see cref="IReadOnlyList{T}"/>. Read it through the parameter's typed <see cref="IParameter{TOwner, TValue}"/> form to
    /// get a <see cref="ValueArray{T}"/>.
    /// </remarks>
    public ImmutableArray<ParameterValue> Settings { get; }

    /// <summary>The independent algorithm run that executes this trial and owns its results.</summary>
    public AlgorithmRun<TCandidate, TSearchSpace, TProblem, TSearchState> Run { get; }

    internal ExperimentTrial(int problemPosition, int parameterCandidateIndex, int repetition, TAlgorithm algorithm, ImmutableArray<ParameterValue> settings,
        AlgorithmRun<TCandidate, TSearchSpace, TProblem, TSearchState> run)
    {
        ProblemPosition = problemPosition;
        ParameterCandidateIndex = parameterCandidateIndex;
        Repetition = repetition;
        Algorithm = algorithm;
        Settings = settings;
        Run = run;
    }
}

/// <summary>Reports a trial setup or execution failure with the affected trial positions.</summary>
public sealed class ExperimentTrialException : Exception
{
    /// <summary>The problem position. Failure to apply substitutions reports the first problem because all problems share the result of applying them.</summary>
    public int ProblemPosition { get; }

    /// <summary>The global parameter candidate index across the experiment's grids.</summary>
    public int ParameterCandidateIndex { get; }

    /// <summary>The repetition position. A substitution or configuration validation failure reports the first repetition it affects.</summary>
    public int Repetition { get; }

    /// <summary>Creates a trial failure with its zero-based positions and underlying exception.</summary>
    public ExperimentTrialException(int problemPosition, int parameterCandidateIndex, int repetition, Exception innerException)
        : base($"Experiment trial for problem {problemPosition}, parameter candidate {parameterCandidateIndex}, repetition {repetition} failed.", innerException)
    {
        ProblemPosition = problemPosition;
        ParameterCandidateIndex = parameterCandidateIndex;
        Repetition = repetition;
    }
}
