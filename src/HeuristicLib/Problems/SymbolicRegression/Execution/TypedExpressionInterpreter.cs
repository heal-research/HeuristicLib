using System.Buffers;
using System.Runtime.InteropServices;
using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Evaluates expressions with arrays, integers or Boolean values.</summary>
/// <remarks><see cref="ExpressionInterpreter"/> evaluates the others.</remarks>
internal static class TypedExpressionInterpreter
{
    /// <summary>Evaluates the expression for every row, unless a result does not fit into its type.</summary>
    /// <param name="expression">An expression with a <see cref="CompiledExpression.TypedProgram"/>.</param>
    /// <param name="data">The table, which must match <see cref="CompiledExpression.RequiredInputs"/>.</param>
    /// <param name="destination">Receives the elements of all rows in row-major order. It is unusable after a failure.</param>
    /// <param name="dataParameterName">The parameter of the public method that received the table, for an exception.</param>
    /// <param name="failedOperation">The operation whose result does not fit.</param>
    internal static bool TryInterpret<T>(
        CompiledExpression expression, DataFrame data, Span<T> destination, string dataParameterName, out Operation failedOperation)
        where T : unmanaged
    {
        var inputs = expression.RequiredInputs;
        if (!inputs.Matches(data))
            throw inputs.CreateMismatchException(data, dataParameterName);

        return TryInterpret(expression, inputs.SelectColumns(data), data.RowCount, destination, out failedOperation);
    }

    /// <param name="expression">An expression with a <see cref="CompiledExpression.TypedProgram"/>.</param>
    /// <param name="columns">The columns of <see cref="CompiledExpression.RequiredInputs"/> in the same order.</param>
    /// <param name="rowCount">The number of rows in every column.</param>
    /// <param name="destination">Receives the elements of all rows in row-major order. It is unusable after a failure.</param>
    /// <param name="failedOperation">The operation whose result does not fit.</param>
    internal static bool TryInterpret<T>(
        CompiledExpression expression, Series[] columns, int rowCount, Span<T> destination, out Operation failedOperation)
        where T : unmanaged
    {
        // Writing the first blocks must not change the input of the later ones.
        if (rowCount <= expression.TypedProgram!.BlockRowCount || !OverlapsAny(destination, columns))
            return TryInterpretBlocks(expression, columns, rowCount, destination, out failedOperation);

        var rented = ArrayPool<T>.Shared.Rent(destination.Length);
        try
        {
            var result = rented.AsSpan(0, destination.Length);
            if (!TryInterpretBlocks(expression, columns, rowCount, result, out failedOperation))
                return false;

            result.CopyTo(destination);
            return true;
        }
        finally
        {
            ArrayPool<T>.Shared.Return(rented);
        }
    }

    private static bool TryInterpretBlocks<T>(
        CompiledExpression expression, Series[] columns, int rowCount, Span<T> destination, out Operation failedOperation)
        where T : unmanaged
    {
        var program = expression.TypedProgram!;
        var blockRowCount = program.BlockRowCount;
        var bufferRowCount = Math.Min(blockRowCount, rowCount);
        var length = program.LengthPerRow;
        var doubles = ArrayPool<double>.Shared.Rent((int)length.Doubles * bufferRowCount);
        var integers = ArrayPool<int>.Shared.Rent((int)length.Integers * bufferRowCount);
        var booleans = ArrayPool<bool>.Shared.Rent((int)length.Booleans * bufferRowCount);
        try
        {
            for (var start = 0; start < rowCount; start += blockRowCount)
            {
                var block = new RowBlock(start, BufferStart: 0, Math.Min(blockRowCount, rowCount - start), bufferRowCount);
                var evaluation = new BlockEvaluation(
                    expression, columns, block,
                    new ValueStore<double>(columns, doubles, block),
                    new ValueStore<int>(columns, integers, block),
                    new ValueStore<bool>(columns, booleans, block));
                if (!evaluation.TryRun(program.Steps, out failedOperation))
                    return false;

                var elementCount = program.Result.Type.Shape.ElementCount;
                evaluation.CopyTo(program.Result, destination.Slice(start * elementCount, block.Count * elementCount));
            }

            failedOperation = Operation.Invalid;
            return true;
        }
        finally
        {
            ArrayPool<double>.Shared.Return(doubles);
            ArrayPool<int>.Shared.Return(integers);
            ArrayPool<bool>.Shared.Return(booleans);
        }
    }

