using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Algorithms;

public static class AlgorithmExtensions
{
    extension<TCandidate, TSearchState>(IAlgorithm<TCandidate, TSearchState> algorithm)
        where TSearchState : class, ISearchState
    {
        /// <summary>Creates a ready run, applying the supplied substitutions before validating the resulting configuration.</summary>
        /// <param name="problem">The problem the run is created for; its search space is what the check runs against.</param>
        /// <param name="random">The run's random source.</param>
        /// <param name="substitutions">
        /// Optional analyzers, counter and duration substitutions (<c>Counting</c>, <c>Timing</c>), clocks that observe, or other
        /// substitutions, expanded and applied together in one call. A later entry sits closer to its target. Shared single
        /// substitutions apply once at their last position. Named targets must come from this configuration, after any
        /// budgets, such as <c>limited.Algorithm.Iterations</c>.
        /// </param>
        /// <param name="validate">
        /// Checks every configuration reachable from the algorithm before the run is created, and throws when one
        /// declares an invariant this search space contradicts or was not written for this run at all. Pass
        /// <see langword="false"/> to skip the check when deliberately running a configuration whose declared
        /// contracts do not hold.
        /// </param>
        /// <param name="cancellationToken">
        /// Aborts the run, also in the middle of an iteration. Operators and problems receive this token, and reading the run
        /// then throws an <see cref="OperationCanceledException"/> that carries it. Pause a run with
        /// <see cref="AlgorithmRun.RequestPause"/> instead.
        /// </param>
        /// <returns>A run in <see cref="RunLifecycleState.Ready"/>; execution starts when a stream is first read.</returns>
        /// <remarks>
        /// The run uses the resulting configuration graph. Its nodes follow the ordinary configuration persistence rules.
        /// After validation, the run checks that the configuration can hold each supplied result-producing node, such
        /// as an analyzer or a clock that observes. A reachable declared delegate may assemble the node during execution.
        /// </remarks>
        /// <exception cref="InvalidOperationException">
        /// A substitution cannot be applied, validation fails, or a supplied result-producing definition is provably absent.
        /// </exception>
        public AlgorithmRun<TCandidate, TSearchSpace, TProblem, TSearchState> CreateRun<TProblem, TSearchSpace>(
            Problem<TProblem, TCandidate, TSearchSpace> problem, IRandomNumberGenerator random, IReadOnlyList<ISubstitution>? substitutions = null, bool validate = true,
            CancellationToken cancellationToken = default)
            where TProblem : Problem<TProblem, TCandidate, TSearchSpace>
            where TSearchSpace : class, ISearchSpace<TCandidate> =>
            CreateRunWithSubstitutions<TCandidate, TSearchSpace, TProblem, TSearchState>(algorithm, (TProblem)problem, random, substitutions, validate, cancellationToken);

        /// <summary>Creates a fresh run and starts a single-consumer stream; stopping consumption pauses that run.</summary>
        /// <param name="problem">The problem whose search space and contracts are used for validation.</param>
        /// <param name="random">The new run's random source.</param>
        /// <param name="initialState">An optional starting state.</param>
        /// <param name="cancellationToken">Cancels the run, also in the middle of an iteration, by throwing an <see cref="OperationCanceledException"/>.</param>
        /// <param name="validate">Whether to validate the configuration before starting the run.</param>
        /// <remarks>
        /// Keep an explicit run to resume execution or read analysis results.
        /// <para>
        /// The thread that asks for a state computes it. Read the whole stream inside <see cref="Task.Run(Func{Task})"/> to
        /// keep the calling thread free or to overlap several runs.
        /// </para>
        /// </remarks>
        public ExecutionStream<TSearchState> RunStreaming<TProblem, TSearchSpace>(
            Problem<TProblem, TCandidate, TSearchSpace> problem, IRandomNumberGenerator random, TSearchState? initialState = null, CancellationToken cancellationToken = default, bool validate = true)
            where TProblem : Problem<TProblem, TCandidate, TSearchSpace>
            where TSearchSpace : class, ISearchSpace<TCandidate>
        {
            var run = algorithm.CreateRun(problem, random, validate: validate, cancellationToken: cancellationToken);
            return run.Stream(initialState);
        }

        /// <summary>Creates a fresh run and consumes it to its last yielded state.</summary>
        /// <param name="problem">The problem whose search space and contracts are used for validation.</param>
        /// <param name="random">The new run's random source.</param>
        /// <param name="initialState">An optional starting state.</param>
        /// <param name="cancellationToken">Cancels the run, also in the middle of an iteration, by throwing an <see cref="OperationCanceledException"/>.</param>
        /// <param name="validate">Whether to validate the configuration before starting the run.</param>
        /// <remarks>
        /// Keep an explicit run to read analysis results. Execution yielding no state has no last state.
        /// <para>
        /// The calling thread does the work, so the returned task is usually already completed. Call this method inside
        /// <see cref="Task.Run{TResult}(Func{Task{TResult}})"/> to keep that thread free or to overlap several runs.
        /// </para>
        /// </remarks>
        public async Task<TSearchState> RunToCompletionAsync<TProblem, TSearchSpace>(
            Problem<TProblem, TCandidate, TSearchSpace> problem, IRandomNumberGenerator random, TSearchState? initialState = null, CancellationToken cancellationToken = default, bool validate = true)
            where TProblem : Problem<TProblem, TCandidate, TSearchSpace>
            where TSearchSpace : class, ISearchSpace<TCandidate>
        {
            var run = algorithm.CreateRun(problem, random, validate: validate, cancellationToken: cancellationToken);
            return await run.CompleteAsync(initialState);
        }

        /// <summary>Creates a fresh run and blocks until execution ends, returning its last yielded state.</summary>
        /// <param name="problem">The problem whose search space and contracts are used for validation.</param>
        /// <param name="random">The new run's random source.</param>
        /// <param name="initialState">An optional starting state.</param>
        /// <param name="cancellationToken">Cancels the run, also in the middle of an iteration, by throwing an <see cref="OperationCanceledException"/>.</param>
        /// <param name="validate">Whether to validate the configuration before starting the run.</param>
        /// <remarks>
        /// Keep an explicit run to read analysis results. Execution yielding no state has no last state.
        /// <para>
        /// Do not call this method on a user interface thread. An algorithm that awaits would wait forever for the thread
        /// that this method blocks.
        /// </para>
        /// </remarks>
        public TSearchState RunToCompletion<TProblem, TSearchSpace>(
            Problem<TProblem, TCandidate, TSearchSpace> problem, IRandomNumberGenerator random, TSearchState? initialState = null, CancellationToken cancellationToken = default, bool validate = true)
            where TProblem : Problem<TProblem, TCandidate, TSearchSpace>
            where TSearchSpace : class, ISearchSpace<TCandidate>
        {
            var run = algorithm.CreateRun(problem, random, validate: validate, cancellationToken: cancellationToken);
            return run.Complete(initialState);
        }
    }

