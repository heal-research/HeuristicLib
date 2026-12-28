using HEAL.HeuristicLib.Composition;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.SymbolicRegression;

namespace HEAL.HeuristicLib.PythonInterop;

public sealed record EquationScoringEvaluator(
    Func<ExpressionTree[], ObjectiveVector[], double[][]> PythonCallback)
    : Evaluator<ExpressionTree, ExpressionTreeSearchSpace, ExtendedSymbolicRegressionProblem>
{
    public static Parameter<EquationScoringEvaluator, Func<ExpressionTree[], ObjectiveVector[], double[][]>> PythonCallbackParameter { get; } =
        new(nameof(PythonCallback), static evaluator => evaluator.PythonCallback, static (evaluator, value) => evaluator with { PythonCallback = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [PythonCallbackParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override IEvaluationExecutor<ExpressionTree> CreateExecutor<TRunSearchState>(ResolutionScope<ExpressionTree, ExpressionTreeSearchSpace, ExtendedSymbolicRegressionProblem, TRunSearchState> scope) =>
        new Executor(PythonCallback, scope.Problem, scope.CancellationToken);

    private sealed class Executor(Func<ExpressionTree[], ObjectiveVector[], double[][]> callback, ExtendedSymbolicRegressionProblem problem, CancellationToken cancellationToken) : EvaluationExecutor<ExpressionTree>
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<ExpressionTree> candidates, IRandomNumberGenerator random)
        {
            var normalObjectives = problem.Evaluate(candidates, random, cancellationToken);
            var callbackObjectives = callback(candidates.ToArray(), normalObjectives.ToArray());

            return PopulationCallbackScores.Convert(callbackObjectives, candidates.Count, problem.Objective.Directions.Length);
        }

        // The callback decides about the result, and it takes finished candidates.
        public override IReadOnlyList<ObjectiveVector>? TryScore(
            Neighbors<ExpressionTree> neighbors, ObjectiveVector quality, IRandomNumberGenerator random)
        {
            return null;
        }
        public override IReadOnlyList<ObjectiveVector> EvaluateWithinLimit(
            IReadOnlyList<ExpressionTree> candidates, IRandomNumberGenerator random)
        {
            return Evaluate(candidates, random);
        }
    }
}

/// <summary>
/// Symbolic regression problem whose individual and population objectives can be augmented from Python.
/// </summary>
public class ExtendedSymbolicRegressionProblem(
    ObjectiveDirections objective,
    ExpressionTreeSearchSpace searchSpace,
    Func<ExpressionTree, ObjectiveVector, double[]> individualPythonCallback)
    : SingleSolutionProblem<ExtendedSymbolicRegressionProblem, ExpressionTree, ExpressionTreeSearchSpace>(objective, searchSpace)
{
    private sealed record InnerProblemParameterFittingRefiner(NumericParameterFittingRefiner ChildRefiner)
        : Refiner<ExpressionTree, ExpressionTreeSearchSpace, ExtendedSymbolicRegressionProblem>
    {
        public static Parameter<InnerProblemParameterFittingRefiner, NumericParameterFittingRefiner> ChildRefinerParameter { get; } =
            new(nameof(ChildRefiner), static refiner => refiner.ChildRefiner, static (refiner, value) => refiner with { ChildRefiner = value })
            {
                ChildExecution = static _ => ExecutionSignature.For<ExpressionTreeSearchSpace, SymbolicRegressionProblem, ISearchState>()
            };

        public static IReadOnlyList<IParameter> Parameters { get; } = [ChildRefinerParameter];

        public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

        protected override IRefinementExecutor<ExpressionTree> CreateExecutor<TRunSearchState>(ResolutionScope<ExpressionTree, ExpressionTreeSearchSpace, ExtendedSymbolicRegressionProblem, TRunSearchState> scope) =>
            scope.For<ExpressionTree, ExpressionTreeSearchSpace, SymbolicRegressionProblem>(scope.Problem.InnerProblem).Resolve(ChildRefiner);
    }

    public required SymbolicRegressionProblem InnerProblem { get; init; }

    public override ObjectiveVector Evaluate(ExpressionTree solution, IRandomNumberGenerator random, CancellationToken cancellationToken = default) =>
        individualPythonCallback(solution, InnerProblem.Evaluate(solution, random, cancellationToken));

    public static Population<ExpressionTree> RunDefault(
        string file,
        int trainingRowCount,
        Func<ExpressionTree, ObjectiveVector, double[]>? individualPythonCallback,
        Func<ExpressionTree[], ObjectiveVector[], double[][]> populationwidePythonCallback,
        int seed = 42,
        bool useLinearScaling = true,
        int parameterOptimizationIterations = 5)
    {
        var data = PythonRegressionData.ReadCsv(file, trainingRowCount);
        var operations = new OperationSymbol[]
        {
            Symbols.Addition,
            Symbols.Subtraction,
            Symbols.Multiplication,
            Symbols.Division,
            Symbols.SquareRoot,
            Symbols.Logarithm
        };
        var constant = new EvolvableConstantSymbol(
            new UniformDoubleDistribution(-20.0, 20.0),
            new ChooseNumericPerturbation(
            [
                (new AdditiveNumericPerturbation(new NormalDoubleDistribution(0.0, 1.0)), 0.5),
                (new MultiplicativeNumericPerturbation(new NormalDoubleDistribution(0.0, 0.03)), 0.5)
            ]));
        var searchSpace = new ExpressionTreeSearchSpace(
            40,
            20,
            operations,
            data.Inputs.Columns.Select(column => column.Name).ToArray(),
            [constant]);
        var innerProblem = new SymbolicRegressionProblem(
            data,
            Metrics.PearsonR2.ToFinite(),
            searchSpace,
            useLinearScaling);

        // The number of objectives, these directions, and the objective vectors returned by
        // the Python callbacks must remain in sync.
        var directions = new[]
        {
            ObjectiveDirection.Maximize, // combined score supplied by Python
            ObjectiveDirection.Maximize, // Pearson R2, retained for final comparison
            ObjectiveDirection.Maximize, // dimensional consistency
            ObjectiveDirection.Maximize, // limits and trends
            ObjectiveDirection.Maximize  // symmetry
        };

        // Python may pass None for the individual callback. Keep the objective count stable by
        // using Pearson R2 as the combined score and supplying neutral values for the remaining objectives.
        individualPythonCallback ??= static (_, objective) => [objective[0], 0.0, 0.0, 0.0, 0.0];
        var problem = new ExtendedSymbolicRegressionProblem(
            new ObjectiveDirections(directions, new LexicographicComparer(directions)),
            searchSpace,
            individualPythonCallback)
        {
            InnerProblem = innerProblem
        };
        var algorithm = new GeneticAlgorithm<ExpressionTree>
        {
            Creator = new ProbabilisticTreeCreator(),
            Crossover = new SubtreeCrossover { InternalNodeProbability = 0.9 },
            Mutator = new ChoosePerItemOperator<Mutation, ExpressionTree>(
                [.. SymbolicExpressionMutators.Default]),
            MutationRate = 0.1,
            Selector = new TournamentSelector<ExpressionTree>(4),
            PopulationSize = 300,
            Evaluator = new EquationScoringEvaluator(populationwidePythonCallback),
            MaximumGenerations = 200,
            Refiner = new InnerProblemParameterFittingRefiner(
                new NumericParameterFittingRefiner { MaximumIterations = parameterOptimizationIterations })
        };

        return algorithm
            .RunToCompletion(problem, RandomNumberGenerator.Create(seed), cancellationToken: CancellationToken.None)
            .Population;
    }
}
