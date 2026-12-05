using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Analysis;
using HEAL.HeuristicLib.Analysis.GenealogyAnalysis;
using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Encodings.SymbolicExpressions;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Inspection;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Problems.MachineLearning;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;
using UniformDistributedCreator = HEAL.HeuristicLib.Encodings.RealVectors.UniformDistributedCreator;

namespace HEAL.HeuristicLib.PythonInterop;

/// <summary>Runs configured algorithms to completion and exports their analysis values to Python.</summary>
/// <remarks>
/// Each run owns its analysis results. Quality curves retain running-best candidate references and evaluated-candidate
/// counts; elapsed time is not recorded. Multi-objective problems need an explicit total-order comparer in the parameters.
/// </remarks>
public class PythonGenealogyAnalysis
{
    /// <summary>Receives each yielded population state synchronously on the observation's thread.</summary>
    /// <remarks>Exceptions propagate into execution; captured mutable state is the caller's responsibility.</remarks>
    public delegate void GenerationCallback(object current);

    #region public methods
    #region BatchRuns
    private static ExperimentResult<TCandidate>[]
        RunConfigurableRepeated<TCandidate>(int repetitions, Func<int, ExperimentResult<TCandidate>> experiment,
                                            int seed)
    {
        return BatchExecution.Parallel<ExperimentResult<TCandidate>>(repetitions, r => experiment(r.NextInt(int.MaxValue, inclusiveHigh: true)), RandomNumberGenerator.Create(seed))
                             .ToArray();
    }

    /// <summary>Runs independent seeded repetitions in parallel and returns one analysis result per repetition.</summary>
    /// <remarks>Each repetition gets its own analyzer definitions and results.</remarks>
    public static ExperimentResult<ExpressionTree>[] RunSymbolicRegressionConfigurable(
        string file, SymRegExperimentParameters parameters, int repetitions) =>
        RunConfigurableRepeated(
            repetitions,
            experiment: seed =>
                RunSymbolicRegressionConfigurable(file, new SymRegExperimentParameters(parameters) { Seed = seed }),
            parameters.Seed);

    /// <summary>Runs independent seeded repetitions in parallel and returns one analysis result per repetition.</summary>
    /// <remarks>Each repetition gets its own analyzer definitions and results.</remarks>
    public static ExperimentResult<Permutation>[] RunTravelingSalesmanConfigurable(
        string file, TravelingSalesmanExperimentParameters parameters, int repetitions) =>
        RunConfigurableRepeated(
            repetitions,
            experiment: seed =>
                RunTravelingSalesmanConfigurable(file,
                    new TravelingSalesmanExperimentParameters(parameters) { Seed = seed }),
            parameters.Seed);

    /// <summary>Runs independent seeded repetitions in parallel and returns one analysis result per repetition.</summary>
    /// <remarks>Each repetition gets its own analyzer definitions and results.</remarks>
    public static ExperimentResult<RealVector>[] RunTestFunctionConfigurable(
        string file, TestFunctionExperimentParameters parameters, int repetitions) =>
        RunConfigurableRepeated(
            repetitions,
            experiment: seed =>
                RunTestFunctionConfigurable(file, new TestFunctionExperimentParameters(parameters) { Seed = seed }),
            parameters.Seed);
    #endregion

    /// <summary>Runs one configured experiment and exports its quality curve and enabled population or genealogy analyses.</summary>
    /// <remarks>The optional callback receives each yielded population state; callback exceptions fail execution.</remarks>
    public static ExperimentResult<ExpressionTree> RunSymbolicRegressionConfigurable(
        string file,
        SymRegExperimentParameters parameters,
        GenerationCallback? callback = null)
    {
        parameters = new SymRegExperimentParameters(parameters)
        {
            Creator = parameters.Creator ?? new ProbabilisticTreeCreator(),
            Crossover = parameters.Crossover ?? new SubtreeCrossover { InternalNodeProbability = 0.9 },
            Mutator = parameters.Mutator ??
                new ChoosePerItem<Mutation, ExpressionTree>([.. SymbolicExpressionMutators.Default])
        };
        var problem = ProblemGeneration.CreateSymbolicRegressionProblem(file, parameters);
        var actionCallback = callback is null ? null : new Action<PopulationState<ExpressionTree>>(callback);
        var parameterFitting = new NumericParameterFittingRefiner
        {
            MaximumIterations = parameters.ParameterOptimizationIterations
        };

        return RunAlgorithmConfigurable(problem, actionCallback, parameters, parameterFitting);
    }

