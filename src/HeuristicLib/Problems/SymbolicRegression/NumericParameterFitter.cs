using System.Diagnostics.CodeAnalysis;
using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Numerics;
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
        NumericParameterFittingFailure.Compilation(var call) when call.UnsupportedOperation == Operation.CallExternal =>
            new NotSupportedException(
                $"A fitted parameter influences the input of function '{call.Symbol.Name}', which has no derivative. "
                + "State it with derivative or backward."),
        NumericParameterFittingFailure.Compilation(var compilation) => new NotSupportedException(
            $"A fitted parameter influences the operands of expression symbol '{compilation.Symbol.Name}', but its operation '{compilation.UnsupportedOperation}' has no derivative."),
        NumericParameterFittingFailure.UnsuitableResult(var type) => new NotSupportedException(
            $"The expression gives a {type} for each row, but numeric parameter fitting needs one number."),
        NumericParameterFittingFailure.InputMismatch(var mismatches) =>
            new ArgumentException(string.Join(" ", mismatches), dataParameterName),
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
        var parameters = new ParameterList(expression);
        if (maximumIterations == 0 || !parameters.Entries.Any(parameter => IsFittable(parameter.Symbol)))
        {
            fittedExpression = expression;
            failure = null;
            return true;
        }

        if (!DifferentiableExpressionCompiler.TryCompile(parameters, data.Inputs.Schema, out var differentiableExpression, out failure))
        {
            fittedExpression = null;
            return false;
        }

        // A defined function need not read its arguments, and with them the parameters they hold.
        if (differentiableExpression.Parameters.IsEmpty)
        {
            fittedExpression = expression;
            failure = null;
            return true;
        }

        if (!differentiableExpression.TryCreateExecution(data.Inputs, out var execution, out var usedParameters, out var failedOperation))
        {
            fittedExpression = null;
            failure = new NumericParameterFittingFailure.NumericalOptimization(
                new LevenbergMarquardtFailure($"The operation {failedOperation} has a result that does not fit into its type."));
            return false;
        }

        using (execution)
        {
            if (usedParameters.IsEmpty)
            {
                fittedExpression = expression;
                failure = null;
                return true;
            }

            var values = differentiableExpression.CreateInitialParameterValues();
            var initialParameters = new double[usedParameters.Count];
            for (var i = 0; i < initialParameters.Length; i++)
                initialParameters[i] = values[usedParameters[i]];

            var targets = data.Target.GetValues().Span;
            if (!LevenbergMarquardt.TryMinimize(
                execution, initialParameters, targets, maximumIterations, out var result, out var optimizationFailure, cancellationToken))
            {
                fittedExpression = null;
                failure = new NumericParameterFittingFailure.NumericalOptimization(optimizationFailure);
                return false;
            }

            for (var i = 0; i < result.Parameters.Count; i++)
            {
                var parameter = differentiableExpression.Parameters[usedParameters[i]];
                values[usedParameters[i]] = result.Parameters[i];
                if (parameter.IsValidValue(result.Parameters[i]))
                    continue;

                fittedExpression = null;
                failure = new NumericParameterFittingFailure.NumericalOptimization(
                    new LevenbergMarquardtFailure($"The best value for '{parameter}' is outside its bounds."));
                return false;
            }

            fittedExpression = differentiableExpression.WithParameterValues(values);
            failure = null;
            return true;
        }
    }
}

internal abstract record NumericParameterFittingFailure
{
    internal sealed record Compilation(ExpressionCompilationFailure Failure) : NumericParameterFittingFailure;
    internal sealed record UnsuitableResult(ExpressionType Type) : NumericParameterFittingFailure;
    internal sealed record InputMismatch(ValueArray<string> Mismatches) : NumericParameterFittingFailure;
    internal sealed record NumericalOptimization(LevenbergMarquardtFailure Failure) : NumericParameterFittingFailure;
}
