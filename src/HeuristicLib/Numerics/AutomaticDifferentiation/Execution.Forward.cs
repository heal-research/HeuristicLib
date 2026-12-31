using System.Runtime.CompilerServices;

namespace HEAL.HeuristicLib.Numerics.AutomaticDifferentiation;

internal sealed partial class Execution
{
    /// <remarks>
    /// An instruction independent of every input has one value rather than a span of them, so the whole subexpression
    /// is evaluated once instead of once per row.
    /// </remarks>
    private void EvaluateScalarInstructions(ReadOnlySpan<double> parameters)
    {
        var instructions = program.Instructions;
        var constants = program.Constants;

        for (var instructionIndex = 0; instructionIndex < instructions.Length; instructionIndex++)
        {
            ref readonly var instruction = ref instructions[instructionIndex];
            if (instruction.DependsOnInput)
            {
                continue;
            }

            if (instruction.Operation == Operation.Parameter)
            {
                scalarPrimals[instructionIndex] = parameters[instruction.PayloadIndex];
            }
            else if (instruction.Operation == Operation.Constant)
            {
                scalarPrimals[instructionIndex] = constants[instruction.PayloadIndex];
            }
            else
            {
                scalarPrimals[instructionIndex] = EvaluateScalar(instruction);
            }
        }
    }

    // An array depends on an input, so there is nothing to reduce here.
    private double EvaluateScalar(in Instruction instruction)
    {
        var left = scalarPrimals[instruction.LeftOperand];
        if (instruction.Operation is not Operation operation)
            return left;
        if (operation == Operation.Where)
            return IsTrue(scalarPrimals[instruction.Condition]) ? left : scalarPrimals[instruction.RightOperand];

        return OperationCatalog.GetInfoUnchecked(operation).Arity == 1
            ? OperationCatalog.GetUnaryUnchecked(operation).Scalar(left)
            : OperationCatalog.GetBinaryUnchecked(operation).Scalar(left, scalarPrimals[instruction.RightOperand]);
    }

    private void EvaluateInputDependentInstructions(BatchRange batch)
    {
        var instructions = program.Instructions;
        for (var instructionIndex = 0; instructionIndex < instructions.Length; instructionIndex++)
        {
            ref readonly var instruction = ref instructions[instructionIndex];
            if (!instruction.DependsOnInput || instruction.Operation == Operation.Variable)
            {
                continue;
            }

            var destination = GetVectorPrimalSlot(instruction, batch.Count);
            if (instruction.Operation is not Operation operation)
            {
                Expand(instruction, batch, destination);
                continue;
            }

            ref readonly var info = ref OperationCatalog.GetInfoUnchecked(operation);
            if (info.Kind == OperationKind.Reduction)
                Reduce(operation, instruction, batch, destination);
            else if (info.Kind == OperationKind.Selection)
                Select(instruction, batch, destination);
            else if (info.Kind == OperationKind.ExternalCall)
                Call(instruction, batch);
            else if (info.Kind == OperationKind.Indexing)
                Take(instruction, batch, destination);
            else if (info.Arity == 1)
                EvaluateUnary(operation, instruction, batch, destination);
            else
                EvaluateBinary(operation, instruction, batch, destination);
        }
    }

    private void Expand(in Instruction instruction, BatchRange batch, Span<double> destination)
    {
        var operand = GetPrimalValues(instruction.LeftOperand, batch);
        if (operand.IsScalar)
        {
            destination.Fill(operand.Scalar);
            return;
        }

        var source = operand.Span;
        var expansion = program.Expansions[instruction.PayloadIndex];
        var sourceCount = expansion.Source.ElementCount;
        var targetCount = expansion.Target.ElementCount;
        for (var row = 0; row < batch.Count; row++)
        {
            ArrayExpansion.Expand(
                source.Slice(row * sourceCount, sourceCount), expansion.Source.AsSpan(),
                destination.Slice(row * targetCount, targetCount), expansion.Target.AsSpan());
        }
    }

    private void Take(in Instruction instruction, BatchRange batch, Span<double> destination)
    {
        var source = GetVectorPrimal(instruction.LeftOperand, batch);
        var sourceCount = source.Length / batch.Count;
        var count = instruction.ElementCount;
        for (var row = 0; row < batch.Count; row++)
            source.Slice((row * sourceCount) + instruction.PayloadIndex, count).CopyTo(destination[(row * count)..]);
    }

    private void Reduce(Operation operation, in Instruction instruction, BatchRange batch, Span<double> destination)
    {
        // An operation with one operand gets it twice.
        var left = GetVectorPrimal(instruction.LeftOperand, batch);
        var right = instruction.RightOperand < 0 ? left : GetVectorPrimal(instruction.RightOperand, batch);
        var elementCount = left.Length / batch.Count;
        var reduce = OperationCatalog.GetReductionUnchecked(operation).Value;
        for (var row = 0; row < destination.Length; row++)
            destination[row] = reduce(left.Slice(row * elementCount, elementCount), right.Slice(row * elementCount, elementCount));
    }

    private void Select(in Instruction instruction, BatchRange batch, Span<double> destination)
    {
        var condition = GetPrimalValues(instruction.Condition, batch);
        var whenTrue = GetPrimalValues(instruction.LeftOperand, batch);
        var whenFalse = GetPrimalValues(instruction.RightOperand, batch);
        for (var i = 0; i < destination.Length; i++)
            destination[i] = IsTrue(condition[i]) ? whenTrue[i] : whenFalse[i];
    }

#pragma warning disable S1244 // a condition is exactly 0 or 1
    private static bool IsTrue(double condition) => condition != 0.0;
#pragma warning restore S1244

    /// <remarks>
    /// At least one operand depends on an input, because otherwise this instruction would not, so the operands are
    /// never both single values and the catalog always has a span-producing shape to apply.
    /// </remarks>
    // .NET 10 would inline this method and EvaluateUnary into the loop over the instructions, which makes a fit about 15 % slower.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private void EvaluateBinary(Operation operation, in Instruction instruction, BatchRange batch, Span<double> destination)
    {
        var left = GetPrimalValues(instruction.LeftOperand, batch);
        var right = GetPrimalValues(instruction.RightOperand, batch);

        OperationCatalog.ApplyToSpan(
            in OperationCatalog.GetBinaryUnchecked(operation), left, right, destination, ScratchFor(destination.Length));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void EvaluateUnary(Operation operation, in Instruction instruction, BatchRange batch, Span<double> destination)
    {
        OperationCatalog.GetUnaryUnchecked(operation)
            .Span(GetVectorPrimal(instruction.LeftOperand, batch), destination, ScratchFor(destination.Length));
    }

    private ReadOnlySpan<double> GetVectorPrimal(int instructionIndex, BatchRange batch)
    {
        ref readonly var instruction = ref program.Instructions[instructionIndex];
        return instruction.Operation == Operation.Variable
            ? inputColumns[instruction.PayloadIndex].Span.Slice(batch.Offset * instruction.ElementCount, batch.Count * instruction.ElementCount)
            : GetVectorPrimalSlot(instruction, batch.Count);
    }

    private Span<double> GetVectorPrimalSlot(in Instruction instruction, int count)
    {
        return vectorPrimals.AsSpan(instruction.VectorPrimalSlot * batchCapacity, count * instruction.ElementCount);
    }

    private ScratchSpans ScratchFor(int count) =>
        scratchSpanCount == 0 ? ScratchSpans.None : new ScratchSpans(scratch.AsSpan(0, scratchSpanCount * count), scratchSpanCount);
}