    private static bool OverlapsAny<T>(Span<T> destination, Series[] columns)
        where T : unmanaged
    {
        // Only a column with the same element type can use the same memory.
        foreach (var column in columns.OfType<Series<T>>())
        {
            if (destination.Overlaps(column.Data.AsSpan()))
                return true;
        }

        return false;
    }

    /// <param name="Start">The first row in the columns.</param>
    /// <param name="BufferStart">The first row in the buffers.</param>
    /// <param name="Count">The number of rows.</param>
    /// <param name="BufferRowCount">The number of rows for which the buffers have places.</param>
    private readonly record struct RowBlock(int Start, int BufferStart, int Count, int BufferRowCount);

    /// <summary>Finds the elements of the values with one element type for one block of rows.</summary>
    private readonly struct ValueStore<T>(Series[] columns, T[] buffer, RowBlock block)
        where T : unmanaged
    {
        /// <summary>Returns the elements of a value that is not a constant.</summary>
        internal ReadOnlySpan<T> Read(TypedValue value)
        {
            if (value.Source == ValueSource.Buffer)
                return Write(value);

            var elementCount = value.Type.Shape.ElementCount;
            return columns[value.Position].As<T>().Data.AsSpan().Slice(block.Start * elementCount, block.Count * elementCount);
        }

        /// <summary>Returns the place of a value in the buffer.</summary>
        internal Span<T> Write(TypedValue value) => buffer.AsSpan(GetStart(value), block.Count * value.Type.Shape.ElementCount);

        internal Span<T> GetScratch(int position, int length) => buffer.AsSpan(position * block.BufferRowCount, length);

        /// <summary>Gives the steps of a branch their own columns and rows, but the same buffer.</summary>
        internal ValueStore<T> WithRows(Series[] branchColumns, RowBlock branchBlock) => new(branchColumns, buffer, branchBlock);

        /// <summary>Moves the elements of each row of a value to the row in <paramref name="rows"/> at the same position.</summary>
        internal void Reorder(TypedValue value, ReadOnlySpan<int> rows)
        {
            var elementCount = value.Type.Shape.ElementCount;
            var elements = Write(value);
            var rented = ArrayPool<T>.Shared.Rent(elements.Length);
            try
            {
                var source = rented.AsSpan(0, elements.Length);
                elements.CopyTo(source);
                if (elementCount == 1)
                {
                    for (var i = 0; i < rows.Length; i++)
                        elements[rows[i]] = source[i];
                    return;
                }

                for (var i = 0; i < rows.Length; i++)
                    source.Slice(i * elementCount, elementCount).CopyTo(elements[(rows[i] * elementCount)..]);
            }
            finally
            {
                ArrayPool<T>.Shared.Return(rented);
            }
        }

        /// <summary>Returns a value that is not a constant for a method of the user.</summary>
        internal RowValues GetRows(TypedValue value)
        {
            return value.Source == ValueSource.Buffer
                ? new RowValues(buffer, GetStart(value), block.Count, value.Type.Shape)
                : RowValues.FromColumn(columns[value.Position].As<T>().Data.AsMemory(), block.Start, block.Count, value.Type.Shape);
        }

        private int GetStart(TypedValue value)
        {
            return (value.Position * block.BufferRowCount) + (block.BufferStart * value.Type.Shape.ElementCount);
        }

        /// <summary>
        /// Copies some neighboring elements of each row. Each result comes before the elements of the later rows, so it can take
        /// their place.
        /// </summary>
        internal void CopyElements(TypedStep step)
        {
            var source = Read(step.Left);
            var result = Write(step.Result);
            var sourceCount = step.Left.Type.Shape.ElementCount;
            var resultCount = step.Result.Type.Shape.ElementCount;
            for (var row = 0; row < block.Count; row++)
                source.Slice((row * sourceCount) + step.FirstElement, resultCount).CopyTo(result[(row * resultCount)..]);
        }

        /// <summary>Repeats the elements of a value until each row has the shape of <paramref name="target"/>.</summary>
        internal void Expand(TypedValue source, TypedValue target)
        {
            var elements = Read(source);
            var result = Write(target);
            if (elements.Length == result.Length)
            {
                elements.CopyTo(result);
                return;
            }

            var sourceCount = source.Type.Shape.ElementCount;
            var targetCount = target.Type.Shape.ElementCount;
            for (var row = 0; row < block.Count; row++)
            {
                ArrayExpansion.Expand(
                    elements.Slice(row * sourceCount, sourceCount), source.Type.Shape.AsSpan(),
                    result.Slice(row * targetCount, targetCount), target.Type.Shape.AsSpan());
            }
        }
    }

