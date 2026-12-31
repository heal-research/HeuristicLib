using AD = HEAL.HeuristicLib.Numerics.AutomaticDifferentiation;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Evaluates groups of rows with a program of their own and puts the results in the order of the table.</summary>
internal sealed class GroupedExecution(ImmutableArray<RowGroup> groups, int parameterCount, int rowCount) : AD.IDifferentiableFunction
{
    public int ParameterCount => parameterCount;

    public int RowCount => rowCount;

    public void Evaluate(ReadOnlySpan<double> parameters, Span<double> outputs)
    {
        foreach (var group in groups)
        {
            group.ReadParameters(parameters);
            group.Execution.Evaluate(group.ParameterValues, group.Outputs);
            Write(group.Outputs, outputs, group.Rows);
        }
    }

    public void EvaluateWithJacobian(ReadOnlySpan<double> parameters, Span<double> outputs, Span<double> jacobian)
    {
        // A parameter that a group does not use has no influence on its rows.
        jacobian.Clear();
        foreach (var group in groups)
        {
            group.ReadParameters(parameters);
            group.Execution.EvaluateWithJacobian(group.ParameterValues, group.Outputs, group.Jacobian);
            Write(group.Outputs, outputs, group.Rows);
            for (var i = 0; i < group.Parameters.Count; i++)
                Write(group.GetDerivatives(i), jacobian.Slice(group.Parameters[i] * rowCount, rowCount), group.Rows);
        }
    }

    public void Dispose()
    {
        foreach (var group in groups)
            group.Execution.Dispose();
    }

    private static void Write(ReadOnlySpan<double> values, Span<double> destination, int[] rows)
    {
        for (var i = 0; i < rows.Length; i++)
            destination[rows[i]] = values[i];
    }
}

/// <summary>Rows that take the same branches, with memory for one evaluation.</summary>
/// <param name="execution">Calculates only these rows.</param>
/// <param name="rows">The positions of the rows in the table.</param>
/// <param name="parameters">The positions of the parameters of the program among those of the expression.</param>
internal sealed class RowGroup(AD.Execution execution, int[] rows, ValueArray<int> parameters)
{
    internal AD.Execution Execution => execution;

    internal int[] Rows => rows;

    internal ValueArray<int> Parameters => parameters;

    internal double[] ParameterValues { get; } = new double[parameters.Count];

    internal double[] Outputs { get; } = new double[rows.Length];

    internal double[] Jacobian { get; } = new double[rows.Length * parameters.Count];

    internal void ReadParameters(ReadOnlySpan<double> values)
    {
        for (var i = 0; i < ParameterValues.Length; i++)
            ParameterValues[i] = values[parameters[i]];
    }

    /// <summary>Returns the derivatives of all rows by one parameter of the program.</summary>
    internal ReadOnlySpan<double> GetDerivatives(int parameter) => Jacobian.AsSpan(parameter * rows.Length, rows.Length);
}
