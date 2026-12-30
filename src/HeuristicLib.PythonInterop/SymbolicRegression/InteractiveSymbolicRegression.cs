using HEAL.HeuristicLib.Composition;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.SymbolicRegression;

namespace HEAL.HeuristicLib.PythonInterop;

/// <summary>
/// Evaluator that calls a Python callback after each population evaluation for visualization.
/// </summary>
public sealed record VisualizationCallbackEvaluator(Func<ExpressionTree[], ObjectiveVector[], double[][]> PopulationCallback)
    : Evaluator<ExpressionTree, ExpressionTreeSearchSpace, SymbolicRegressionProblem>
{
    public static Parameter<VisualizationCallbackEvaluator, Func<ExpressionTree[], ObjectiveVector[], double[][]>> PopulationCallbackParameter { get; } =
        new(nameof(PopulationCallback), static evaluator => evaluator.PopulationCallback, static (evaluator, value) => evaluator with { PopulationCallback = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [PopulationCallbackParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override IEvaluationExecutor<ExpressionTree> CreateExecutor<TRunSearchState>(ResolutionScope<ExpressionTree, ExpressionTreeSearchSpace, SymbolicRegressionProblem, TRunSearchState> scope) =>
        new Executor(PopulationCallback, scope.Problem, scope.CancellationToken);

    private sealed class Executor(Func<ExpressionTree[], ObjectiveVector[], double[][]> callback, SymbolicRegressionProblem problem, CancellationToken cancellationToken) : EvaluationExecutor<ExpressionTree>
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<ExpressionTree> candidates, IRandomNumberGenerator random)
        {
            var objectives = problem.Evaluate(candidates, random, cancellationToken);
            var callbackObjectives = callback(candidates.ToArray(), objectives.ToArray());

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
/// Interactive symbolic regression runner designed for use from a Python web application.
/// </summary>
public static class InteractiveSymbolicRegression
{
    private static readonly Dictionary<string, OperationSymbol> OperationSymbols = new(StringComparer.OrdinalIgnoreCase)
    {
        ["add"] = Symbols.Addition,
        ["sub"] = Symbols.Subtraction,
        ["mul"] = Symbols.Multiplication,
        ["div"] = Symbols.Division,
        ["sqrt"] = Symbols.SquareRoot,
        ["log"] = Symbols.Logarithm,
        ["exp"] = Symbols.Exponential,
    };

    private static readonly string[] TerminalSymbolNames = ["constant", "variable"];

    private static readonly string[] DefaultSymbols = ["add", "sub", "mul", "div", "sqrt", "log", "constant", "variable"];

    public static RegressionData CreateRegressionDataFromArrays(double[] xValues, double[] yValues)
    {
        return new RegressionData(
            new DataFrame([new Series<double>("x", xValues)]),
            new Series<double>("y", yValues));
    }

    /// <summary>Creates the search space for the named symbols, see <see cref="GetAvailableSymbols"/>.</summary>
    /// <remarks>Expressions contain constants only if <c>constant</c> is among the symbols. They can always use the variables.</remarks>
    public static ExpressionTreeSearchSpace BuildSearchSpace(string[] allowedSymbols, string[] variableNames, bool useLinearScaling, int treeLength, int treeDepth)
    {
        var operations = new List<OperationSymbol>();
        ConstantSymbol[] constants = [];
        foreach (var symbolName in allowedSymbols)
        {
            var name = symbolName.Trim();
            if (OperationSymbols.TryGetValue(name, out var operation))
            {
                operations.Add(operation);
                continue;
            }

            if (name.Equals("constant", StringComparison.OrdinalIgnoreCase))
            {
                constants = [new EvolvableConstantSymbol()];
                continue;
            }

            if (!TerminalSymbolNames.Contains(name, StringComparer.OrdinalIgnoreCase))
            {
                throw new NotSupportedException(
                    $"Symbol '{symbolName}' is not yet supported by interactive symbolic regression.");
            }
        }

        return new ExpressionTreeSearchSpace(treeLength, treeDepth, operations, variableNames, constants);
    }

    public static string FormatTree(ExpressionTree tree)
    {
        return tree.ToInfixString();
    }

    public static double[] PredictValues(ExpressionTree tree, double[] xValues)
    {
        var inputs = new DataFrame([new Series<double>("x", xValues)]);
        return tree.Evaluate(inputs);
    }

    public static string[] GetAvailableSymbols()
    {
        return [.. OperationSymbols.Keys, .. TerminalSymbolNames];
    }

    /// <summary>The genetic programming algorithm interactive symbolic regression runs by default.</summary>
    /// <remarks>
    /// Python changes its settings by path before passing it to <see cref="Run"/>, for example
    /// <c>ParameterPathExtensions.WithParameterValue(algorithm, "Selector.TournamentSize", 4)</c>. <see cref="Run"/> sets
    /// the evaluator.
    /// </remarks>
    public static GeneticAlgorithm<ExpressionTree> CreateAlgorithm()
    {
        return new()
        {
            Creator = new RampedHalfAndHalfTreeCreator(),
            Crossover = new SubtreeCrossover(),
            Mutator = new ChoosePerItemOperator<Mutation, ExpressionTree>(
                [
                    new NodeReplacementMutator(),
                    new LocalPerturbationMutator(),
                    new LocalPerturbationMutator(LocalPerturbationTargets.All),
                    new ShrinkSubtreeMutator(),
                    new SubtreeMutator()
                ]),
            MutationRate = 0.1,
            Selector = new TournamentSelector<ExpressionTree>(4),
            PopulationSize = 200,
            Elites = 1,
            MaximumGenerations = 30,
            Refiner = new NumericParameterFittingRefiner { MaximumIterations = 5 }
        };
    }

    /// <summary>Runs the algorithm on the samples, passing each evaluated population to the callback.</summary>
    /// <remarks>
    /// The algorithm, such as <see cref="CreateAlgorithm"/> with changed settings, runs with an evaluator that calls the
    /// callback. Allowed symbols default to all of <see cref="GetAvailableSymbols"/> but <c>exp</c>, and a negative seed
    /// draws a random one.
    /// </remarks>
    public static Population<ExpressionTree> Run(double[] xValues, double[] yValues, Func<ExpressionTree[], ObjectiveVector[], double[][]> populationCallback,
        GeneticAlgorithm<ExpressionTree> algorithm, string[]? allowedSymbols = null, int treeLength = 40, int treeDepth = 20, bool useLinearScaling = true,
        int seed = -1, CancellationToken ct = default)
    {
        var data = CreateRegressionDataFromArrays(xValues, yValues);
        var searchSpace = BuildSearchSpace(allowedSymbols ?? DefaultSymbols, ["x"], useLinearScaling, treeLength, treeDepth);
        var problem = new SymbolicRegressionProblem(data, Metrics.R2, searchSpace, useLinearScaling);
        var random = RandomNumberGenerator.Create(seed >= 0 ? seed : System.Random.Shared.Next());

        return (algorithm with { Evaluator = new VisualizationCallbackEvaluator(populationCallback) })
            .RunToCompletion(problem, random, cancellationToken: ct)
            .Population;
    }
}