    /// <remarks>
    /// For a problem held behind its interface. The run is then typed at the interface, so an operator written for one
    /// specific problem will not bind. Passing a problem by its own type selects the overload above instead.
    /// </remarks>
    extension<TCandidate, TSearchState>(IAlgorithm<TCandidate, TSearchState> algorithm)
        where TSearchState : class, ISearchState
    {
        /// <summary>Creates a ready run, applying the supplied substitutions before validating the resulting configuration.</summary>
        /// <param name="problem">The problem the run is created for; its search space is what the check runs against.</param>
        /// <param name="random">The run's random source.</param>
        /// <param name="substitutions">
        /// Optional analyzers, counter and duration substitutions (<c>Counting</c>, <c>Timing</c>), clocks that observe, or other
        /// substitutions, expanded and applied together in one call. A later entry sits closer to its target. Shared single
        /// substitutions apply once at their last position. Named targets must come from this configuration, after any
        /// budgets, such as <c>limited.Algorithm.Iterations</c>.
        /// </param>
        /// <param name="validate">
        /// Checks every configuration reachable from the algorithm before the run is created, and throws when one
        /// declares an invariant this search space contradicts or was not written for this run at all. Pass
        /// <see langword="false"/> to skip the check when deliberately running a configuration whose declared
        /// contracts do not hold.
        /// </param>
        /// <param name="cancellationToken">
        /// Aborts the run, also in the middle of an iteration. Operators and problems receive this token, and reading the run
        /// then throws an <see cref="OperationCanceledException"/> that carries it. Pause a run with
        /// <see cref="AlgorithmRun.RequestPause"/> instead.
        /// </param>
        /// <returns>A run in <see cref="RunLifecycleState.Ready"/>; execution starts when a stream is first read.</returns>
        /// <remarks>
        /// The run uses the resulting configuration graph. Its nodes follow the ordinary configuration persistence rules.
        /// After validation, the run checks that the configuration can hold each supplied result-producing node, such
        /// as an analyzer or a clock that observes. A reachable declared delegate may assemble the node during execution.
        /// </remarks>
        /// <exception cref="InvalidOperationException">
        /// A substitution cannot be applied, validation fails, or a supplied result-producing definition is provably absent.
        /// </exception>
        public AlgorithmRun<TCandidate, TSearchSpace, IProblem<TCandidate, TSearchSpace>, TSearchState> CreateRun<TSearchSpace>(
            IProblem<TCandidate, TSearchSpace> problem, IRandomNumberGenerator random, IReadOnlyList<ISubstitution>? substitutions = null, bool validate = true,
            CancellationToken cancellationToken = default)
            where TSearchSpace : class, ISearchSpace<TCandidate> =>
            CreateRunWithSubstitutions<TCandidate, TSearchSpace, IProblem<TCandidate, TSearchSpace>, TSearchState>(algorithm, problem, random, substitutions, validate, cancellationToken);

        /// <summary>Creates a fresh run and starts a single-consumer stream; stopping consumption pauses that run.</summary>
        /// <param name="problem">The problem whose search space and contracts are used for validation.</param>
        /// <param name="random">The new run's random source.</param>
        /// <param name="initialState">An optional starting state.</param>
        /// <param name="cancellationToken">Cancels the run, also in the middle of an iteration, by throwing an <see cref="OperationCanceledException"/>.</param>
        /// <param name="validate">Whether to validate the configuration before starting the run.</param>
        /// <remarks>
        /// Keep an explicit run to resume execution or read analysis results.
        /// <para>
        /// The thread that asks for a state computes it. Read the whole stream inside <see cref="Task.Run(Func{Task})"/> to
        /// keep the calling thread free or to overlap several runs.
        /// </para>
        /// </remarks>
        public ExecutionStream<TSearchState> RunStreaming<TSearchSpace>(
            IProblem<TCandidate, TSearchSpace> problem, IRandomNumberGenerator random, TSearchState? initialState = null, CancellationToken cancellationToken = default, bool validate = true)
            where TSearchSpace : class, ISearchSpace<TCandidate>
        {
            var run = algorithm.CreateRun(problem, random, validate: validate, cancellationToken: cancellationToken);
            return run.Stream(initialState);
        }

        /// <summary>Creates a fresh run and consumes it to its last yielded state.</summary>
        /// <param name="problem">The problem whose search space and contracts are used for validation.</param>
        /// <param name="random">The new run's random source.</param>
        /// <param name="initialState">An optional starting state.</param>
        /// <param name="cancellationToken">Cancels the run, also in the middle of an iteration, by throwing an <see cref="OperationCanceledException"/>.</param>
        /// <param name="validate">Whether to validate the configuration before starting the run.</param>
        /// <remarks>
        /// Keep an explicit run to read analysis results. Execution yielding no state has no last state.
        /// <para>
        /// The calling thread does the work, so the returned task is usually already completed. Call this method inside
        /// <see cref="Task.Run{TResult}(Func{Task{TResult}})"/> to keep that thread free or to overlap several runs.
        /// </para>
        /// </remarks>
        public async Task<TSearchState> RunToCompletionAsync<TSearchSpace>(
            IProblem<TCandidate, TSearchSpace> problem, IRandomNumberGenerator random, TSearchState? initialState = null, CancellationToken cancellationToken = default, bool validate = true)
            where TSearchSpace : class, ISearchSpace<TCandidate>
        {
            var run = algorithm.CreateRun(problem, random, validate: validate, cancellationToken: cancellationToken);
            return await run.CompleteAsync(initialState);
        }

        /// <summary>Creates a fresh run and blocks until execution ends, returning its last yielded state.</summary>
        /// <param name="problem">The problem whose search space and contracts are used for validation.</param>
        /// <param name="random">The new run's random source.</param>
        /// <param name="initialState">An optional starting state.</param>
        /// <param name="cancellationToken">Cancels the run, also in the middle of an iteration, by throwing an <see cref="OperationCanceledException"/>.</param>
        /// <param name="validate">Whether to validate the configuration before starting the run.</param>
        /// <remarks>
        /// Keep an explicit run to read analysis results. Execution yielding no state has no last state.
        /// <para>
        /// Do not call this method on a user interface thread. An algorithm that awaits would wait forever for the thread
        /// that this method blocks.
        /// </para>
        /// </remarks>
        public TSearchState RunToCompletion<TSearchSpace>(
            IProblem<TCandidate, TSearchSpace> problem, IRandomNumberGenerator random, TSearchState? initialState = null, CancellationToken cancellationToken = default, bool validate = true)
            where TSearchSpace : class, ISearchSpace<TCandidate>
        {
            var run = algorithm.CreateRun(problem, random, validate: validate, cancellationToken: cancellationToken);
            return run.Complete(initialState);
        }
    }

