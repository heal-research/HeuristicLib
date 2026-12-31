using System.Buffers;
using System.Numerics.Tensors;
using System.Runtime.InteropServices;
using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Evaluates expressions for tables and for plain numbers.</summary>
/// <remarks>
/// A result that does not fit into its type, such as an <see cref="int"/> that overflows, fails with an
/// <see cref="OverflowException"/>. A destination then holds no usable values.
/// </remarks>
public static class ExpressionEvaluationExtensions
{
    private const string ResultName = "result";

    /// <remarks>
    /// Each of these compiles the tree and then evaluates it, so evaluating the same tree repeatedly compiles it
    /// repeatedly. Call <see cref="ExpressionTree.Compile(bool)"/> once and use the <see cref="CompiledExpression"/>
    /// overloads below when the same expression is evaluated more than once.
    /// </remarks>
    extension(ExpressionTree expression)
    {
        /// <summary>Evaluates every row with the column types of <paramref name="data"/>.</summary>
        /// <inheritdoc cref="Evaluate(CompiledExpression, DataFrame)"/>
        public Series Evaluate(DataFrame data) => CompileFor(expression, data).Evaluate(data);

        /// <summary>Evaluates every row with the column types of <paramref name="data"/>.</summary>
        /// <inheritdoc cref="Evaluate{T}(CompiledExpression, DataFrame)"/>
        public Series<T> Evaluate<T>(DataFrame data)
            where T : unmanaged
        {
            return CompileFor(expression, data).Evaluate<T>(data);
        }

        /// <inheritdoc cref="Evaluate{T}(CompiledExpression, DataFrame, Span{T})"/>
        public void Evaluate<T>(DataFrame data, Span<T> destination)
            where T : unmanaged
        {
            CompileFor(expression, data).Evaluate(data, destination);
        }

        /// <inheritdoc cref="Evaluate{T}(CompiledExpression, DataFrame, TensorSpan{T})"/>
        public void Evaluate<T>(DataFrame data, TensorSpan<T> destination)
            where T : unmanaged
        {
            CompileFor(expression, data).Evaluate(data, destination);
        }

        /// <inheritdoc cref="Evaluate(CompiledExpression, DataFrame, Span{double}, Span{double})"/>
        public void Evaluate(DataFrame data, Span<double> destination, Span<double> workspace)
        {
            CompileFor(expression, data).Evaluate(data, destination, workspace);
        }

        /// <summary>Evaluates rows of plain numbers, one for each column that the expression reads, in the order of their first use.</summary>
        /// <inheritdoc cref="Evaluate{T}(CompiledExpression, ReadOnlySpan{double}, Span{T}, int)"/>
        public void Evaluate<T>(ReadOnlySpan<double> inputs, Span<T> destination, int observationCount)
            where T : unmanaged
        {
            expression.Compile().Evaluate(inputs, destination, observationCount);
        }
    }

    /// <remarks>
    /// Compiling once and evaluating the compiled expression many times is the efficient path. These carry the same
    /// shapes as the <see cref="ExpressionTree"/> overloads so that switching to it changes nothing but the receiver.
    /// </remarks>
    extension(CompiledExpression expression)
    {
        /// <summary>Evaluates every row.</summary>
        /// <returns>A series named "result" with the element type and shape of <see cref="CompiledExpression.ResultType"/>.</returns>
        /// <exception cref="ArgumentException">The table lacks a column or has it with another element type or shape.</exception>
        /// <exception cref="OverflowException">A result does not fit into its type.</exception>
        public Series Evaluate(DataFrame data)
        {
            return expression.ResultType.DType switch
            {
                DType.Int32 => EvaluateToSeries<int>(expression, data),
                DType.Boolean => EvaluateToSeries<bool>(expression, data),
                _ => EvaluateToSeries<double>(expression, data)
            };
        }

