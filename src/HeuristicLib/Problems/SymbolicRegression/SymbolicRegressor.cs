using HEAL.HeuristicLib.MachineLearning;

namespace HEAL.HeuristicLib.SymbolicRegression;

public sealed class SymbolicRegressor : IRegressor
{
    /// <param name="expression">The formula.</param>
    /// <param name="predictionName">The name of the predicted series.</param>
    /// <param name="schema">
    /// The columns that the formula reads, such as those of the training data. It is not necessary if each is one
    /// <see cref="double"/> per row.
    /// </param>
    public SymbolicRegressor(ExpressionTree expression, string predictionName = "prediction", DataSchema? schema = null)
    {
        if (string.IsNullOrWhiteSpace(predictionName))
            throw new ArgumentException("Prediction name must not be empty.", nameof(predictionName));

        Expression = expression;
        CompiledExpression = ExpressionCompiler.CompileForRegression(expression, schema);
        PredictionName = predictionName;
    }

    public ExpressionTree Expression { get; }
    public CompiledExpression CompiledExpression { get; }
    public string PredictionName { get; }

    public Series<double> Predict(DataFrame inputs)
    {
        var values = new double[inputs.RowCount];
        Predict(inputs, values);
        return Series<double>.FromOwnedArray(PredictionName, values);
    }

    public void Predict(DataFrame inputs, Span<double> destination)
    {
        if (destination.Length != inputs.RowCount)
            throw new ArgumentException($"Destination must contain exactly {inputs.RowCount} values but contains {destination.Length}.", nameof(destination));

        ExpressionEvaluationExtensions.EvaluateElements(CompiledExpression, inputs, destination, nameof(inputs));
    }
}

public static class SymbolicRegressorExtensions
{
    extension(ExpressionTree expression)
    {
        /// <inheritdoc cref="SymbolicRegressor(ExpressionTree, string, DataSchema?)"/>
        public SymbolicRegressor ToRegressor(string predictionName = "prediction", DataSchema? schema = null)
        {
            return new SymbolicRegressor(expression, predictionName, schema);
        }
    }
}
