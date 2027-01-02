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
            for (var i = group.Parameters.Count; i < group.ParameterValues.Length; i++)
            {
                var numbers = group.GetNumbers(i);
                var derivatives = group.GetDerivatives(i);
                for (var row = 0; row < numbers.Length; row++)
                    jacobian[(numbers[row] * rowCount) + group.Rows[row]] = derivatives[row];
            }
        }
    }

    public void Dispose()
    {
        foreach (var group in groups)
            group.Execution.Dispose();
    }

    internal static void Write(ReadOnlySpan<double> values, Span<double> destination, int[] rows)
    {
        for (var i = 0; i < rows.Length; i++)
            destination[rows[i]] = values[i];
    }
}

/// <summary>Rows that take the same branches, with memory for one evaluation.</summary>
/// <param name="execution">Calculates only these rows.</param>
/// <param name="rows">The positions of the rows in the table.</param>
/// <param name="parameters">The positions of the parameters of the program among those of the whole calculation.</param>
/// <param name="choices">The chosen numbers that the program reads as inputs. Each has one more parameter in the program.</param>
internal sealed class RowGroup(AD.Execution execution, int[] rows, ValueArray<int> parameters, ValueArray<ChosenNumbers> choices)
{
    internal AD.Execution Execution => execution;

    internal int[] Rows => rows;

    internal ValueArray<int> Parameters { get; private set; } = parameters;

    /// <summary>The present parameters of the program. Those of the choices stay -0.0, which changes no number if it is added.</summary>
    internal double[] ParameterValues { get; } = [.. Enumerable.Repeat(-0.0, parameters.Count + choices.Count)];

    internal double[] Outputs { get; } = new double[rows.Length];

    internal double[] Jacobian { get; } = new double[rows.Length * (parameters.Count + choices.Count)];

    internal void ReadParameters(ReadOnlySpan<double> values)
    {
        for (var i = 0; i < Parameters.Count; i++)
            ParameterValues[i] = values[Parameters[i]];
        foreach (var choice in choices)
        {
            for (var row = 0; row < choice.Values.Length; row++)
                choice.Values[row] = values[choice.Numbers[row]];
        }
    }

    /// <summary>Returns for each row the position of the number to which a parameter of the program belongs, after those of <see cref="Parameters"/>.</summary>
    internal int[] GetNumbers(int parameter) => choices[parameter - Parameters.Count].Numbers;

    /// <summary>Marks the numbers that the rows use.</summary>
    internal void MarkUsed(bool[] isUsed)
    {
        foreach (var parameter in Parameters)
            isUsed[parameter] = true;
        foreach (var number in choices.SelectMany(choice => choice.Numbers))
            isUsed[number] = true;
    }

    /// <summary>Changes the positions of all numbers.</summary>
    internal void Renumber(int[] positions)
    {
        Parameters = Parameters.Select(parameter => positions[parameter]).ToValueArray();
        foreach (var numbers in choices.Select(choice => choice.Numbers))
        {
            for (var row = 0; row < numbers.Length; row++)
                numbers[row] = positions[numbers[row]];
        }
    }

    /// <summary>Returns the derivatives of all rows by one parameter of the program.</summary>
    internal ReadOnlySpan<double> GetDerivatives(int parameter) => Jacobian.AsSpan(parameter * rows.Length, rows.Length);
}

/// <summary>The fitted number that each row chose.</summary>
/// <param name="values">Receives the present numbers before each evaluation.</param>
/// <param name="numbers">Their positions among the parameters of the whole calculation.</param>
internal sealed class ChosenNumbers(double[] values, int[] numbers)
{
    internal double[] Values => values;

    internal int[] Numbers => numbers;
}
