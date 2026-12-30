using System.Diagnostics.CodeAnalysis;
using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Numerics.LeastSquares;

namespace HEAL.HeuristicLib.SymbolicRegression;

internal static class NumericParameterFitter
{
    /// <summary>Returns whether fitting may change the number, which its type or its bounds can prevent.</summary>
    internal static bool IsFittable(ParameterSymbol parameter)
    {
        return !parameter.IsInteger && (parameter.LowerBound is null || !Nullable.Equals(parameter.LowerBound, parameter.UpperBound));
    }

    internal static ExpressionTree Fit(ExpressionTree expression, RegressionData data, int maximumIterations, CancellationToken cancellationToken = default)
    {
        if (TryFit(expression, data, maximumIterations, out var fittedExpression, out var failure, cancellationToken))
            return fittedExpression;

        throw CreateException(failure, nameof(data));
    }

    /// <summary>
    /// Translates a failure into the exception the throwing form reports, so callers that throw for only some failure
    /// kinds do not restate the message and exception-type mapping.
    /// </summary>
    internal static Exception CreateException(NumericParameterFittingFailure failure, string dataParameterName) => failure switch
    {
        NumericParameterFittingFailure.Compilation(var compilation) => new NotSupportedException($"Expression symbol '{compilation.Symbol.Name}' emitted unsupported operation '{compilation.UnsupportedOperation}' during numeric parameter fitting."),
        NumericParameterFittingFailure.VariableBinding({ Reason: VariableBindingFailureReason.Missing } binding) => new ArgumentException($"Regression data does not contain the expression variable '{binding.VariableName}'.", dataParameterName),
        NumericParameterFittingFailure.VariableBinding({ Reason: VariableBindingFailureReason.IncompatibleType } binding) => new ArgumentException($"Regression data variable '{binding.VariableName}' is not a double series.", dataParameterName),
        NumericParameterFittingFailure.NumericalOptimization(var numericalOptimization) => new InvalidOperationException($"Numeric parameter fitting failed: {numericalOptimization.Message}"),
        _ => new InvalidOperationException($"Unsupported numeric parameter fitting failure: {failure.GetType().Name}.")
    };

    internal static bool TryFit(ExpressionTree expression, RegressionData data, int maximumIterations, [NotNullWhen(true)] out ExpressionTree? fittedExpression, CancellationToken cancellationToken = default) =>
        TryFit(expression, data, maximumIterations, out fittedExpression, out _, cancellationToken);

    internal static bool TryFit(ExpressionTree expression, RegressionData data, int maximumIterations, [NotNullWhen(true)] out ExpressionTree? fittedExpression, [NotNullWhen(false)] out NumericParameterFittingFailure? failure, CancellationToken cancellationToken = default)
    {
        if (maximumIterations < 0)
            throw new ArgumentOutOfRangeException(nameof(maximumIterations), maximumIterations, "The maximum number of iterations must not be negative.");

        if (data.RowCount == 0)
            throw new ArgumentException("Regression data must contain at least one row.", nameof(data));

        cancellationToken.ThrowIfCancellationRequested();
        if (maximumIterations == 0 || !expression.GetParameters().Any(parameter => IsFittable(parameter.Symbol)))
        {
            fittedExpression = expression;
            failure = null;
            return true;
        }

        if (!DifferentiableExpressionCompiler.TryCompile(expression, out var differentiableExpression, out var compilationFailure))
        {
            fittedExpression = null;
            failure = new NumericParameterFittingFailure.Compilation(compilationFailure);
            return false;
        }

        // A defined function need not read its arguments, and with them the parameters they hold.
        if (differentiableExpression.Parameters.IsEmpty)
        {
            fittedExpression = expression;
            failure = null;
            return true;
        }

        if (!differentiableExpression.TryCreateExecution(data.Inputs, out var execution, out var bindingFailure))
        {
            fittedExpression = null;
            failure = new NumericParameterFittingFailure.VariableBinding(bindingFailure);
            return false;
        }

        using (execution)
        {
            var initialParameters = differentiableExpression.CreateInitialParameterValues();
            if (!LevenbergMarquardt.TryMinimize(execution, initialParameters, data.Target.Values.Span, maximumIterations, out var result, out var optimizationFailure, cancellationToken))
            {
                fittedExpression = null;
                failure = new NumericParameterFittingFailure.NumericalOptimization(optimizationFailure);
                return false;
            }

            var invalidParameter = differentiableExpression.Parameters.Where((parameter, i) => !parameter.IsValidValue(result.Parameters[i])).FirstOrDefault();
            if (invalidParameter is not null)
            {
                fittedExpression = null;
                failure = new NumericParameterFittingFailure.NumericalOptimization(new LevenbergMarquardtFailure($"The best value for '{invalidParameter}' is outside its bounds."));
                return false;
            }

            fittedExpression = differentiableExpression.WithParameterValues(result.Parameters.AsSpan());
            failure = null;
            return true;
        }
    }
}

internal abstract record NumericParameterFittingFailure
{
    internal sealed record Compilation(ExpressionCompilationFailure Failure) : NumericParameterFittingFailure;
    internal sealed record VariableBinding(VariableBindingFailure Failure) : NumericParameterFittingFailure;
    internal sealed record NumericalOptimization(LevenbergMarquardtFailure Failure) : NumericParameterFittingFailure;
}
