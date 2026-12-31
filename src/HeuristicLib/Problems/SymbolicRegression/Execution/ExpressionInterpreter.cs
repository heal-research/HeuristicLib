using System.Buffers;
using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Evaluates expressions in which every value is one <see cref="double"/> per row.</summary>
/// <remarks>
/// Its methods throw a <see cref="NotSupportedException"/> for an expression with arrays, integers or Boolean values.
/// <see cref="ExpressionEvaluationExtensions"/> evaluates every expression.
/// </remarks>
public static class ExpressionInterpreter
{
    private const int BatchSize = 4096;

    /// <exception cref="ArgumentException">
    /// <paramref name="data"/> does not match <see cref="CompiledExpression.RequiredInputs"/>. The message names every unsuitable column.
    /// </exception>
    public static double[] Interpret(CompiledExpression expression, DataFrame data)
    {
        var result = new double[data.RowCount];
        Interpret(expression, data, result);
        return result;
    }

    public static void Interpret(CompiledExpression expression, DataFrame data, Span<double> destination) =>
        Interpret(expression, data, destination, nameof(data));

    // The exception for unsuitable data names the parameter of the public method that was called.
    internal static void Interpret(CompiledExpression expression, DataFrame data, Span<double> destination, string dataParameterName)
    {
        expression.ThrowIfUnsupportedForInterpreter();

        var varCount = expression.VariableReferenceCount;
        var rentedVars = varCount == 0 ? null : ArrayPool<ReadOnlyMemory<double>>.Shared.Rent(varCount);
        try
        {
            var variables = rentedVars is null ? [] : rentedVars.AsSpan(0, varCount);
            ResolveVariables(expression, data, variables, dataParameterName);
            InterpretWithRentedWorkspace(expression, variables, data.RowCount, destination);
        }
        finally
        {
            if (rentedVars is not null)
                ArrayPool<ReadOnlyMemory<double>>.Shared.Return(rentedVars, clearArray: true);
        }
    }

    public static void Interpret(CompiledExpression expression, DataFrame data, Span<double> destination, Span<double> workspace)
    {
        expression.ThrowIfUnsupportedForInterpreter();

        var varCount = expression.VariableReferenceCount;
        var rentedVars = varCount == 0 ? null : ArrayPool<ReadOnlyMemory<double>>.Shared.Rent(varCount);
        try
        {
            var variables = rentedVars is null ? [] : rentedVars.AsSpan(0, varCount);
            ResolveVariables(expression, data, variables, nameof(data));
            Interpret(expression, variables, data.RowCount, destination, workspace, knownWorkspaceLength: null);
        }
        finally
        {
            if (rentedVars is not null)
                ArrayPool<ReadOnlyMemory<double>>.Shared.Return(rentedVars, clearArray: true);
        }
    }

    internal static void InterpretWithRentedWorkspace(
        CompiledExpression expression, ReadOnlySpan<ReadOnlyMemory<double>> variables, int rowCount, Span<double> destination)
    {
        var workspaceLength = GetWorkspaceLength(expression, rowCount);
        if (workspaceLength == 0)
        {
            Interpret(expression, variables, rowCount, destination, [], workspaceLength);
            return;
        }

        var workspace = ArrayPool<double>.Shared.Rent(workspaceLength);
        try
        {
            Interpret(expression, variables, rowCount, destination, workspace.AsSpan(0, workspaceLength), workspaceLength);
        }
        finally
        {
            ArrayPool<double>.Shared.Return(workspace);
        }
    }

    public static int GetWorkspaceLength(CompiledExpression expression, DataFrame data) => GetWorkspaceLength(expression, data.RowCount);

