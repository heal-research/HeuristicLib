using HEAL.HeuristicLib.Numerics.LeastSquares;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Calculates like <see cref="GroupedExecution"/>, for groups that each use only few of the parameters.</summary>
/// <remarks>
/// It adds up the derivatives itself. Each group contributes only where its own parameters meet, so the many derivatives that
/// are zero need no time and no memory.
/// </remarks>
internal sealed class BlockExecution(ImmutableArray<RowGroup> groups, int parameterCount, int rowCount) : ILeastSquaresFunction
{
    private readonly GroupedExecution execution = new(groups, parameterCount, rowCount);

    public int ParameterCount => parameterCount;

    public int RowCount => rowCount;

    public void Evaluate(ReadOnlySpan<double> parameters, Span<double> outputs) => execution.Evaluate(parameters, outputs);

    // The solver does not call it, but every differentiable function has it.
    public void EvaluateWithJacobian(ReadOnlySpan<double> parameters, Span<double> outputs, Span<double> jacobian)
    {
        execution.EvaluateWithJacobian(parameters, outputs, jacobian);
    }

    public void EvaluateSums(
        ReadOnlySpan<double> parameters, ReadOnlySpan<double> targets, Span<double> outputs, Span<double> gradient, Span<double> matrix)
    {
        gradient.Clear();
        matrix.Clear();
        foreach (var group in groups)
        {
            group.ReadParameters(parameters);
            group.Execution.EvaluateWithJacobian(group.ParameterValues, group.Outputs, group.Jacobian);
            GroupedExecution.Write(group.Outputs, outputs, group.Rows);
            for (var row = 0; row < group.Rows.Length; row++)
                group.Outputs[row] -= targets[group.Rows[row]];

            for (var i = 0; i < group.Parameters.Count; i++)
            {
                var first = group.Parameters[i];
                gradient[first] += LevenbergMarquardt.Dot(group.GetDerivatives(i), group.Outputs);
                for (var j = i; j < group.Parameters.Count; j++)
                {
                    // The matrix is symmetric, and the parameters of a group are in ascending order.
                    var second = group.Parameters[j];
                    var sum = matrix[(first * parameterCount) + second] + LevenbergMarquardt.Dot(group.GetDerivatives(i), group.GetDerivatives(j));
                    matrix[(first * parameterCount) + second] = sum;
                    matrix[(second * parameterCount) + first] = sum;
                }
            }

            for (var i = group.Parameters.Count; i < group.ParameterValues.Length; i++)
                AddChosen(group, i, gradient, matrix);
        }
    }

    /// <summary>Adds the derivative of each row to the number that the row chose, together with those of all earlier parameters.</summary>
    private void AddChosen(RowGroup group, int parameter, Span<double> gradient, Span<double> matrix)
    {
        var numbers = group.GetNumbers(parameter);
        var derivatives = group.GetDerivatives(parameter);
        for (var row = 0; row < numbers.Length; row++)
        {
            gradient[numbers[row]] += derivatives[row] * group.Outputs[row];
            matrix[(numbers[row] * parameterCount) + numbers[row]] += derivatives[row] * derivatives[row];
        }

        for (var other = 0; other < parameter; other++)
        {
            var otherNumbers = other < group.Parameters.Count ? null : group.GetNumbers(other);
            var otherDerivatives = group.GetDerivatives(other);
            for (var row = 0; row < numbers.Length; row++)
            {
                var (first, second) = (numbers[row], otherNumbers?[row] ?? group.Parameters[other]);
                var product = derivatives[row] * otherDerivatives[row];
                matrix[(first * parameterCount) + second] += product;
                matrix[(second * parameterCount) + first] += product;
            }
        }
    }

    public void Dispose() => execution.Dispose();
}
