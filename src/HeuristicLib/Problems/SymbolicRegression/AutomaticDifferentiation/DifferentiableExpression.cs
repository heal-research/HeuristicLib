using System.Diagnostics.CodeAnalysis;
using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Numerics;
using AD = HEAL.HeuristicLib.Numerics.AutomaticDifferentiation;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>An expression whose numbers can be fitted to a table.</summary>
/// <remarks>
/// The fitted numbers never decide about a condition of <see cref="Operation.If"/> or the choice of <see cref="Operation.Switch"/>.
/// The branch of each row is therefore known before the fit, and the rows with the same branches share a program without the
/// others. If switches on several columns only choose between fitted numbers, a program reads the chosen number of each row like
/// a column instead.
/// </remarks>
internal sealed class DifferentiableExpression
{
    private readonly ParameterList parameterList;
    private readonly FittingProgram fittingProgram;
    private readonly FittingStructure structure;

    // All rows share one program if no branch contains fitted numbers. It does not depend on the table. If the only such branches
    // are switches whose chosen numbers it reads as inputs, it has one more parameter for each of them.
    private readonly LoweredProgram? programForAllRows;

    internal DifferentiableExpression(ParameterList parameterList, FittingProgram fittingProgram)
    {
        this.parameterList = parameterList;
        this.fittingProgram = fittingProgram;
        structure = new FittingStructure(fittingProgram, Expression.Length);
        DifferentiableExpressionCompiler.TryLower(structure, ImmutableDictionary<int, int>.Empty, out programForAllRows, out _);
    }

    internal ExpressionTree Expression => parameterList.Expression;

    /// <summary>The program for all rows.</summary>
    /// <exception cref="InvalidOperationException">The branch of a row decides about the program or its inputs.</exception>
    internal AD.Program Program
    {
        get
        {
            return programForAllRows is not null && !structure.HasFittedSwitch
                ? programForAllRows.Program
                : throw new InvalidOperationException("The rows do not share one program.");
        }
    }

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
    /// <param name="usedParameters">The positions of its parameters in <see cref="Parameters"/>.</param>
    /// <param name="failedOperation">The operation with a result that does not fit into its type.</param>
    internal bool TryCreateExecution(
        DataFrame data, [NotNullWhen(true)] out AD.IDifferentiableFunction? execution, out ValueArray<int> usedParameters, out Operation failedOperation)
    {
        execution = null;
        usedParameters = [];
        var columns = fittingProgram.SelectColumns(data);
        if (programForAllRows is not null && !structure.HasFittedSwitch)
        {
            if (!TryCreateExecution(programForAllRows, columns, data.RowCount, out var single, out _, out failedOperation))
                return false;

            usedParameters = programForAllRows.Parameters;
            execution = single;
            return true;
        }

        List<RowGroup> groups = [];
        int[] rows = [.. Enumerable.Range(0, data.RowCount)];
        try
        {
            var isAdded = programForAllRows is not null
                ? TryAddGroup(programForAllRows, columns, rows, groups, out failedOperation)
                : TryAddGroups(ImmutableDictionary<int, int>.Empty, columns, rows, groups, out failedOperation);
            if (!isAdded)
                return false;

            if (!structure.HasFittedSwitch)
            {
                usedParameters = [.. Enumerable.Range(0, Parameters.Count)];
                execution = new GroupedExecution([.. groups], Parameters.Count, data.RowCount);
                return true;
            }

            // Nothing changes a number that no row uses. In the fit, a large one would only stop the solver too early.
            var isUsed = new bool[Parameters.Count];
            groups.ForEach(group => group.MarkUsed(isUsed));
            usedParameters = [.. Enumerable.Range(0, isUsed.Length).Where(parameter => isUsed[parameter])];
            var positions = new int[isUsed.Length];
            foreach (var (position, parameter) in usedParameters.Index())
                positions[parameter] = position;
            groups.ForEach(group => group.Renumber(positions));
            execution = new BlockExecution([.. groups], usedParameters.Count, data.RowCount);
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
        ImmutableDictionary<int, int> branches, Series[] columns, int[] rows, List<RowGroup> groups, out Operation failedOperation)
    {
        if (DifferentiableExpressionCompiler.TryLower(structure, branches, out var lowered, out var openChoice))
            return TryAddGroup(lowered, columns, rows, groups, out failedOperation);

        if (!TryFindBranches(openChoice, columns, rows.Length, out var positions, out failedOperation))
            return false;

        var counts = BranchRows.Count(positions, positions.Max() + 1);
        var sorted = BranchRows.Sort(positions, counts);
        var start = 0;
        for (var branch = 0; branch < counts.Length; branch++)
        {
            var selected = sorted.AsSpan(start, counts[branch]);
            start += selected.Length;
            if (selected.IsEmpty)
                continue;

            var selectedColumns = new Series[columns.Length];
            for (var i = 0; i < columns.Length; i++)
                selectedColumns[i] = columns[i].SelectRows(selected);
            var selectedRows = new int[selected.Length];
            for (var i = 0; i < selectedRows.Length; i++)
                selectedRows[i] = rows[selected[i]];
            if (!TryAddGroups(branches.Add(openChoice, branch), selectedColumns, selectedRows, groups, out failedOperation))
                return false;
        }

        return true;
    }

    private bool TryAddGroup(LoweredProgram lowered, Series[] columns, int[] rows, List<RowGroup> groups, out Operation failedOperation)
    {
        if (!TryCreateExecution(lowered, columns, rows.Length, out var execution, out var choices, out failedOperation))
            return false;

        groups.Add(new RowGroup(execution, rows, lowered.Parameters, choices));
        return true;
    }

    /// <summary>Calculates the position of the branch that each row takes.</summary>
    private bool TryFindBranches(int choice, Series[] columns, int rowCount, out int[] positions, out Operation failedOperation)
    {
        // A condition chooses the first branch if it is true. Any other choice is the position of a branch.
        var values = new double[rowCount];
        var isCondition = fittingProgram.Types[choice].DType == DType.Boolean;
        var isCalculated = TypedExpressionInterpreter.TryInterpret(fittingProgram.CreatePart(choice), columns, rowCount, values, out failedOperation);
        positions = isCalculated ? Array.ConvertAll(values, value => isCondition ? 1 - (int)value : (int)value) : [];
        return isCalculated;
    }

    private bool TryCreateExecution(
        LoweredProgram lowered, Series[] columns, int rowCount,
        [NotNullWhen(true)] out AD.Execution? execution, out ValueArray<ChosenNumbers> choices, out Operation failedOperation)
    {
        execution = null;
        choices = [];
        List<ChosenNumbers> found = [];
        failedOperation = Operation.Invalid;
        var inputColumns = new ReadOnlyMemory<double>[lowered.Inputs.Count];
        for (var i = 0; i < inputColumns.Length; i++)
        {
            var input = lowered.Inputs[i];
            if (input.ChoiceIndex >= 0)
            {
                var operands = fittingProgram.GetOperandIndices(input.ChoiceIndex);
                if (!TryFindBranches(operands[0], columns, rowCount, out var positions, out failedOperation))
                    return false;

                int[] numbers = [.. operands.Skip(1).Select(operand => fittingProgram.Instructions[operand].PayloadIndex)];
                found.Add(new ChosenNumbers(new double[rowCount], Array.ConvertAll(positions, position => numbers[position])));
                inputColumns[i] = found[^1].Values;
                continue;
            }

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

        choices = found.ToValueArray();
        execution = lowered.Program.CreateExecution(inputColumns, rowCount);
        return true;
    }
}
