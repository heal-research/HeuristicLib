using System.Runtime.CompilerServices;
using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Experiments;

public static class ExperimentExtensions
{
    extension<TSelf, TCandidate, TSearchState>(Algorithm<TSelf, TCandidate, TSearchState> algorithm)
        where TSelf : Algorithm<TSelf, TCandidate, TSearchState>
        where TSearchState : class, ISearchState
    {
        /// <summary>Starts a grid with this algorithm as its prototype.</summary>
        public ParameterGrid<TCandidate, TSelf, TSearchState> AsParameterGrid() => new(algorithm.Self);

        /// <summary>Creates an experiment that repeats this configuration on each problem.</summary>
        public Experiment<TCandidate, TSelf, TSearchState> Repeat(int repetitions)
        {
            var grid = algorithm.AsParameterGrid();
            return Experiment.Create(grid, repetitions);
        }
    }

    extension<TCandidate, TSearchState>(IAlgorithm<TCandidate, TSearchState> algorithm)
        where TSearchState : class, ISearchState
    {
        /// <summary>Starts a grid typed by the algorithm interface.</summary>
        public ParameterGrid<TCandidate, IAlgorithm<TCandidate, TSearchState>, TSearchState> AsParameterGrid() => new(algorithm);

        /// <summary>Creates an experiment that repeats this configuration on each problem.</summary>
        public Experiment<TCandidate, IAlgorithm<TCandidate, TSearchState>, TSearchState> Repeat(int repetitions)
        {
            var grid = algorithm.AsParameterGrid();
            return Experiment.Create(grid, repetitions);
        }
    }

    extension<TCandidate, TAlgorithm, TSearchState>(ParameterGrid<TCandidate, TAlgorithm, TSearchState> grid)
        where TAlgorithm : class, IAlgorithm<TCandidate, TSearchState>
        where TSearchState : class, ISearchState
    {
        /// <summary>Adds a labelled dimension for the parameter a path names, such as a setting of a child configuration.</summary>
        /// <remarks>
        /// The path must resolve on the prototype, and is followed again on each parameter candidate. Each value changes the
        /// configuration that declares the parameter wherever the graph holds it. Vary a configuration before the parameters
        /// inside it: a later dimension that replaces it discards the value set here, and a path that does not resolve fails
        /// the parameter candidate. Numbers convert as they do for <c>WithParameterValue</c>, so integers fit a real
        /// parameter, and trial settings hold the converted value.
        /// </remarks>
        /// <exception cref="ArgumentException">The path does not resolve on the prototype, or the values are empty or do not fit its type.</exception>
        // A typed path also fits here, and a list such as [1, 0.5] would be ambiguous between its element type and the declared one.
        [OverloadResolutionPriority(-1)]
        public ParameterGrid<TCandidate, TAlgorithm, TSearchState> VaryBy<TValue>(ParameterPath path, IReadOnlyList<TValue> values)
        {
            var target = ParameterPathResolution.Resolve(grid.Prototype, path);
            var snapshot = ParameterGrid<TCandidate, TAlgorithm, TSearchState>.SnapshotValues(values, $"parameter '{path.Text}'");
            foreach (var value in snapshot)
                ParameterPathResolution.Fit(target, value, path.Text);
            return grid.AddDimension(new PathDimension<TAlgorithm, TValue>(path, target.Parameter, snapshot));
        }
    }