    /// <summary>Runs one configured experiment and exports its quality curve and enabled population or genealogy analyses.</summary>
    /// <remarks>The optional callback receives each yielded population state; callback exceptions fail execution.</remarks>
    public static ExperimentResult<Permutation> RunTravelingSalesmanConfigurable(
        string file,
        TravelingSalesmanExperimentParameters parameters,
        GenerationCallback? callback = null)
    {
        var problem = ProblemGeneration.CreateTravellingSalesmanProblem(file);

        parameters = new TravelingSalesmanExperimentParameters(parameters)
        {
            Creator = parameters.Creator ?? new RandomPermutationCreator(),
            Crossover = parameters.Crossover ?? new EdgeRecombinationCrossover(),
            Mutator = parameters.Mutator ?? new InversionMutator()
        };
        var actionCallback = callback is null ? null : new Action<PopulationState<Permutation>>(callback);

        return RunAlgorithmConfigurable(problem, actionCallback, parameters);
    }

    /// <summary>Runs one configured experiment and exports its quality curve and enabled population or genealogy analyses.</summary>
    /// <remarks>The optional callback receives each yielded population state; callback exceptions fail execution.</remarks>
    public static ExperimentResult<RealVector> RunTestFunctionConfigurable(
        string file,
        TestFunctionExperimentParameters parameters,
        GenerationCallback? callback = null)
    {
        parameters = new TestFunctionExperimentParameters(parameters)
        {
            Creator = parameters.Creator ?? new UniformDistributedCreator(),
            Crossover = parameters.Crossover ?? new SimulatedBinaryCrossover(),
            Mutator = parameters.Mutator ?? new GaussianMutator(1.0 / parameters.Dimension, 0.01)
        };
        var problem =
            ProblemGeneration.CreateTestFunctionProblem(parameters.Problem, parameters.Dimension, parameters.Instance);
        var actionCallback = callback is null ? null : new Action<PopulationState<RealVector>>(callback);

        return RunAlgorithmConfigurable(problem, actionCallback, parameters);
    }
    #endregion