    /// <summary>Runs the steps of a program for one block of rows.</summary>
    private readonly struct BlockEvaluation(
        CompiledExpression expression, Series[] columns, RowBlock block,
        ValueStore<double> doubles, ValueStore<int> integers, ValueStore<bool> booleans)
    {
        /// <summary>Runs all steps, unless a result does not fit into its type.</summary>
        internal bool TryRun(ValueArray<TypedStep> steps, out Operation failedOperation)
        {
            foreach (var step in steps)
            {
                failedOperation = step.Operation ?? Operation.Invalid;
                if (!step.Branches.IsEmpty ? !TryRunBranches(step, out failedOperation) : !TryRun(step))
                    return false;
            }

            failedOperation = Operation.Invalid;
            return true;
        }

        /// <summary>Runs each branch only for its rows. If all rows need the same one, nothing is copied.</summary>
        private bool TryRunBranches(TypedStep step, out Operation failedOperation)
        {
            var isCondition = step.Left.Type.DType == DType.Boolean;
            var counts = isCondition ? CountRows(booleans.Read(step.Left)) : BranchRows.Count(integers.Read(step.Left), step.Branches.Count);
            var only = Array.IndexOf(counts, block.Count);
            if (only >= 0)
                return TryRun(step.Branches[only].Steps, out failedOperation);

            var rows = isCondition ? SortByCondition(booleans.Read(step.Left), counts[0]) : BranchRows.Sort(integers.Read(step.Left), counts);
            var start = 0;
            for (var i = 0; i < counts.Length; i++)
            {
                if (counts[i] > 0 && !TryRunBranch(step.Branches[i], rows.AsSpan(start, counts[i]), start, out failedOperation))
                    return false;

                start += counts[i];
            }

            Reorder(step.Result, rows);
            failedOperation = Operation.Invalid;
            return true;
        }

        private static int[] CountRows(ReadOnlySpan<bool> condition)
        {
            var trueCount = condition.Count(true);
            return [trueCount, condition.Length - trueCount];
        }

        /// <summary>Lists the rows whose condition is true before the others. Otherwise the rows keep their order.</summary>
        private static int[] SortByCondition(ReadOnlySpan<bool> condition, int trueCount)
        {
            var rows = new int[condition.Length];
            var nextTrue = 0;
            for (var row = 0; row < rows.Length; row++)
            {
                // Without a jump, because the processor cannot predict the condition of each row.
                var isTrue = Convert.ToInt32(condition[row]);
                var nextFalse = trueCount + row - nextTrue;
                rows[(isTrue * nextTrue) + ((1 - isTrue) * nextFalse)] = row;
                nextTrue += isTrue;
            }

            return rows;
        }

        /// <summary>Runs a branch for some rows of this block and writes the results one after the other.</summary>
        private bool TryRunBranch(TypedBranch branch, ReadOnlySpan<int> rows, int bufferStart, out Operation failedOperation)
        {
            Series[] branchColumns = [.. columns];
            foreach (var column in branch.Columns)
                branchColumns[column] = columns[column].SelectRows(rows, block.Start);

            var branchBlock = new RowBlock(Start: 0, block.BufferStart + bufferStart, rows.Length, block.BufferRowCount);
            var evaluation = new BlockEvaluation(
                expression, branchColumns, branchBlock,
                doubles.WithRows(branchColumns, branchBlock),
                integers.WithRows(branchColumns, branchBlock),
                booleans.WithRows(branchColumns, branchBlock));
            return evaluation.TryRun(branch.Steps, out failedOperation);
        }

        private void Reorder(TypedValue value, ReadOnlySpan<int> rows)
        {
            switch (value.Type.DType)
            {
                case DType.Int32:
                    integers.Reorder(value, rows);
                    break;
                case DType.Boolean:
                    booleans.Reorder(value, rows);
                    break;
                default:
                    doubles.Reorder(value, rows);
                    break;
            }
        }

        private bool TryRun(TypedStep step)
        {
            if (step.Operation is not Operation operation)
            {
                Expand(step.Left, step.Result);
                return true;
            }

            switch (OperationCatalog.GetInfoUnchecked(operation).Kind)
            {
                case OperationKind.Conversion:
                    return TryConvert(step);
                case OperationKind.Reduction:
                    return TryReduce(operation, step);
                case OperationKind.Comparison when step.Left.Type.DType != DType.Boolean:
                    TypedKernels.Compare(operation, doubles.Read(step.Left), doubles.Read(step.Right), booleans.Write(step.Result));
                    return true;
                case OperationKind.Comparison or OperationKind.Logic:
                    TypedKernels.Combine(operation, booleans.Read(step.Left), booleans.Read(step.Right), booleans.Write(step.Result));
                    return true;
                case OperationKind.Test:
                    TypedKernels.Test(operation, doubles.Read(step.Left), booleans.Write(step.Result));
                    return true;
                case OperationKind.Selection when operation == Operation.Switch:
                    Choose(step);
                    return true;
                case OperationKind.Selection:
                    Select(step);
                    return true;
                case OperationKind.ExternalCall:
                    Call(step);
                    return true;
                case OperationKind.Indexing:
                    CopyElements(step);
                    return true;
                default:
                    if (step.Result.Type.DType == DType.Int32)
                        return TypedKernels.TryCalculate(operation, integers.Read(step.Left), integers.Read(step.Right), integers.Write(step.Result));

                    Calculate(operation, step);
                    return true;
            }
        }

        /// <summary>Copies the result of the program.</summary>
        internal void CopyTo<T>(TypedValue result, Span<T> destination)
            where T : unmanaged
        {
            // T is the element type of the result, so these casts change nothing.
            var constant = GetConstant(result);
            switch (result.Type.DType)
            {
                case DType.Int32:
                    CopyTo(integers, result, (int)constant, MemoryMarshal.Cast<T, int>(destination));
                    break;
                case DType.Boolean:
                    CopyTo(booleans, result, constant != 0.0, MemoryMarshal.Cast<T, bool>(destination));
                    break;
                default:
                    CopyTo(doubles, result, constant, MemoryMarshal.Cast<T, double>(destination));
                    break;
            }
        }

        private static void CopyTo<T>(ValueStore<T> store, TypedValue result, T constant, Span<T> destination)
            where T : unmanaged
        {
            if (result.Source == ValueSource.Constant)
                destination.Fill(constant);
            else
                store.Read(result).CopyTo(destination);
        }

        private void Expand(TypedValue source, TypedValue target)
        {
            var constant = GetConstant(source);
            switch (source.Type.DType)
            {
                case DType.Int32:
                    Expand(integers, source, (int)constant, target);
                    break;
                case DType.Boolean:
                    Expand(booleans, source, constant != 0.0, target);
                    break;
                default:
                    Expand(doubles, source, constant, target);
                    break;
            }
        }

        private static void Expand<T>(ValueStore<T> store, TypedValue source, T constant, TypedValue target)
            where T : unmanaged
        {
            if (source.Source == ValueSource.Constant)
                store.Write(target).Fill(constant);
            else
                store.Expand(source, target);
        }

        // Constants of every type are stored as numbers.
        private double GetConstant(TypedValue value) => value.Source == ValueSource.Constant ? expression.GetConstant(value.Position) : 0.0;

        private bool TryConvert(TypedStep step)
        {
            switch (step.Result.Type.DType)
            {
                case DType.Int32:
                    return TryConvertToInt32(step.Left, integers.Write(step.Result));
                case DType.Boolean:
                    return TryConvertToBoolean(step.Left, booleans.Write(step.Result));
                default:
                    ConvertToFloat64(step.Left, doubles.Write(step.Result));
                    return true;
            }
        }

        private void ConvertToFloat64(TypedValue source, Span<double> result)
        {
            if (source.Type.DType == DType.Int32)
                TypedKernels.Convert(integers.Read(source), result);
            else
                TypedKernels.Convert(booleans.Read(source), result);
        }

        private bool TryConvertToInt32(TypedValue source, Span<int> result)
        {
            if (source.Type.DType == DType.Float64)
                return TypedKernels.TryConvert(doubles.Read(source), result);

            TypedKernels.Convert(booleans.Read(source), result);
            return true;
        }

        private bool TryConvertToBoolean(TypedValue source, Span<bool> result)
        {
            if (source.Type.DType == DType.Float64)
                return TypedKernels.TryConvert(doubles.Read(source), result);

            TypedKernels.Convert(integers.Read(source), result);
            return true;
        }

        /// <summary>Reduces one row after the other. Each result comes before the elements of the later rows, so it can take their place.</summary>
        private bool TryReduce(Operation operation, TypedStep step)
        {
            var count = step.Left.Type.Shape.ElementCount;
            var (operandType, resultType) = (step.Left.Type.DType, step.Result.Type.DType);
            if (operandType == DType.Boolean)
            {
                var flags = booleans.Read(step.Left);
                var results = booleans.Write(step.Result);
                for (var row = 0; row < results.Length; row++)
                    results[row] = TypedKernels.Reduce(operation, flags.Slice(row * count, count));
            }
            else if (operandType == DType.Int32)
            {
                var left = integers.Read(step.Left);
                var right = integers.Read(step.Right);
                var results = integers.Write(step.Result);
                for (var row = 0; row < results.Length; row++)
                {
                    if (!TypedKernels.TryReduce(operation, left.Slice(row * count, count), right.Slice(row * count, count), out results[row]))
                        return false;
                }
            }
            else
            {
                var left = doubles.Read(step.Left);
                var right = doubles.Read(step.Right);
                var reduce = OperationCatalog.GetReductionUnchecked(operation).Value;
                var numbers = resultType == DType.Float64 ? doubles.Write(step.Result) : [];
                var positions = resultType == DType.Int32 ? integers.Write(step.Result) : [];
                for (var row = 0; row < numbers.Length; row++)
                    numbers[row] = reduce(left.Slice(row * count, count), right.Slice(row * count, count));
                for (var row = 0; row < positions.Length; row++)
                    positions[row] = (int)reduce(left.Slice(row * count, count), right.Slice(row * count, count));
            }

            return true;
        }

        private void Select(TypedStep step)
        {
            var condition = booleans.Read(step.Left);
            var (whenTrue, whenFalse) = (step.Operands[1], step.Operands[2]);
            switch (step.Result.Type.DType)
            {
                case DType.Int32:
                    TypedKernels.Select(condition, integers.Read(whenTrue), integers.Read(whenFalse), integers.Write(step.Result));
                    break;
                case DType.Boolean:
                    TypedKernels.Select(condition, booleans.Read(whenTrue), booleans.Read(whenFalse), booleans.Write(step.Result));
                    break;
                default:
                    TypedKernels.Select(condition, doubles.Read(whenTrue), doubles.Read(whenFalse), doubles.Write(step.Result));
                    break;
            }
        }

        /// <summary>Looks up one of several fixed numbers for each row.</summary>
        private void Choose(TypedStep step)
        {
            var positions = integers.Read(step.Left);
            var values = new double[step.Operands.Count - 1];
            for (var i = 0; i < values.Length; i++)
                values[i] = GetConstant(step.Operands[i + 1]);

            switch (step.Result.Type.DType)
            {
                case DType.Int32:
                    Choose(positions, Array.ConvertAll(values, value => (int)value), integers.Write(step.Result));
                    break;
                case DType.Boolean:
                    Choose(positions, Array.ConvertAll(values, value => value != 0.0), booleans.Write(step.Result));
                    break;
                default:
                    Choose(positions, values, doubles.Write(step.Result));
                    break;
            }
        }

        private static void Choose<T>(ReadOnlySpan<int> positions, T[] values, Span<T> result)
        {
            for (var row = 0; row < result.Length; row++)
                result[row] = values[positions[row]];
        }

        private void CopyElements(TypedStep step)
        {
            switch (step.Result.Type.DType)
            {
                case DType.Int32:
                    integers.CopyElements(step);
                    break;
                case DType.Boolean:
                    booleans.CopyElements(step);
                    break;
                default:
                    doubles.CopyElements(step);
                    break;
            }
        }

        private void Call(TypedStep step)
        {
            var values = new RowValues[step.Operands.Count + 1];
            for (var i = 0; i < step.Operands.Count; i++)
                values[i] = GetRows(step.Operands[i]);

            values[^1] = GetRows(step.Result);
            step.Function!.Compute(values);
        }

        private RowValues GetRows(TypedValue value)
        {
            return value.Type.DType switch
            {
                DType.Int32 => integers.GetRows(value),
                DType.Boolean => booleans.GetRows(value),
                _ => doubles.GetRows(value)
            };
        }

        private void Calculate(Operation operation, TypedStep step)
        {
            var result = doubles.Write(step.Result);
            ref readonly var info = ref OperationCatalog.GetInfoUnchecked(operation);
            var scratch = new ScratchSpans(doubles.GetScratch(step.ScratchPosition, info.ScratchSpanCount * result.Length), info.ScratchSpanCount);
            if (info.Arity == 1)
                OperationCatalog.GetUnaryUnchecked(operation).Span(doubles.Read(step.Left), result, scratch);
            else
                OperationCatalog.ApplyToSpan(in OperationCatalog.GetBinaryUnchecked(operation), GetOperand(step.Left), GetOperand(step.Right), result, scratch);
        }

        private Operand GetOperand(TypedValue value)
        {
            return value.Source == ValueSource.Constant ? Operand.FromScalar(GetConstant(value)) : Operand.FromSpan(doubles.Read(value));
        }
    }
}