    extension<TCandidate, TAlgorithm, TSearchState, TOwner, TValue>(ParameterGrid<TCandidate, TAlgorithm, TSearchState> grid)
        where TAlgorithm : class, IAlgorithm<TCandidate, TSearchState>, TOwner
        where TSearchState : class, ISearchState
        where TOwner : class, IConfigurationNode
    {
        /// <summary>Adds a labelled dimension using a typed parameter descriptor, which may be declared on an ancestor type.</summary>
        /// <remarks>The descriptor is a path of one step, so this adds the same dimension as that path.</remarks>
        /// <exception cref="ArgumentException">The prototype does not declare the descriptor, or the value list is empty.</exception>
        public ParameterGrid<TCandidate, TAlgorithm, TSearchState> VaryBy(IParameter<TOwner, TValue> parameter, IReadOnlyList<TValue> values)
        {
            return grid.VaryBy(new ParameterPath<TOwner, TValue>(parameter), values);
        }

        /// <summary>Adds a labelled dimension for the parameter a path composed from descriptors names.</summary>
        /// <remarks>
        /// The path fixes the value type, so <c>[1, 0.5]</c> mixes a count and a fraction for a <c>CountOrFraction</c>.
        /// Otherwise this adds the dimension that the untyped path adds.
        /// </remarks>
        /// <exception cref="ArgumentException">The path does not resolve on the prototype, or the value list is empty.</exception>
        public ParameterGrid<TCandidate, TAlgorithm, TSearchState> VaryBy(ParameterPath<TOwner, TValue> path, IReadOnlyList<TValue> values)
        {
            return grid.VaryBy((ParameterPath)path, values);
        }
    }

    extension<TCandidate, TSearchSpace, TProblem, TSearchState, TAlgorithm>(Experiment<TCandidate, TAlgorithm, TSearchState> experiment)
        where TSearchSpace : class, ISearchSpace<TCandidate>
        where TProblem : Problem<TProblem, TCandidate, TSearchSpace>
        where TSearchState : class, ISearchState
        where TAlgorithm : class, IAlgorithm<TCandidate, TSearchState>
    {
        /// <summary>Creates a ready run on one problem, applying substitutions and optionally validating each parameter candidate.</summary>
        /// <remarks>
        /// The cancellation token aborts every trial, also in the middle of an iteration. Each trial's run receives it.
        /// Pause the run with <c>RequestPause</c> instead.
        /// </remarks>
        public ExperimentRun<TCandidate, TSearchSpace, TProblem, TSearchState, TAlgorithm> CreateRun(
            Problem<TProblem, TCandidate, TSearchSpace> problem, IRandomNumberGenerator random, IReadOnlyList<ISubstitution>? substitutions = null, bool validate = true,
            CancellationToken cancellationToken = default) =>
            experiment.CreateRun([problem], random, substitutions, validate, cancellationToken);

        /// <summary>Creates a ready run over the supplied problems, applying substitutions once per parameter candidate and optionally validating each problem and parameter candidate.</summary>
        /// <remarks>
        /// The cancellation token aborts every trial, also in the middle of an iteration. Each trial's run receives it.
        /// Pause the run with <c>RequestPause</c> instead.
        /// </remarks>
        public ExperimentRun<TCandidate, TSearchSpace, TProblem, TSearchState, TAlgorithm> CreateRun(
            IReadOnlyList<Problem<TProblem, TCandidate, TSearchSpace>> problems, IRandomNumberGenerator random, IReadOnlyList<ISubstitution>? substitutions = null, bool validate = true,
            CancellationToken cancellationToken = default)
        {
            var problemSnapshot = problems.Select(problem => (TProblem)problem).ToImmutableArray();
            return new(experiment, problemSnapshot, random, substitutions, validate, cancellationToken);
        }

        /// <summary>Creates a fresh run and streams states from its trials.</summary>
        /// <remarks>The token aborts the run, as for <c>CreateRun</c>. Create the run yourself to pause and resume it.</remarks>
        public ExecutionStream<(ExperimentTrial<TCandidate, TSearchSpace, TProblem, TSearchState, TAlgorithm> Trial, TSearchState State)> RunStreaming(
            Problem<TProblem, TCandidate, TSearchSpace> problem, IRandomNumberGenerator random, int maxDegreeOfParallelism = 1, TSearchState? initialState = null, CancellationToken cancellationToken = default, bool validate = true)
        {
            var run = experiment.CreateRun(problem, random, validate: validate, cancellationToken: cancellationToken);
            return run.Stream(maxDegreeOfParallelism, initialState);
        }

        /// <summary>Creates a fresh run and starts its trials, returning one task per trial in trial order.</summary>
        /// <remarks>The token aborts the run, as for <c>CreateRun</c>.</remarks>
        public ImmutableArray<Task<(ExperimentTrial<TCandidate, TSearchSpace, TProblem, TSearchState, TAlgorithm> Trial, TSearchState State)>> RunAsTasks(
            Problem<TProblem, TCandidate, TSearchSpace> problem, IRandomNumberGenerator random, int maxDegreeOfParallelism = 1, TSearchState? initialState = null, CancellationToken cancellationToken = default, bool validate = true)
        {
            var run = experiment.CreateRun(problem, random, validate: validate, cancellationToken: cancellationToken);
            return run.StartTrials(maxDegreeOfParallelism, initialState);
        }

        /// <summary>Creates a fresh run and asynchronously collects the final state of each trial in trial order.</summary>
        /// <remarks>The token aborts the run, as for <c>CreateRun</c>.</remarks>
        public Task<ImmutableArray<(ExperimentTrial<TCandidate, TSearchSpace, TProblem, TSearchState, TAlgorithm> Trial, TSearchState State)>> RunToCompletionAsync(
            Problem<TProblem, TCandidate, TSearchSpace> problem, IRandomNumberGenerator random, int maxDegreeOfParallelism = 1, TSearchState? initialState = null, CancellationToken cancellationToken = default, bool validate = true)
        {
            var run = experiment.CreateRun(problem, random, validate: validate, cancellationToken: cancellationToken);
            return run.CompleteAsync(maxDegreeOfParallelism, initialState);
        }

        /// <summary>Creates a fresh run and blocks until it has collected the final state of each trial in trial order.</summary>
        /// <remarks>The token aborts the run, as for <c>CreateRun</c>.</remarks>
        public ImmutableArray<(ExperimentTrial<TCandidate, TSearchSpace, TProblem, TSearchState, TAlgorithm> Trial, TSearchState State)> RunToCompletion(
            Problem<TProblem, TCandidate, TSearchSpace> problem, IRandomNumberGenerator random, int maxDegreeOfParallelism = 1, TSearchState? initialState = null, CancellationToken cancellationToken = default, bool validate = true)
        {
            var run = experiment.CreateRun(problem, random, validate: validate, cancellationToken: cancellationToken);
            return run.Complete(maxDegreeOfParallelism, initialState);
        }
    }