    internal static AlgorithmRun<TCandidate, TSearchSpace, TProblem, TSearchState> CreateRunWithSubstitutions<TCandidate, TSearchSpace, TProblem, TSearchState>(
        IAlgorithm<TCandidate, TSearchState> algorithm, TProblem problem, IRandomNumberGenerator random, IReadOnlyList<ISubstitution>? substitutions, bool validate,
        CancellationToken cancellationToken)
        where TSearchSpace : class, ISearchSpace<TCandidate>
        where TProblem : class, IProblem<TCandidate, TSearchSpace>
        where TSearchState : class, ISearchState
    {
        var algorithmWithSubstitutions = ApplySubstitutions(algorithm, substitutions);
        if (validate)
            ValidateConfiguration<TCandidate, TSearchSpace, TProblem, TSearchState>(algorithmWithSubstitutions, problem);
        return CreateRunAndCheckRequiredNodes<TCandidate, TSearchSpace, TProblem, TSearchState>(algorithmWithSubstitutions, problem, random, substitutions, cancellationToken);
    }

    internal static IAlgorithm<TCandidate, TSearchState> ApplySubstitutions<TCandidate, TSearchState>(
        IAlgorithm<TCandidate, TSearchState> algorithm, IReadOnlyList<ISubstitution>? substitutions)
        where TSearchState : class, ISearchState
    {
        return substitutions is { Count: > 0 } ? algorithm.Substitute(substitutions) : algorithm;
    }

