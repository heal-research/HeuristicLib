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

    /// <inheritdoc cref="CompiledExpression.RequiredInputs"/>
    internal DataSchema RequiredInputs => new([.. VariableNames.Select(name => new ColumnSchema(name))]);

    /// <summary>Gets the fitted numbers in the order of the program, which follows the first use in the calculation.</summary>
    internal ValueArray<ExpressionParameter<double>> Parameters { get; }

    internal double[] CreateInitialParameterValues() => Parameters.GetValues();

    internal ExpressionTree WithParameterValues(ReadOnlySpan<double> parameterValues) => Expression.WithParameterValues(Parameters, parameterValues);
}

internal static class DifferentiableExpressionDataFrameExtensions
{
    extension(DifferentiableExpression expression)
    {
        internal bool TryCreateExecution(DataFrame dataFrame, [NotNullWhen(true)] out AD.Execution? execution)
        {
            var inputColumns = new ReadOnlyMemory<double>[expression.VariableNames.Length];
            for (var inputIndex = 0; inputIndex < inputColumns.Length; inputIndex++)
            {
                if (!dataFrame.TryGet<double>(expression.VariableNames[inputIndex], out var series) || !series.IsScalar)
                {
                    execution = null;
                    return false;
                }

                inputColumns[inputIndex] = series.GetValues();
            }

            execution = expression.Program.CreateExecution(inputColumns, dataFrame.RowCount);
            return true;
        }
    }
}