        /// <summary>Evaluates every row.</summary>
        /// <returns>A series named "result". Its values are never converted.</returns>
        /// <exception cref="InvalidOperationException">The result has another element type.</exception>
        /// <exception cref="ArgumentException">The table lacks a column or has it with another element type or shape.</exception>
        /// <exception cref="OverflowException">A result does not fit into its type.</exception>
        public Series<T> Evaluate<T>(DataFrame data)
            where T : unmanaged
        {
            ThrowIfOtherElementType<T>(expression);

            return EvaluateToSeries<T>(expression, data);
        }

        /// <summary>Evaluates every row into <paramref name="destination"/>, which needs one place per row.</summary>
        /// <exception cref="InvalidOperationException">The result has another element type or is an array.</exception>
        /// <exception cref="ArgumentException">
        /// The destination is too short, or the table lacks a column or has it with another element type or shape.
        /// </exception>
        /// <exception cref="OverflowException">A result does not fit into its type.</exception>
        public void Evaluate<T>(DataFrame data, Span<T> destination)
            where T : unmanaged
        {
            ThrowIfOtherElementType<T>(expression);
            if (expression.ResultType.Shape.Rank > 0)
            {
                throw new InvalidOperationException(
                    $"The expression gives an array of shape {expression.ResultType.Shape} for each row. Use a {nameof(TensorSpan<T>)} as destination.");
            }

            ThrowIfTooShort(destination, data.RowCount);
            EvaluateElements(expression, data, destination[..data.RowCount], nameof(data));
        }

        /// <summary>Evaluates every row into <paramref name="destination"/>, whose first axis counts the rows.</summary>
        /// <exception cref="InvalidOperationException">The result has another element type.</exception>
        /// <exception cref="ArgumentException">
        /// The destination has another shape, or the table lacks a column or has it with another element type or shape.
        /// </exception>
        /// <exception cref="OverflowException">A result does not fit into its type.</exception>
        public void Evaluate<T>(DataFrame data, TensorSpan<T> destination)
            where T : unmanaged
        {
            ThrowIfOtherElementType<T>(expression);
            ArrayShape shape = [data.RowCount, .. expression.ResultType.Shape.AsSpan()];
            if (!HasShape(destination, shape))
                throw new ArgumentException($"The destination must have the shape {shape}.", nameof(destination));

            var elementCount = shape.ElementCount;
            if (elementCount > 0 && destination.IsDense && destination.TryGetSpan(new nint[shape.Rank], elementCount, out Span<T> elements))
            {
                EvaluateElements(expression, data, elements, nameof(data));
                return;
            }

            var rented = ArrayPool<T>.Shared.Rent(elementCount);
            try
            {
                var result = rented.AsSpan(0, elementCount);
                EvaluateElements(expression, data, result, nameof(data));
                NDArray.CreateTensorSpan<T>(result, shape).CopyTo(destination);
            }
            finally
            {
                ArrayPool<T>.Shared.Return(rented);
            }
        }

        /// <summary>Evaluates every row without renting memory, if every value is one <see cref="double"/> per row.</summary>
        /// <param name="data">The table.</param>
        /// <param name="destination">Receives one value per row.</param>
        /// <param name="workspace">
        /// Memory for intermediate values, which needs the length that <see cref="ExpressionInterpreter.GetWorkspaceLength(CompiledExpression, DataFrame)"/> returns.
        /// </param>
        /// <exception cref="NotSupportedException">The expression calculates with arrays, integers, Boolean values or C# methods.</exception>
        /// <exception cref="ArgumentException">
        /// A span is too short, or the table lacks a column or has it with another element type or shape.
        /// </exception>
        public void Evaluate(DataFrame data, Span<double> destination, Span<double> workspace)
        {
            ExpressionInterpreter.Interpret(expression, data, destination, workspace);
        }