    #region generic helpers
    /// <summary>Runs the selected algorithm and returns its collected analysis values after completion.</summary>
    /// <remarks>
    /// Required operators must be set in the parameters. A callback observes each yielded population synchronously.
    /// A negative child count is replaced with the population size on the supplied parameters.
    /// </remarks>
    /// <exception cref="ArgumentException">The algorithm name is unsupported or a required operator is missing.</exception>
    /// <exception cref="NotSupportedException">Local search runs, but its result extraction is not implemented.</exception>
    public static ExperimentResult<TCandidate> RunAlgorithmConfigurable<TCandidate, TSearchSpace, TProblem>(
        TProblem problem,
        Action<PopulationState<TCandidate>>? callback,
        ExperimentParameters<TCandidate, TSearchSpace> parameters,
        IOperator<Refinement, TCandidate>? refiner = null) where TCandidate : notnull
        where TSearchSpace : class, ISearchSpace<TCandidate>
        where TProblem : class, IProblem<TCandidate, TSearchSpace>
    {
        //var terminator = new AfterIterationsTerminator<TCandidate>(parameters.Iterations);
        if (parameters.NoChildren < 0)
        {
            parameters.NoChildren = parameters.PopulationSize;
        }

        switch (parameters.AlgorithmName.ToLower())
        {
            case "ga":
                {
                    var gaAlgorithm = GeneticAlgorithm.Create(
                        RequireCreator(parameters),
                        RequireCrossover(parameters),
                        RequireMutator(parameters),
                        selector: parameters.Selector,
                        refiner: refiner,
                        populationSize: parameters.PopulationSize,
                        mutationRate: parameters.MutationRate,
                        elites: parameters.Elites);
                    var analyzers = CreateAnalyzers(parameters, gaAlgorithm, gaAlgorithm.Evaluator, gaAlgorithm.Crossover, gaAlgorithm.Mutator, callback);
                    var gaRun = new AlgorithmRun<TCandidate, TSearchSpace, TProblem, PopulationState<TCandidate>>(
                                               analyzers.AttachTo(gaAlgorithm.TerminatedAfterIterations(parameters.Iterations)),
                                               problem, RandomNumberGenerator.Create(parameters.Seed));
                    gaRun.Complete();
                    return analyzers.ToExperimentResult(gaRun);
                }
            case "es":
                {
                    var esAlgorithm = EvolutionStrategy.Create(
                        RequireCreator(parameters),
                        RequireMutator(parameters),
                        crossover: parameters.WithCrossover ? parameters.Crossover : null,
                        selector: parameters.Selector,
                        refiner: refiner,
                        populationSize: parameters.PopulationSize,
                        numberOfChildren: parameters.NoChildren,
                        strategy: parameters.Strategy);
                    var analyzers = CreateAnalyzers(parameters, esAlgorithm, esAlgorithm.Evaluator, esAlgorithm.Crossover, esAlgorithm.Mutator, callback);

                    var esRun = new AlgorithmRun<TCandidate, TSearchSpace, TProblem, PopulationState<TCandidate>>(
                                               analyzers.AttachTo(esAlgorithm.TerminatedAfterIterations(parameters.Iterations)),
                                               problem, RandomNumberGenerator.Create(parameters.Seed));
                    esRun.Complete();
                    return analyzers.ToExperimentResult(esRun);
                }
            case "ls":
                var lsAlgorithm = HillClimber.Create(
                    RequireCreator(parameters),
                    RequireMutator(parameters),
                    refiner: refiner,
                    maxNeighbors: parameters.NoChildren,
                    batchSize: parameters.NoChildren);

                var lsRun = new AlgorithmRun<TCandidate, TSearchSpace, TProblem, SingleSolutionState<TCandidate>>(
                    lsAlgorithm.TerminatedAfterIterations(parameters.Iterations),
                    problem, RandomNumberGenerator.Create(parameters.Seed));
                lsRun.Complete();
                throw new NotSupportedException(
                    "Configured experiment result extraction is not implemented for local search in this analyzer pipeline.");
            case "nsga2":
                {
                    var nsga2Algorithm = NSGA2.Create(
                        RequireCreator(parameters),
                        RequireCrossover(parameters),
                        RequireMutator(parameters),
                        selector: parameters.Selector,
                        refiner: refiner,
                        populationSize: parameters.PopulationSize,
                        mutationRate: parameters.MutationRate);
                    var analyzers = CreateAnalyzers(parameters, nsga2Algorithm, nsga2Algorithm.Evaluator, nsga2Algorithm.Crossover, nsga2Algorithm.Mutator, callback);
                    var nsga2Run = new AlgorithmRun<TCandidate, TSearchSpace, TProblem, PopulationState<TCandidate>>(
                                                     analyzers.AttachTo(nsga2Algorithm.TerminatedAfterIterations(parameters.Iterations)),
                                                     problem, RandomNumberGenerator.Create(parameters.Seed));
                    _ = nsga2Run.Complete();
                    return analyzers.ToExperimentResult(nsga2Run);
                }
            default:
                throw new ArgumentException($"Algorithm '{parameters.AlgorithmName}' is not supported.");
        }
    }

    private sealed record MyAnalyzers<TCandidate>(
        TraceAnalyzer<AlgorithmObservation<TCandidate, PopulationState<TCandidate>>, BestMedianWorstEntry<TCandidate>> Qualities,
        Analyzer<RankState<TCandidate>>? RankAnalysis,
        BestSoFarAnalyzer<TCandidate> QualityCurve,
        TraceAnalyzer<AlgorithmObservation<TCandidate, PopulationState<TCandidate>>, ValueArray<EvaluatedCandidate<TCandidate>>>? AllPopulations,
        ISubstitution? CallbackAnalyzer)
        where TCandidate : notnull
    {
        public ExperimentResult<TCandidate> ToExperimentResult(AlgorithmRun run)
        {
            var qRes = run.Result(Qualities).Snapshot().Select(entry => entry.Value).ToValueArray();

            var rankGraph = string.Empty;
            ValueArray<ValueArray<double>> rankLines = [];

            if (RankAnalysis is not null)
            {
                rankGraph = run.Result(RankAnalysis).Graph.ToGraphViz();
                rankLines = run.Result(RankAnalysis).Ranks.Select(row => row.ToValueArray()).ToValueArray();
            }

            ValueArray<ValueArray<EvaluatedCandidate<TCandidate>>> apRes =
                AllPopulations is null ? [] : [.. run.Result(AllPopulations).Snapshot().Select(entry => entry.Value)];

            return new ExperimentResult<TCandidate>(rankGraph, rankLines, qRes, apRes, [.. run.Result(QualityCurve)]);
        }

        // All analysis definitions collect into their own result in this run.
        public IAlgorithm<TCandidate, TSearchState> AttachTo<TSearchState>(IAlgorithm<TCandidate, TSearchState> algorithm)
            where TSearchState : class, ISearchState
        {
            List<ISubstitution> analyzers = [Qualities, QualityCurve];
            if (AllPopulations is not null)
                analyzers.Add(AllPopulations);
            if (RankAnalysis is not null)
                analyzers.Add(RankAnalysis);
            if (CallbackAnalyzer is not null)
                analyzers.Add(CallbackAnalyzer);
            return algorithm.Substitute(analyzers);
        }
    }

