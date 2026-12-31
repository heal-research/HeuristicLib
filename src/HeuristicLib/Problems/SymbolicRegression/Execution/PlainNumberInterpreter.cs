using System.Runtime.InteropServices;
using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Evaluates an expression for a few rows of numbers without names, such as one step of a simulation.</summary>
internal static class PlainNumberInterpreter
{
    /// <param name="expression">The expression.</param>
    /// <param name="inputs">The numbers of all rows in the order of <see cref="CompiledExpression.PlainNumberLayout"/>.</param>
    /// <param name="rowCount">The number of rows.</param>
    /// <param name="destination">Receives the elements of all rows in row-major order. It is unusable after a failure.</param>
    /// <param name="failedOperation">The operation whose result does not fit into its type.</param>
    internal static bool TryInterpret<T>(
        CompiledExpression expression, ReadOnlySpan<double> inputs, int rowCount, Span<T> destination, out Operation failedOperation)
        where T : unmanaged
    {
        if (expression.TypedProgram is not null)
            return TypedExpressionInterpreter.TryInterpret(expression, CreateColumns(expression, inputs, rowCount), rowCount, destination, out failedOperation);

        // Without a typed program, the result is a double, so T is one as well and the cast changes nothing.
        expression.ThrowIfUnsupportedForInterpreter();
        Interpret(expression, inputs, MemoryMarshal.Cast<T, double>(destination));
        failedOperation = Operation.Invalid;
        return true;
    }

    // For a few rows, a loop over single numbers takes less time than preparing the kernels for whole columns.
    private static void Interpret(CompiledExpression expression, ReadOnlySpan<double> inputs, Span<double> destination)
    {
        // Writing the first results must not change the input of the later rows.
        if (destination.Length > 1 && inputs.Overlaps(destination))
            inputs = inputs.ToArray();

        var layout = expression.PlainNumberLayout;
        var rowLength = (int)layout.RowLength;
        var offsets = layout.Offsets.AsSpan();
        var stackDepth = expression.MaximumStackDepth;
        Span<double> stack = StackAllocation.Fits<double>(stackDepth) ? stackalloc double[stackDepth] : new double[stackDepth];
        for (var row = 0; row < destination.Length; row++)
        {
            var values = inputs.Slice(row * rowLength, rowLength);
            var count = 0;
            foreach (ref readonly var instruction in expression.InstructionsInPostOrder)
            {
                if (instruction.Operation == Operation.Variable)
                {
                    stack[count++] = values[(int)offsets[instruction.PayloadIndex]];
                }
                else if (instruction.Operation == Operation.Constant)
                {
                    stack[count++] = expression.GetConstant(instruction.PayloadIndex);
                }
                else if (instruction.Arity == 1)
                {
                    stack[count - 1] = OperationCatalog.GetUnaryUnchecked(instruction.Operation).Scalar(stack[count - 1]);
                }
                else
                {
                    count--;
                    stack[count - 1] = OperationCatalog.GetBinaryUnchecked(instruction.Operation).Scalar(stack[count - 1], stack[count]);
                }
            }

            destination[row] = stack[0];
        }
    }

    private static Series[] CreateColumns(CompiledExpression expression, ReadOnlySpan<double> inputs, int rowCount)
    {
        var layout = expression.PlainNumberLayout;
        var columns = expression.RequiredInputs.Columns;
        var result = new Series[columns.Count];
        for (var i = 0; i < result.Length; i++)
        {
            ArrayShape shape = [rowCount, .. columns[i].Shape.AsSpan()];
            var elements = new double[shape.ElementCount];
            var elementCount = columns[i].Shape.ElementCount;
            for (var row = 0; row < rowCount; row++)
            {
                var start = (row * (int)layout.RowLength) + (int)layout.Offsets[i];
                inputs.Slice(start, elementCount).CopyTo(elements.AsSpan(row * elementCount));
            }

            result[i] = new Series<double>(columns[i].Name, NDArray.FromOwnedArray(shape, elements));
        }

        return result;
    }
}