        /// <summary>Evaluates rows of plain numbers, such as one step of a simulation.</summary>
        /// <param name="inputs">
        /// The numbers for all columns of <see cref="CompiledExpression.DeclaredInputs"/> in this order, also for those that the
        /// expression does not read. Each row is complete before the next one starts, and an array is in row-major order.
        /// </param>
        /// <param name="destination">Receives the results in the same order. It needs at least one place for each element.</param>
        /// <param name="observationCount">The number of rows.</param>
        /// <exception cref="InvalidOperationException">
        /// The result has another element type, or a declared column has another element type than <see cref="double"/>.
        /// </exception>
        /// <exception cref="ArgumentException">There are too few or too many inputs, or the destination is too short.</exception>
        /// <exception cref="OverflowException">A result does not fit into its type.</exception>
        public void Evaluate<T>(ReadOnlySpan<double> inputs, Span<T> destination, int observationCount)
            where T : unmanaged
        {
            ArgumentOutOfRangeException.ThrowIfNegative(observationCount);
            ThrowIfOtherElementType<T>(expression);

            var rowLength = expression.PlainNumberLayout.RowLength;
            if (inputs.Length != rowLength * observationCount)
            {
                throw new ArgumentException(
                    $"{observationCount} rows with {rowLength} numbers each need {rowLength * observationCount} inputs, but there are {inputs.Length}.",
                    nameof(inputs));
            }

            var elementCount = (long)expression.ResultType.Shape.ElementCount * observationCount;
            ThrowIfTooShort(destination, elementCount);
            if (!PlainNumberInterpreter.TryInterpret(expression, inputs, observationCount, destination[..(int)elementCount], out var failedOperation))
                throw CreateOverflowException(failedOperation);
        }
    }

    // The exception for an unsuitable table names the parameter of the public method, which is not the one of Compile.
    private static CompiledExpression CompileFor(ExpressionTree expression, DataFrame data)
    {
        return ExpressionCompiler.Compile(expression, data.Schema, nameof(data), optimize: true);
    }

    private static Series<T> EvaluateToSeries<T>(CompiledExpression expression, DataFrame data)
        where T : unmanaged
    {
        ArrayShape shape = [data.RowCount, .. expression.ResultType.Shape.AsSpan()];
        var elements = new T[shape.ElementCount];
        EvaluateElements<T>(expression, data, elements, nameof(data));
        return new Series<T>(ResultName, NDArray.FromOwnedArray(shape, elements));
    }

    /// <summary>Evaluates every row into <paramref name="destination"/>, which has the element type and the length of the result.</summary>
    internal static void EvaluateElements<T>(CompiledExpression expression, DataFrame data, Span<T> destination, string dataParameterName)
        where T : unmanaged
    {
        if (expression.TypedProgram is null)
        {
            // The result is a double, so T is one as well and the cast changes nothing.
            ExpressionInterpreter.Interpret(expression, data, MemoryMarshal.Cast<T, double>(destination), dataParameterName);
            return;
        }

        if (!TypedExpressionInterpreter.TryInterpret(expression, data, destination, dataParameterName, out var failedOperation))
            throw CreateOverflowException(failedOperation);
    }

    private static void ThrowIfOtherElementType<T>(CompiledExpression expression)
    {
        var elementType = expression.ResultType.DType;
        if (DType.IsSupported<T>() && DType.Of<T>() == elementType)
            return;

        throw new InvalidOperationException(
            $"The expression gives elements of type {elementType}, not {(DType.IsSupported<T>() ? $"{DType.Of<T>()}" : typeof(T).Name)}.");
    }

    private static void ThrowIfTooShort<T>(Span<T> destination, long elementCount)
    {
        if (destination.Length < elementCount)
        {
            throw new ArgumentException(
                $"The destination needs at least {elementCount} places but has {destination.Length}.", nameof(destination));
        }
    }

    private static bool HasShape<T>(TensorSpan<T> values, ArrayShape shape)
    {
        if (values.Rank != shape.Rank)
            return false;

        for (var axis = 0; axis < shape.Rank; axis++)
        {
            if (values.Lengths[axis] != shape[axis])
                return false;
        }

        return true;
    }

    private static OverflowException CreateOverflowException(Operation operation)
    {
        return new OverflowException($"The operation {operation} has a result that does not fit into its type.");
    }
}