    /// <remarks>
    /// For a problem held behind its interface. The run is then typed at the interface rather than at the concrete
    /// problem.
    /// </remarks>
    extension<TCandidate, TSearchSpace, TSearchState, TAlgorithm>(Experiment<TCandidate, TAlgorithm, TSearchState> experiment)
        where TSearchSpace : class, ISearchSpace<TCandidate>
        where TSearchState : class, ISearchState
        where TAlgorithm : class, IAlgorithm<TCandidate, TSearchState>
    {
        /// <summary>Creates a ready run bound to the problem interface, applying substitutions and optionally validating each parameter candidate.</summary>
        /// <remarks>
        /// The cancellation token aborts every trial, also in the middle of an iteration. Each trial's run receives it.
        /// Pause the run with <c>RequestPause</c> instead.
        /// </remarks>
        public ExperimentRun<TCandidate, TSearchSpace, IProblem<TCandidate, TSearchSpace>, TSearchState, TAlgorithm> CreateRun(
            IProblem<TCandidate, TSearchSpace> problem, IRandomNumberGenerator random, IReadOnlyList<ISubstitution>? substitutions = null, bool validate = true,
            CancellationToken cancellationToken = default) =>
            experiment.CreateRun([problem], random, substitutions, validate, cancellationToken);

        /// <summary>Creates a ready run over problems that share a candidate and search-space type, applying substitutions once per parameter candidate and optionally validating each problem and parameter candidate.</summary>
        /// <remarks>
        /// The cancellation token aborts every trial, also in the middle of an iteration. Each trial's run receives it.
        /// Pause the run with <c>RequestPause</c> instead.
        /// </remarks>
        public ExperimentRun<TCandidate, TSearchSpace, IProblem<TCandidate, TSearchSpace>, TSearchState, TAlgorithm> CreateRun(
            IReadOnlyList<IProblem<TCandidate, TSearchSpace>> problems, IRandomNumberGenerator random, IReadOnlyList<ISubstitution>? substitutions = null, bool validate = true,
            CancellationToken cancellationToken = default)
        {
            var problemSnapshot = problems.ToImmutableArray();
            return new(experiment, problemSnapshot, random, substitutions, validate, cancellationToken);
        }

        /// <summary>Creates a fresh run bound to the problem interface and streams states from its trials.</summary>
        /// <remarks>The token aborts the run, as for <c>CreateRun</c>. Create the run yourself to pause and resume it.</remarks>
        public ExecutionStream<(ExperimentTrial<TCandidate, TSearchSpace, IProblem<TCandidate, TSearchSpace>, TSearchState, TAlgorithm> Trial, TSearchState State)> RunStreaming(
            IProblem<TCandidate, TSearchSpace> problem, IRandomNumberGenerator random, int maxDegreeOfParallelism = 1, TSearchState? initialState = null, CancellationToken cancellationToken = default, bool validate = true)
        {
            var run = experiment.CreateRun(problem, random, validate: validate, cancellationToken: cancellationToken);
            return run.Stream(maxDegreeOfParallelism, initialState);
        }

        /// <summary>Creates a fresh run bound to the problem interface and starts its trials, returning one task per trial in trial order.</summary>
        /// <remarks>The token aborts the run, as for <c>CreateRun</c>.</remarks>
        public ImmutableArray<Task<(ExperimentTrial<TCandidate, TSearchSpace, IProblem<TCandidate, TSearchSpace>, TSearchState, TAlgorithm> Trial, TSearchState State)>> RunAsTasks(
            IProblem<TCandidate, TSearchSpace> problem, IRandomNumberGenerator random, int maxDegreeOfParallelism = 1, TSearchState? initialState = null, CancellationToken cancellationToken = default, bool validate = true)
        {
            var run = experiment.CreateRun(problem, random, validate: validate, cancellationToken: cancellationToken);
            return run.StartTrials(maxDegreeOfParallelism, initialState);
        }

        /// <summary>Creates a fresh run bound to the problem interface and asynchronously collects the final state of each trial in trial order.</summary>
        /// <remarks>The token aborts the run, as for <c>CreateRun</c>.</remarks>
        public Task<ImmutableArray<(ExperimentTrial<TCandidate, TSearchSpace, IProblem<TCandidate, TSearchSpace>, TSearchState, TAlgorithm> Trial, TSearchState State)>> RunToCompletionAsync(
            IProblem<TCandidate, TSearchSpace> problem, IRandomNumberGenerator random, int maxDegreeOfParallelism = 1, TSearchState? initialState = null, CancellationToken cancellationToken = default, bool validate = true)
        {
            var run = experiment.CreateRun(problem, random, validate: validate, cancellationToken: cancellationToken);
            return run.CompleteAsync(maxDegreeOfParallelism, initialState);
        }

        /// <summary>Creates a fresh run bound to the problem interface and blocks until it has collected the final state of each trial in trial order.</summary>
        /// <remarks>The token aborts the run, as for <c>CreateRun</c>.</remarks>
        public ImmutableArray<(ExperimentTrial<TCandidate, TSearchSpace, IProblem<TCandidate, TSearchSpace>, TSearchState, TAlgorithm> Trial, TSearchState State)> RunToCompletion(
            IProblem<TCandidate, TSearchSpace> problem, IRandomNumberGenerator random, int maxDegreeOfParallelism = 1, TSearchState? initialState = null, CancellationToken cancellationToken = default, bool validate = true)
        {
            var run = experiment.CreateRun(problem, random, validate: validate, cancellationToken: cancellationToken);
            return run.Complete(maxDegreeOfParallelism, initialState);
        }
    }
}