    /// <summary>
    /// Reads an operator that the requested algorithm cannot run without, failing at the interop boundary with a
    /// message naming the missing setting.
    /// </summary>
    /// <remarks>
    /// The parameters arrive from Python, where every operator is optional and unset, so this is the boundary that has
    /// to establish the contract the rest of the library relies on.
    /// </remarks>
    private static IOperator<Creation, TCandidate> RequireCreator<TCandidate, TSearchSpace>(
        ExperimentParameters<TCandidate, TSearchSpace> parameters)
        where TSearchSpace : class, ISearchSpace<TCandidate> =>
        parameters.Creator ?? throw MissingOperator(parameters.AlgorithmName, nameof(parameters.Creator));

    /// <inheritdoc cref="RequireCreator{TCandidate, TSearchSpace}"/>
    private static IOperator<Crossover, TCandidate> RequireCrossover<TCandidate, TSearchSpace>(
        ExperimentParameters<TCandidate, TSearchSpace> parameters)
        where TSearchSpace : class, ISearchSpace<TCandidate> =>
        parameters.Crossover ?? throw MissingOperator(parameters.AlgorithmName, nameof(parameters.Crossover));

    /// <inheritdoc cref="RequireCreator{TCandidate, TSearchSpace}"/>
    private static IOperator<Mutation, TCandidate> RequireMutator<TCandidate, TSearchSpace>(
        ExperimentParameters<TCandidate, TSearchSpace> parameters)
        where TSearchSpace : class, ISearchSpace<TCandidate> =>
        parameters.Mutator ?? throw MissingOperator(parameters.AlgorithmName, nameof(parameters.Mutator));

    private static ArgumentException MissingOperator(string algorithmName, string operatorName) =>
        new($"Algorithm '{algorithmName}' requires '{operatorName}' to be set on the experiment parameters.");

    private static MyAnalyzers<TCandidate> CreateAnalyzers<TCandidate, TSearchSpace>(
        ExperimentParameters<TCandidate, TSearchSpace> parameters,
        IAlgorithm<TCandidate, PopulationState<TCandidate>> algorithm,
        IOperator<Evaluation, TCandidate> evaluator,
        IOperator<Crossover, TCandidate>? crossover,
        IOperator<Mutation, TCandidate>? mutator,
        Action<PopulationState<TCandidate>>? callback)
        where TCandidate : notnull
        where TSearchSpace : class, ISearchSpace<TCandidate>
    {
        var qualities = algorithm.Iterations.TracePopulationCandidates(objectiveComparer: parameters.ObjectiveComparer);
        var rankAnalysis = parameters.TrackGenealogy
            ? Analyzer.Rank(algorithm, crossover, mutator, objectiveComparer: parameters.ObjectiveComparer)
            : null;
        var qc = Analyzer.BestSoFar(evaluator, objectiveComparer: parameters.ObjectiveComparer);
        var apt = parameters.TrackPopulations ? algorithm.Iterations.Trace(static observation => observation.State.Population.EvaluatedCandidates) : null;
        var c = callback != null
            ? algorithm.Iterations.Observing(observation => callback(observation.State))
            : null;
        return new MyAnalyzers<TCandidate>(qualities, rankAnalysis, qc, apt, c);
    }

    #endregion
}
