using System.Buffers;
using System.Runtime.InteropServices;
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
/// <para>
/// The search space of the problem only has formulas that give one number per row, as <see cref="ExpressionTreeSearchSpace.ForResult"/>
/// describes. The training data must have all its <see cref="ExpressionTreeSearchSpace.Inputs"/> with the same types.
/// </para>
/// </remarks>
public sealed class SymbolicRegressionProblem
    : SingleSolutionProblem<SymbolicRegressionProblem, ExpressionTree, ExpressionTreeSearchSpace>
{
    private readonly Dictionary<string, ReadOnlyMemory<double>> inputColumns;

    // Is null if every variable is one double per row, because compiling is faster without a schema.
    private readonly DataSchema? inputTypes;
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
        : base(CreateObjective(predictionMetrics, expressionMetrics, totalOrderComparer), searchSpace.ForResult(new ExpressionType(DType.Float64)))
    {
        // All inputs must be there, also those that nothing reads. So nobody has to find out who could read them.
        inputColumns = ValidateAndCacheVariables(trainingData.Inputs, searchSpace.Inputs ?? searchSpace.VariableSchema);
        inputTypes = NeedsTypes(searchSpace) ? searchSpace.Inputs : null;
        TrainingData = trainingData;
        PredictionMetrics = predictionMetrics;
        ExpressionMetrics = expressionMetrics;
        UseLinearScaling = useLinearScaling;
        if (useLinearScaling && trainingData.RowCount > 0)
            targetMean = DescriptiveStatistics.Mean(trainingData.Target.GetValues().Span);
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
            {
                var value = 0.0;
                EvaluatePredictionMetrics(expression, MemoryMarshal.CreateSpan(ref value, 1));
                return ObjectiveVector.FromScalar(value);
            }

            return ObjectiveVector.FromScalar(ExpressionMetrics[0].Evaluate(expression));
        }

        var values = new double[totalMetrics];
        if (predictionCount > 0)
            EvaluatePredictionMetrics(expression, values.AsSpan(0, predictionCount));

        for (var i = 0; i < expressionCount; i++)
            values[predictionCount + i] = ExpressionMetrics[i].Evaluate(expression);

        return ObjectiveVector.FromOwnedArray(values);
    }

    public override ObjectiveVector Evaluate(
        ExpressionTree expression, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
    {
        return Evaluate(expression);
    }

    private void EvaluatePredictionMetrics(ExpressionTree expression, Span<double> values)
    {
        var rowCount = TrainingData.Inputs.RowCount;
        var buffer = ArrayPool<double>.Shared.Rent(rowCount);
        try
        {
            var predictions = buffer.AsSpan(0, rowCount);
            EvaluateExpression(expression, rowCount, predictions);
            var targets = TrainingData.Target.GetValues().Span;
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
        var compiled = ExpressionCompiler.CompileForRegression(expression, inputTypes);
        if (compiled.TypedProgram is not null)
        {
            // An expression with a result that does not fit into its type is a bad one, but the search goes on.
            if (!TypedExpressionInterpreter.TryInterpret(compiled, TrainingData.Inputs, destination, nameof(expression), out _))
                destination.Fill(double.NaN);
            return;
        }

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
                    : ExpressionInterpreter.ReadColumn(compiled, variable.Name, TrainingData.Inputs, nameof(expression));
            }

            ExpressionInterpreter.InterpretWithRentedWorkspace(compiled, variables, rowCount, destination);
        }
        finally
        {
            if (rentedVars is not null)
                ArrayPool<ReadOnlyMemory<double>>.Shared.Return(rentedVars, clearArray: true);
        }
    }

    /// <summary>Whether a variable has another type than one <see cref="double"/> per row, or a symbol of the user could read such a column.</summary>
    private static bool NeedsTypes(ExpressionTreeSearchSpace searchSpace)
    {
        return searchSpace.VariableSchema.Columns.Any(column => !IsNumber(column)) || searchSpace.Symbols.Any(CanReadColumns);

        static bool CanReadColumns(Symbol symbol)
        {
            return symbol switch
            {
                DefinedFunctionSymbol function => function.Body.TraversePreOrder().Any(node => CanReadColumns(node.Symbol)),
                FunctionSymbol function => ExpressionCompiler.CanEmitAnything(function),
                _ => TypeTable.HasOccurrenceData(symbol) && symbol is not ArgumentSymbol
            };
        }
    }

    private static bool IsNumber(ColumnSchema column) => column.DType == DType.Float64 && column.Shape.Rank == 0;

    /// <summary>Reads the columns with one <see cref="double"/> per row.</summary>
    private static Dictionary<string, ReadOnlyMemory<double>> ValidateAndCacheVariables(DataFrame trainingData, DataSchema variables)
    {
        variables.ThrowIfMismatched(trainingData);

        return variables.Columns
            .Where(IsNumber)
            .ToDictionary(
                column => column.Name,
                column => trainingData.Get<double>(column.Name).GetValues(),
                StringComparer.Ordinal);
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