    // A rented workspace passes the length it was sized to; a caller's workspace passes null and is measured after
    // the destination check.
    private static void Interpret(
        CompiledExpression expression, ReadOnlySpan<ReadOnlyMemory<double>> variables, int rowCount,
        Span<double> destination, Span<double> workspace, int? knownWorkspaceLength)
    {
        if (destination.Length < rowCount)
            throw new ArgumentException($"Destination must contain at least {rowCount} values but contains {destination.Length}.", nameof(destination));

        var workspaceLength = knownWorkspaceLength ?? GetWorkspaceLength(expression, rowCount);
        if (workspace.Length < workspaceLength)
            throw new ArgumentException($"Workspace must contain at least {workspaceLength} values but contains {workspace.Length}.", nameof(workspace));

        if (rowCount == 0)
            return;

        // Writing the first batches must not change the input of the later ones.
        if (rowCount > BatchSize && OverlapsAny(destination, variables))
        {
            var result = ArrayPool<double>.Shared.Rent(rowCount);
            try
            {
                Interpret(expression, variables, rowCount, result, workspace, workspaceLength);
                result.AsSpan(0, rowCount).CopyTo(destination);
            }
            finally
            {
                ArrayPool<double>.Shared.Return(result);
            }

            return;
        }

        var instructions = expression.InstructionsInPostOrder;
        if (instructions.Length == 1)
        {
            var single = instructions[0];
            if (single.Operation == Operation.Variable)
            {
                variables[single.PayloadIndex].Span.Slice(0, rowCount).CopyTo(destination);
                return;
            }

            if (single.Operation == Operation.Constant)
            {
                destination.Slice(0, rowCount).Fill(expression.GetConstant(single.PayloadIndex));
                return;
            }
        }

        var maxStackDepth = expression.MaximumStackDepth;
        Span<EvaluationStackEntry> entries = StackAllocation.Fits<EvaluationStackEntry>(maxStackDepth)
            ? stackalloc EvaluationStackEntry[maxStackDepth]
            : new EvaluationStackEntry[maxStackDepth];
        var lastIndex = instructions.Length - 1;

        for (var batchStart = 0; batchStart < rowCount; batchStart += BatchSize)
        {
            var batchSize = Math.Min(BatchSize, rowCount - batchStart);
            var batchDestination = destination.Slice(batchStart, batchSize);
            var stack = new EvaluationStack(workspace, entries, variables, batchStart, batchSize);

            for (var i = 0; i < lastIndex; i++)
            {
                var instruction = instructions[i];
                if (instruction.Operation == Operation.Variable)
                {
                    stack.PushVariable(instruction.PayloadIndex);
                }
                else if (instruction.Operation == Operation.Constant)
                {
                    stack.PushScalar(expression.GetConstant(instruction.PayloadIndex));
                }
                else
                {
                    ref readonly var info = ref OperationCatalog.GetInfoUnchecked(instruction.Operation);
                    Apply(ref stack, instruction.Operation, in info, destinationOverride: default);
                }
            }

            var finalInstruction = instructions[lastIndex];
            if (finalInstruction.Operation == Operation.Variable)
            {
                variables[finalInstruction.PayloadIndex].Span.Slice(batchStart, batchSize).CopyTo(batchDestination);
            }
            else if (finalInstruction.Operation == Operation.Constant)
            {
                batchDestination.Fill(expression.GetConstant(finalInstruction.PayloadIndex));
            }
            else
            {
                ref readonly var finalInfo = ref OperationCatalog.GetInfoUnchecked(finalInstruction.Operation);
                if (!Apply(ref stack, finalInstruction.Operation, in finalInfo, batchDestination))
                    stack.MaterializeResult(batchDestination);
            }
        }
    }

