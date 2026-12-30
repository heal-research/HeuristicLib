using System.Diagnostics.CodeAnalysis;
using HEAL.HeuristicLib.MachineLearning;
using AD = HEAL.HeuristicLib.Numerics.AutomaticDifferentiation;

namespace HEAL.HeuristicLib.SymbolicRegression;

internal sealed class DifferentiableExpression
{
    internal DifferentiableExpression(ExpressionTree expression, AD.Program program, ImmutableArray<string> variableNames, ValueArray<ExpressionParameter<double>> parameters)
    {
        if (program.InputCount != variableNames.Length)
            throw new ArgumentException($"The program has {program.InputCount} inputs but {variableNames.Length} variable names were provided.", nameof(variableNames));
        if (program.ParameterCount != parameters.Count)
            throw new ArgumentException($"The program has {program.ParameterCount} parameters but {parameters.Count} entries were provided.", nameof(parameters));

        Expression = expression;
        Program = program;
        VariableNames = variableNames;
        Parameters = parameters;
    }

    internal ExpressionTree Expression { get; }
    internal AD.Program Program { get; }
    internal ImmutableArray<string> VariableNames { get; }

    /// <summary>Gets the fitted numbers in the order of the program, which follows the first use in the calculation.</summary>
    internal ValueArray<ExpressionParameter<double>> Parameters { get; }

    internal double[] CreateInitialParameterValues() => Parameters.GetValues();

    internal ExpressionTree WithParameterValues(ReadOnlySpan<double> parameterValues) => Expression.WithParameterValues(Parameters, parameterValues);
}

internal static class DifferentiableExpressionDataFrameExtensions
{
    extension(DifferentiableExpression expression)
    {
        internal bool TryCreateExecution(DataFrame dataFrame, [NotNullWhen(true)] out AD.Execution? execution) =>
            expression.TryCreateExecution(dataFrame, out execution, out _);

        internal bool TryCreateExecution(DataFrame dataFrame, [NotNullWhen(true)] out AD.Execution? execution, [NotNullWhen(false)] out VariableBindingFailure? failure)
        {
            if (expression.VariableNames.IsEmpty)
            {
                execution = expression.Program.CreateExecution([], dataFrame.RowCount);
                failure = null;
                return true;
            }

            var inputColumns = new ReadOnlyMemory<double>[expression.VariableNames.Length];
            for (var inputIndex = 0; inputIndex < inputColumns.Length; inputIndex++)
            {
                var variableName = expression.VariableNames[inputIndex];
                if (!dataFrame.TryGet(variableName, out var series))
                {
                    execution = null;
                    failure = new VariableBindingFailure(variableName, VariableBindingFailureReason.Missing);
                    return false;
                }

                if (series is not Series<double> doubleSeries)
                {
                    execution = null;
                    failure = new VariableBindingFailure(variableName, VariableBindingFailureReason.IncompatibleType);
                    return false;
                }

                inputColumns[inputIndex] = doubleSeries.Values;
            }

            execution = expression.Program.CreateExecution(inputColumns, dataFrame.RowCount);
            failure = null;
            return true;
        }
    }
}