    internal static void ValidateConfiguration<TCandidate, TSearchSpace, TProblem, TSearchState>(
        IAlgorithm<TCandidate, TSearchState> algorithm, TProblem problem)
        where TSearchSpace : class, ISearchSpace<TCandidate>
        where TProblem : class, IProblem<TCandidate, TSearchSpace>
        where TSearchState : class, ISearchState
    {
        SearchConfigurationValidation
            .Validate(algorithm, problem, ExecutionSignature.For<TSearchSpace, TProblem, TSearchState>())
            .ThrowIfInvalid();
    }

    internal static AlgorithmRun<TCandidate, TSearchSpace, TProblem, TSearchState> CreateRunAndCheckRequiredNodes<TCandidate, TSearchSpace, TProblem, TSearchState>(
        IAlgorithm<TCandidate, TSearchState> algorithm, TProblem problem, IRandomNumberGenerator random, IReadOnlyList<ISubstitution>? substitutions,
        CancellationToken cancellationToken)
        where TSearchSpace : class, ISearchSpace<TCandidate>
        where TProblem : class, IProblem<TCandidate, TSearchSpace>
        where TSearchState : class, ISearchState
    {
        var run = new AlgorithmRun<TCandidate, TSearchSpace, TProblem, TSearchState>(algorithm, problem, random, cancellationToken);
        foreach (var substitution in substitutions ?? [])
            if (substitution is IConfigurationNode node)
                run.RequireHeld(node);
        return run;
    }
}