    private static bool OverlapsAny(Span<double> destination, ReadOnlySpan<ReadOnlyMemory<double>> variables)
    {
        foreach (var variable in variables)
        {
            if (destination.Overlaps(variable.Span))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Applies one operation, taking its behavior from the operation catalog. Returns <c>true</c> when the result was
    /// written directly into <paramref name="destinationOverride"/>.
    /// </summary>
    private static bool Apply(
        ref EvaluationStack stack, Operation operation, ref readonly NumericOperationInfo info, Span<double> destinationOverride)
    {
        if (info.Arity == 1)
        {
            ref readonly var unary = ref OperationCatalog.GetUnaryUnchecked(operation);
            var value = stack.Pop();
            if (value.Kind == StackEntryKind.Scalar)
            {
                stack.PushScalar(unary.Scalar(value.Scalar));
                return false;
            }

            var slotIndex = stack.Count;
            var operand = stack.Vector(value);
            var scratch = stack.ScratchSpans(slotIndex + 1, info.ScratchSpanCount);
            if (!destinationOverride.IsEmpty && !destinationOverride.Overlaps(operand) && !destinationOverride.Overlaps(stack.Workspace))
            {
                unary.Span(operand, destinationOverride, scratch);
                return true;
            }

            unary.Span(operand, stack.WorkspaceSlot(slotIndex), scratch);
            stack.PushWorkspace(slotIndex);
            return false;
        }

        ref readonly var binary = ref OperationCatalog.GetBinaryUnchecked(operation);
        var right = stack.Pop();
        var left = stack.Pop();
        if (left.Kind == StackEntryKind.Scalar && right.Kind == StackEntryKind.Scalar)
        {
            stack.PushScalar(binary.Scalar(left.Scalar, right.Scalar));
            return false;
        }

        var binarySlotIndex = stack.Count;
        // The right operand can be in the slot after the result, so the working memory follows both operands.
        var binaryScratch = stack.ScratchSpans(binarySlotIndex + 2, info.ScratchSpanCount);

        var leftOperand = left.Kind == StackEntryKind.Scalar
            ? Operand.FromScalar(left.Scalar)
            : Operand.FromSpan(stack.Vector(left));
        var rightOperand = right.Kind == StackEntryKind.Scalar
            ? Operand.FromScalar(right.Scalar)
            : Operand.FromSpan(stack.Vector(right));

        if (!destinationOverride.IsEmpty
            && (leftOperand.IsScalar || !destinationOverride.Overlaps(leftOperand.Span))
            && (rightOperand.IsScalar || !destinationOverride.Overlaps(rightOperand.Span))
            && !destinationOverride.Overlaps(stack.Workspace))
        {
            OperationCatalog.ApplyToSpan(in binary, leftOperand, rightOperand, destinationOverride, binaryScratch);
            return true;
        }

        var result = stack.WorkspaceSlot(binarySlotIndex);
        OperationCatalog.ApplyToSpan(in binary, leftOperand, rightOperand, result, binaryScratch);
        stack.PushWorkspace(binarySlotIndex);
        return false;
    }

    private static int GetWorkspaceLength(CompiledExpression expression, int rowCount)
    {
        expression.ThrowIfUnsupportedForInterpreter();
        return expression.MaximumWorkspaceSlots * Math.Min(rowCount, BatchSize);
    }

    private static void ResolveVariables(
        CompiledExpression expression, DataFrame data, Span<ReadOnlyMemory<double>> variables, string dataParameterName)
    {
        for (var i = 0; i < variables.Length; i++)
        {
            var variable = expression.GetVariableReference(i);
            variables[variable.Index] = ReadColumn(expression, variable.Name, data, dataParameterName);
        }
    }

    // The schema is created only for the message, because this runs for every evaluated expression.
    internal static ReadOnlyMemory<double> ReadColumn(CompiledExpression expression, string name, DataFrame data, string parameterName)
    {
        return data.TryGet<double>(name, out var series) && series.IsScalar
            ? series.GetValues()
            : throw expression.RequiredInputs.CreateMismatchException(data, parameterName);
    }

    private ref struct EvaluationStack
    {
        private readonly Span<double> workspace;
        private readonly ReadOnlySpan<ReadOnlyMemory<double>> variables;
        private readonly int batchStart;
        private readonly int batchSize;
        private readonly Span<EvaluationStackEntry> entries;
        private int count;

        internal EvaluationStack(Span<double> workspace, Span<EvaluationStackEntry> entries, ReadOnlySpan<ReadOnlyMemory<double>> variables, int batchStart, int batchSize)
        {
            this.workspace = workspace;
            this.entries = entries;
            this.variables = variables;
            this.batchStart = batchStart;
            this.batchSize = batchSize;
        }

        internal int Count => count;
        internal Span<double> Workspace => workspace;
        internal void PushVariable(int variableIndex) => entries[count++] = new EvaluationStackEntry(StackEntryKind.Variable, variableIndex);
        internal void PushScalar(double value) => entries[count++] = new EvaluationStackEntry(value);
        internal void PushWorkspace(int slotIndex) => entries[count++] = new EvaluationStackEntry(StackEntryKind.Workspace, slotIndex);
        internal EvaluationStackEntry Pop() => entries[--count];
        internal Span<double> WorkspaceSlot(int index) => workspace.Slice(index * batchSize, batchSize);

        internal ScratchSpans ScratchSpans(int firstSlot, int count) =>
            count == 0 ? Numerics.ScratchSpans.None : new ScratchSpans(workspace.Slice(firstSlot * batchSize, count * batchSize), count);

        internal ReadOnlySpan<double> Vector(EvaluationStackEntry entry)
        {
            return entry.Kind switch
            {
                StackEntryKind.Variable => variables[entry.Id].Span.Slice(batchStart, batchSize),
                StackEntryKind.Workspace => WorkspaceSlot(entry.Id),
                _ => throw new InvalidOperationException("Scalar stack entries do not have vector values.")
            };
        }

        internal void MaterializeResult(Span<double> destination)
        {
            var entry = entries[count - 1];
            if (entry.Kind == StackEntryKind.Scalar)
                destination.Fill(entry.Scalar);
            else
                Vector(entry).CopyTo(destination);
        }
    }

    private readonly struct EvaluationStackEntry
    {
        internal EvaluationStackEntry(StackEntryKind kind, int id)
        {
            Kind = kind;
            Id = id;
            Scalar = 0.0;
        }

        internal EvaluationStackEntry(double scalar)
        {
            Kind = StackEntryKind.Scalar;
            Id = 0;
            Scalar = scalar;
        }

        internal StackEntryKind Kind { get; }
        internal int Id { get; }
        internal double Scalar { get; }
    }

    private enum StackEntryKind
    {
        Variable,
        Workspace,
        Scalar
    }
}
