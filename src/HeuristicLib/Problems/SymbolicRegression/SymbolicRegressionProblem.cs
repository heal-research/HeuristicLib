using System.Buffers;
using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Problems;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>
/// Searches for an expression tree that predicts the training target from the training inputs, scored by prediction
/// metrics and expression metrics.
/// </summary>
/// <remarks>
/// Symbolic regression by genetic programming as described by Koza (1992), Genetic Programming: On the Programming of
/// Computers by Means of Natural Selection, MIT Press. Linear scaling fits the predictions to the target by least squares
/// before scoring them, as introduced by Keijzer (2003), Improving Symbolic Regression with Interval Arithmetic and
/// Linear Scaling, Genetic Programming: 6th European Conference, EuroGP 2003, Springer.
/// </remarks>
public sealed class SymbolicRegressionProblem
    : SingleSolutionProblem<SymbolicRegressionProblem, ExpressionTree, ExpressionTreeSearchSpace>
{
    private readonly Dictionary<string, ReadOnlyMemory<double>> inputColumns;
    private readonly double targetMean;

    public SymbolicRegressionProblem(RegressionData trainingData, ExpressionTreeSearchSpace searchSpace, bool useLinearScaling = false)
        : this(trainingData, [Metrics.MSE], [], searchSpace, useLinearScaling)
    {
    }

    public SymbolicRegressionProblem(RegressionData trainingData, IRegressionMetric predictionMetric, ExpressionTreeSearchSpace searchSpace, bool useLinearScaling = false)
        : this(trainingData, [predictionMetric], [], searchSpace, useLinearScaling)
    {
    }

    public SymbolicRegressionProblem(RegressionData trainingData, IRegressionMetric predictionMetric, IExpressionMetric expressionMetric, ExpressionTreeSearchSpace searchSpace, bool useLinearScaling = false)
        : this(trainingData, [predictionMetric], [expressionMetric], searchSpace, useLinearScaling)
    {
    }

    public SymbolicRegressionProblem(RegressionData trainingData, IRegressionMetric predictionMetric, IEnumerable<IExpressionMetric> expressionMetrics, ExpressionTreeSearchSpace searchSpace, bool useLinearScaling = false)
        : this(trainingData, [predictionMetric], expressionMetrics.ToImmutableArray(), searchSpace, useLinearScaling)
    {
    }

    public SymbolicRegressionProblem(RegressionData trainingData, IEnumerable<IRegressionMetric> predictionMetrics, IEnumerable<IExpressionMetric> expressionMetrics, ExpressionTreeSearchSpace searchSpace, bool useLinearScaling = false, IComparer<ObjectiveVector>? totalOrderComparer = null)
        : this(trainingData, predictionMetrics.ToImmutableArray(), expressionMetrics.ToImmutableArray(), searchSpace, useLinearScaling, totalOrderComparer)
    {
    }

    private SymbolicRegressionProblem(RegressionData trainingData, ImmutableArray<IRegressionMetric> predictionMetrics, ImmutableArray<IExpressionMetric> expressionMetrics, ExpressionTreeSearchSpace searchSpace, bool useLinearScaling, IComparer<ObjectiveVector>? totalOrderComparer)
        : base(CreateObjective(predictionMetrics, expressionMetrics, totalOrderComparer), searchSpace)
    {
        inputColumns = ValidateAndCacheVariables(trainingData, searchSpace);
        TrainingData = trainingData;
        PredictionMetrics = predictionMetrics;
        ExpressionMetrics = expressionMetrics;
        UseLinearScaling = useLinearScaling;
        if (useLinearScaling && trainingData.Target.Values.Length > 0)
            targetMean = DescriptiveStatistics.Mean(trainingData.Target.Values.Span);
    }

    public RegressionData TrainingData { get; }
    public ImmutableArray<IRegressionMetric> PredictionMetrics { get; }
    public ImmutableArray<IExpressionMetric> ExpressionMetrics { get; }
    public bool UseLinearScaling { get; }

    public ObjectiveVector Evaluate(ExpressionTree expression)
    {
        var predictionCount = PredictionMetrics.Length;
        var expressionCount = ExpressionMetrics.Length;
        var totalMetrics = predictionCount + expressionCount;

        if (totalMetrics == 1)
        {
            if (predictionCount == 1)
                return ObjectiveVector.FromScalar(EvaluateSinglePredictionMetric(expression, PredictionMetrics[0]));

            return ObjectiveVector.FromScalar(ExpressionMetrics[0].Evaluate(expression));
        }

        var values = new double[totalMetrics];
        if (predictionCount > 0)
            EvaluatePredictionMetrics(expression, values);

        for (var i = 0; i < expressionCount; i++)
            values[predictionCount + i] = ExpressionMetrics[i].Evaluate(expression);

        return ObjectiveVector.FromOwnedArray(values);
    }

    public override ObjectiveVector Evaluate(
        ExpressionTree expression, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
    {
        return Evaluate(expression);
    }

    private double EvaluateSinglePredictionMetric(ExpressionTree expression, IRegressionMetric metric)
    {
        var rowCount = TrainingData.Inputs.RowCount;
        var buffer = ArrayPool<double>.Shared.Rent(rowCount);
        try
        {
            var predictions = buffer.AsSpan(0, rowCount);
            EvaluateExpression(expression, rowCount, predictions);
            var targets = TrainingData.Target.Values.Span;
            if (UseLinearScaling)
            {
                var parameters = rowCount > 0
                    ? LinearScaling.FitWithTargetMean(predictions, targets, targetMean)
                    : LinearScaling.Fit(predictions, targets);
                LinearScaling.Apply(predictions, parameters, predictions);
            }

            return metric.Evaluate(predictions, targets);
        }
        finally
        {
            ArrayPool<double>.Shared.Return(buffer);
        }
    }

    private void EvaluatePredictionMetrics(ExpressionTree expression, double[] values)
    {
        var rowCount = TrainingData.Inputs.RowCount;
        var buffer = ArrayPool<double>.Shared.Rent(rowCount);
        try
        {
            var predictions = buffer.AsSpan(0, rowCount);
            EvaluateExpression(expression, rowCount, predictions);
            var targets = TrainingData.Target.Values.Span;
            if (UseLinearScaling)
            {
                var parameters = rowCount > 0
                    ? LinearScaling.FitWithTargetMean(predictions, targets, targetMean)
                    : LinearScaling.Fit(predictions, targets);
                LinearScaling.Apply(predictions, parameters, predictions);
            }

            for (var i = 0; i < PredictionMetrics.Length; i++)
                values[i] = PredictionMetrics[i].Evaluate(predictions, targets);
        }
        finally
        {
            ArrayPool<double>.Shared.Return(buffer);
        }
    }

    private void EvaluateExpression(ExpressionTree expression, int rowCount, Span<double> destination)
    {
        var compiled = expression.Compile();
        var varCount = compiled.VariableReferenceCount;
        var rentedVars = varCount == 0 ? null : ArrayPool<ReadOnlyMemory<double>>.Shared.Rent(varCount);
        try
        {
            var variables = rentedVars is null ? [] : rentedVars.AsSpan(0, varCount);
            for (var i = 0; i < varCount; i++)
            {
                var variable = compiled.GetVariableReference(i);
                variables[variable.Index] = inputColumns.TryGetValue(variable.Name, out var cached)
                    ? cached
                    : TrainingData.Inputs.Get<double>(variable.Name).Values;
            }

            ExpressionInterpreter.InterpretWithRentedWorkspace(compiled, variables, rowCount, destination);
        }
        finally
        {
            if (rentedVars is not null)
                ArrayPool<ReadOnlyMemory<double>>.Shared.Return(rentedVars, clearArray: true);
        }
    }

    private static Dictionary<string, ReadOnlyMemory<double>> ValidateAndCacheVariables(
        RegressionData trainingData, ExpressionTreeSearchSpace searchSpace)
    {
        var columns = new Dictionary<string, ReadOnlyMemory<double>>(StringComparer.Ordinal);
        foreach (var variableName in searchSpace.Symbols
                     .OfType<VariableSymbol>()
                     .SelectMany(symbol => symbol.Variables)
                     .Distinct(StringComparer.Ordinal))
        {
            if (!trainingData.Inputs.TryGet<double>(variableName, out var series))
            {
                throw new ArgumentException($"The search-space variable '{variableName}' must refer to a double series in the training inputs.", nameof(trainingData));
            }

            columns.Add(variableName, series.Values);
        }

        return columns;
    }

    private static ObjectiveDirections CreateObjective(ImmutableArray<IRegressionMetric> predictionMetrics, ImmutableArray<IExpressionMetric> expressionMetrics, IComparer<ObjectiveVector>? totalOrderComparer)
    {
        if (predictionMetrics.Length == 0 && expressionMetrics.Length == 0)
            throw new ArgumentException("At least one prediction metric or expression metric must be supplied.");

        var directions = predictionMetrics
            .Select(metric => metric.Direction)
            .Concat(expressionMetrics.Select(metric => metric.Direction))
            .ToArray();
        var comparer = totalOrderComparer ?? (directions.Length == 1
            ? new SingleObjectiveComparer(directions[0])
            : new LexicographicComparer(directions));

        return new ObjectiveDirections(directions, comparer);
    }
}
