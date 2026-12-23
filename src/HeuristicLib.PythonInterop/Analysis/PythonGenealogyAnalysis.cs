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
using HEAL.HeuristicLib.Problems.TravelingSalesman;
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

    private static ExperimentResult<TCandidate>[] RunConfigurableRepeated<TCandidate>(
        int repetitions, Func<int, ExperimentResult<TCandidate>> experiment, int seed)
    {
        return BatchExecution.Parallel<ExperimentResult<TCandidate>>(repetitions,
            random => experiment(random.NextInt(int.MaxValue, inclusiveHigh: true)),
            RandomNumberGenerator.Create(seed)).ToArray();
    }

    /// <summary>Runs independent seeded repetitions in parallel and returns one analysis result per repetition.</summary>
    /// <remarks>Each repetition gets its own analyzer definitions and results. All of them run on the data read at the start.</remarks>
    public static ExperimentResult<ExpressionTree>[] RunSymbolicRegressionConfigurable(
        string file, SymRegExperimentParameters parameters, int repetitions)
    {
        var problem = ProblemGeneration.CreateSymbolicRegressionProblem(file, parameters);
        return RunConfigurableRepeated(repetitions,
            seed => RunSymbolicRegression(problem, new SymRegExperimentParameters(parameters) { Seed = seed }),
            parameters.Seed);
    }

    /// <summary>Runs one configured experiment and exports its quality curve and enabled population or genealogy analyses.</summary>
    /// <remarks>The optional callback receives each yielded population state; callback exceptions fail execution.</remarks>
    public static ExperimentResult<ExpressionTree> RunSymbolicRegressionConfigurable(
        string file,
        SymRegExperimentParameters parameters,
        GenerationCallback? callback = null)
    {
        return RunSymbolicRegression(ProblemGeneration.CreateSymbolicRegressionProblem(file, parameters), parameters, callback);
    }

    private static ExperimentResult<ExpressionTree> RunSymbolicRegression(
        SymbolicRegressionProblem problem,
        SymRegExperimentParameters parameters,
        GenerationCallback? callback = null)
    {
        parameters = new SymRegExperimentParameters(parameters)
        {
            Creator = parameters.Creator ?? new ProbabilisticTreeCreator(),
            Crossover = parameters.Crossover ?? new SubtreeCrossover { InternalNodeProbability = 0.9 },
            Mutator = parameters.Mutator ??
                new ChoosePerItemOperator<Mutation, ExpressionTree>([.. SymbolicExpressionMutators.Default])
        };
        var actionCallback = callback is null ? null : new Action<PopulationState<ExpressionTree>>(callback);
        var parameterFitting = new NumericParameterFittingRefiner
        {
            MaximumIterations = parameters.ParameterOptimizationIterations
        };

        return RunAlgorithmConfigurable(problem, actionCallback, parameters, parameterFitting);
    }

    /// <summary>Runs independent seeded repetitions in parallel and returns one analysis result per repetition.</summary>
    /// <remarks>Each repetition gets its own analyzer definitions and results. All of them run on the data read at the start.</remarks>
    public static ExperimentResult<Permutation>[] RunTravelingSalesmanConfigurable(
        string file, TravelingSalesmanExperimentParameters parameters, int repetitions)
    {
        var problem = ProblemGeneration.CreateTravellingSalesmanProblem(file);
        return RunConfigurableRepeated(repetitions,
            seed => RunTravelingSalesman(problem, new TravelingSalesmanExperimentParameters(parameters) { Seed = seed }),
            parameters.Seed);
    }

    /// <summary>Runs one configured experiment and exports its quality curve and enabled population or genealogy analyses.</summary>
    /// <remarks>The optional callback receives each yielded population state; callback exceptions fail execution.</remarks>
    public static ExperimentResult<Permutation> RunTravelingSalesmanConfigurable(
        string file,
        TravelingSalesmanExperimentParameters parameters,
        GenerationCallback? callback = null)
    {
        return RunTravelingSalesman(ProblemGeneration.CreateTravellingSalesmanProblem(file), parameters, callback);
    }

    private static ExperimentResult<Permutation> RunTravelingSalesman(
        TravelingSalesmanProblem problem,
        TravelingSalesmanExperimentParameters parameters,
        GenerationCallback? callback = null)
    {
        parameters = new TravelingSalesmanExperimentParameters(parameters)
        {
            Creator = parameters.Creator ?? new RandomPermutationCreator(),
            Crossover = parameters.Crossover ?? new EdgeRecombinationCrossover(),
            Mutator = parameters.Mutator ?? new InversionMutator()
        };
        var actionCallback = callback is null ? null : new Action<PopulationState<Permutation>>(callback);

        return RunAlgorithmConfigurable(problem, actionCallback, parameters);
    }

    /// <summary>Runs independent seeded repetitions in parallel and returns one analysis result per repetition.</summary>
    /// <remarks>Each repetition gets its own analyzer definitions and results.</remarks>
    public static ExperimentResult<RealVector>[] RunTestFunctionConfigurable(
        string file, TestFunctionExperimentParameters parameters, int repetitions)
    {
        return RunConfigurableRepeated(repetitions,
            seed => RunTestFunctionConfigurable(file, new TestFunctionExperimentParameters(parameters) { Seed = seed }),
            parameters.Seed);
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
        if (parameters.NoChildren < 0)
            parameters.NoChildren = parameters.PopulationSize;

        switch (parameters.AlgorithmName.ToLower())
        {
            case "ga":
                var ga = GeneticAlgorithm.Create(
                    RequireCreator(), RequireCrossover(), RequireMutator(),
                    selector: parameters.Selector,
                    refiner: refiner,
                    populationSize: parameters.PopulationSize,
                    mutationRate: parameters.MutationRate,
                    elites: parameters.Elites);
                return RunPopulation(ga, ga.Evaluator, ga.Crossover, ga.Mutator);
            case "es":
                var es = EvolutionStrategy.Create(
                    RequireCreator(), RequireMutator(),
                    crossover: parameters.WithCrossover ? parameters.Crossover : null,
                    selector: parameters.Selector,
                    refiner: refiner,
                    populationSize: parameters.PopulationSize,
                    numberOfChildren: parameters.NoChildren,
                    strategy: parameters.Strategy);
                return RunPopulation(es, es.Evaluator, es.Crossover, es.Mutator);
            case "nsga2":
                var nsga2 = NSGA2.Create(
                    RequireCreator(), RequireCrossover(), RequireMutator(),
                    selector: parameters.Selector,
                    refiner: refiner,
                    populationSize: parameters.PopulationSize,
                    mutationRate: parameters.MutationRate);
                return RunPopulation(nsga2, nsga2.Evaluator, nsga2.Crossover, nsga2.Mutator);
            case "ls":
                var hillClimber = HillClimber.Create(
                    RequireCreator(), RequireMutator(),
                    refiner: refiner,
                    maxNeighbors: parameters.NoChildren,
                    batchSize: parameters.NoChildren);

                var run = new AlgorithmRun<TCandidate, TSearchSpace, TProblem, SingleSolutionState<TCandidate>>(
                    hillClimber.TerminatedAfterIterations(parameters.Iterations),
                    problem, RandomNumberGenerator.Create(parameters.Seed));
                run.Complete();
                throw new NotSupportedException(
                    "Configured experiment result extraction is not implemented for local search in this analyzer pipeline.");
            default:
                throw new ArgumentException($"Algorithm '{parameters.AlgorithmName}' is not supported.");
        }

        // Python can omit any operator. Check only those the chosen algorithm requires.
        IOperator<Creation, TCandidate> RequireCreator() =>
            parameters.Creator ?? throw MissingOperator(parameters.AlgorithmName, nameof(parameters.Creator));

        IOperator<Crossover, TCandidate> RequireCrossover() =>
            parameters.Crossover ?? throw MissingOperator(parameters.AlgorithmName, nameof(parameters.Crossover));

        IOperator<Mutation, TCandidate> RequireMutator() =>
            parameters.Mutator ?? throw MissingOperator(parameters.AlgorithmName, nameof(parameters.Mutator));

        ExperimentResult<TCandidate> RunPopulation(
            IAlgorithm<TCandidate, PopulationState<TCandidate>> algorithm,
            IOperator<Evaluation, TCandidate> evaluator,
            IOperator<Crossover, TCandidate>? crossover,
            IOperator<Mutation, TCandidate>? mutator)
        {
            var analyzers = CreateAnalyzers(parameters, algorithm, evaluator, crossover, mutator, callback);
            var configured = analyzers.AttachTo(algorithm.TerminatedAfterIterations(parameters.Iterations));
            var populationRun = new AlgorithmRun<TCandidate, TSearchSpace, TProblem, PopulationState<TCandidate>>(
                configured, problem, RandomNumberGenerator.Create(parameters.Seed));
            populationRun.Complete();
            return analyzers.ToExperimentResult(populationRun);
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
            var qualities = run.Result(Qualities).Snapshot().Select(entry => entry.Value).ToValueArray();
            var rankGraph = string.Empty;
            ValueArray<ValueArray<double>> rankLines = [];

            if (RankAnalysis is not null)
            {
                var ranks = run.Result(RankAnalysis);
                rankGraph = ranks.Graph.ToGraphViz();
                rankLines = ranks.Ranks.Select(row => row.ToValueArray()).ToValueArray();
            }

            ValueArray<ValueArray<EvaluatedCandidate<TCandidate>>> populations =
                AllPopulations is null ? [] : [.. run.Result(AllPopulations).Snapshot().Select(entry => entry.Value)];

            return new ExperimentResult<TCandidate>(rankGraph, rankLines, qualities, populations, [.. run.Result(QualityCurve)]);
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
        var qualityCurve = Analyzer.BestSoFar(evaluator, objectiveComparer: parameters.ObjectiveComparer);
        var populations = parameters.TrackPopulations
            ? algorithm.Iterations.Trace(static observation => observation.State.Population.EvaluatedCandidates)
            : null;
        var callbackAnalyzer = callback is not null
            ? algorithm.Iterations.Observing(observation => callback(observation.State))
            : null;
        return new MyAnalyzers<TCandidate>(qualities, rankAnalysis, qualityCurve, populations, callbackAnalyzer);
    }
}
