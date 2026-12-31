using System.Diagnostics.CodeAnalysis;
using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Numerics;
using AD = HEAL.HeuristicLib.Numerics.AutomaticDifferentiation;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>An expression whose numbers can be fitted to a table.</summary>
/// <remarks>
/// The fitted numbers never decide about a condition of <see cref="Operation.If"/>. The branch of each row is therefore known
/// before the fit, and the rows with the same branches share a program without the others.
/// </remarks>
internal sealed class DifferentiableExpression
{
    private readonly ParameterList parameterList;
    private readonly FittingProgram fittingProgram;

    // Without a branch that contains fitted numbers, all rows share one program, which does not depend on the table.
    private readonly LoweredProgram? programForAllRows;

    internal DifferentiableExpression(ParameterList parameterList, FittingProgram fittingProgram)
    {
        this.parameterList = parameterList;
        this.fittingProgram = fittingProgram;
        DifferentiableExpressionCompiler.TryLower(
            fittingProgram, Expression.Length, ImmutableDictionary<int, bool>.Empty, out programForAllRows, out _);
    }

    internal ExpressionTree Expression => parameterList.Expression;

    /// <summary>The program for all rows.</summary>
    /// <exception cref="InvalidOperationException">The branch of a row decides about the program.</exception>
    internal AD.Program Program => programForAllRows?.Program ?? throw new InvalidOperationException("The rows do not share one program.");

    /// <summary>Gets the columns that the calculation reads, in the order of their first use.</summary>
    internal ImmutableArray<string> VariableNames => fittingProgram.VariableNames;

    /// <summary>Gets the fitted numbers in the order of the program, which follows the first use in the calculation.</summary>
    internal ValueArray<ExpressionParameter<double>> Parameters => fittingProgram.Parameters;

    internal double[] CreateInitialParameterValues() => Parameters.GetValues();

    internal ExpressionTree WithParameterValues(ReadOnlySpan<double> parameterValues) =>
        Expression.WithParameterValues(Parameters, parameterValues, parameterList);

    /// <summary>Calculates the parts without a fitted number and prepares the others.</summary>
    /// <param name="data">A table with the schema for which the expression was compiled.</param>
    /// <param name="execution">The prepared calculation.</param>
    /// <param name="failedOperation">The operation with a result that does not fit into its type.</param>
    internal bool TryCreateExecution(
        DataFrame data, [NotNullWhen(true)] out AD.IDifferentiableFunction? execution, out Operation failedOperation)
    {
        execution = null;
        var columns = new Series[fittingProgram.Variables.Length];
        for (var i = 0; i < columns.Length; i++)
            columns[i] = data[fittingProgram.Variables[i].Name];

        if (programForAllRows is not null)
        {
            if (!TryCreateExecution(programForAllRows, columns, data.RowCount, out var single, out failedOperation))
                return false;

            execution = single;
            return true;
        }

        List<RowGroup> groups = [];
        int[] rows = [.. Enumerable.Range(0, data.RowCount)];
        try
        {
            if (!TryAddGroups(ImmutableDictionary<int, bool>.Empty, columns, rows, groups, out failedOperation))
                return false;

            execution = new GroupedExecution([.. groups], Parameters.Count, data.RowCount);
            return true;
        }
        finally
        {
            // A later group can fail, also with an exception from a method of the user. Nobody else then disposes the earlier ones.
            if (execution is null)
                groups.ForEach(group => group.Execution.Dispose());
        }
    }

    /// <summary>Divides rows until those of each group take the same branches.</summary>
    /// <param name="branches">The branches that the given rows share, as far as they are known.</param>
    /// <param name="columns">The columns with only the given rows.</param>
    /// <param name="rows">The positions of the rows in the table.</param>
    /// <param name="groups">Receives the groups.</param>
    /// <param name="failedOperation">The operation with a result that does not fit into its type.</param>
    private bool TryAddGroups(
        ImmutableDictionary<int, bool> branches, Series[] columns, int[] rows, List<RowGroup> groups, out Operation failedOperation)
    {
        if (DifferentiableExpressionCompiler.TryLower(fittingProgram, Expression.Length, branches, out var lowered, out var openBranch))
        {
            if (!TryCreateExecution(lowered, columns, rows.Length, out var execution, out failedOperation))
                return false;

            groups.Add(new RowGroup(execution, rows, lowered.Parameters));
            return true;
        }

        var condition = new double[rows.Length];
        var calculation = fittingProgram.CreatePart(fittingProgram.GetOperandIndices(openBranch)[0]);
        if (!TypedExpressionInterpreter.TryInterpret(calculation, columns, rows.Length, condition, out failedOperation))
            return false;

        foreach (var isTrue in (bool[])[true, false])
        {
            int[] selected = [.. Enumerable.Range(0, rows.Length).Where(row => condition[row] > 0.0 == isTrue)];
            if (selected.Length == 0)
                continue;

            Series[] selectedColumns = [.. columns.Select(column => column.SelectRows(selected))];
            int[] selectedRows = [.. selected.Select(row => rows[row])];
            if (!TryAddGroups(branches.Add(openBranch, isTrue), selectedColumns, selectedRows, groups, out failedOperation))
                return false;
        }

        return true;
    }

    private static bool TryCreateExecution(
        LoweredProgram lowered, Series[] columns, int rowCount,
        [NotNullWhen(true)] out AD.Execution? execution, out Operation failedOperation)
    {
        execution = null;
        failedOperation = Operation.Invalid;
        var inputColumns = new ReadOnlyMemory<double>[lowered.Inputs.Count];
        for (var i = 0; i < inputColumns.Length; i++)
        {
            var input = lowered.Inputs[i];
            if (input.Calculation is null)
            {
                inputColumns[i] = columns[input.VariableIndex].As<double>().Data.AsMemory();
                continue;
            }

            var elements = new double[rowCount * input.Calculation.ResultType.Shape.ElementCount];
            if (!TypedExpressionInterpreter.TryInterpret(input.Calculation, columns, rowCount, elements, out failedOperation))
                return false;

            inputColumns[i] = elements;
        }

        execution = lowered.Program.CreateExecution(inputColumns, rowCount);
        return true;
    }
}
