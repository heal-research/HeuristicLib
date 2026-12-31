using System.Numerics.Tensors;

namespace HEAL.HeuristicLib.Numerics.AutomaticDifferentiation;

internal sealed partial class Execution
{
    private void DifferentiateInputIndependent(Span<double> jacobian)
    {
        if (program.AdjointSlotCount == 0)
            return;

        RunReverseSweep(new BatchRange(0, 1));
        var instructions = program.Instructions;
        var parameterInstructionIndices = program.ParameterInstructionIndices;
        for (var parameterIndex = 0; parameterIndex < parameterInstructionIndices.Length; parameterIndex++)
        {
            ref readonly var parameterInstruction = ref instructions[parameterInstructionIndices[parameterIndex]];
            var value = GetAdjoints(parameterInstruction, 1)[0];
            jacobian.Slice(parameterIndex * rowCount, rowCount).Fill(value);
        }
    }

    /// <remarks>
    /// The sweep runs backwards, so an instruction's own adjoints are complete by the time it is reached and can be
    /// pushed onto its operands. What each operation contributes is declared with the operation; this decides only
    /// which operands are active, gathers the forward values a rule may need, and calls it.
    /// </remarks>
    private void DifferentiateBatch(BatchRange batch, Span<double> jacobian)
    {
        if (program.AdjointSlotCount == 0)
            return;

        RunReverseSweep(batch);
        var instructions = program.Instructions;
        var parameterInstructionIndices = program.ParameterInstructionIndices;
        for (var parameterIndex = 0; parameterIndex < parameterInstructionIndices.Length; parameterIndex++)
        {
            ref readonly var parameterInstruction = ref instructions[parameterInstructionIndices[parameterIndex]];
            var target = jacobian.Slice((parameterIndex * rowCount) + batch.Offset, batch.Count);
            GetAdjoints(parameterInstruction, batch.Count).CopyTo(target);
        }
    }

    private void RunReverseSweep(BatchRange batch)
    {
        batchAdjoints.AsSpan(0, program.AdjointSlotCount * batch.Count).Clear();
        var instructions = program.Instructions;
        var root = instructions[program.RootInstructionIndex];
        if (root.DependsOnParameter)
        {
            GetAdjoints(root, batch.Count).Fill(1.0);
        }

        for (var instructionIndex = instructions.Length - 1; instructionIndex >= 0; instructionIndex--)
        {
            ref readonly var instruction = ref instructions[instructionIndex];
            if (!instruction.DependsOnParameter || instruction.Operation == Operation.Parameter)
            {
                continue;
            }

            var upstream = GetAdjoints(instruction, batch.Count);
            if (instruction.Operation is not Operation operation)
            {
                AccumulateExpandedAdjoints(instruction, batch, upstream);
                continue;
            }

            ref readonly var info = ref OperationCatalog.GetInfoUnchecked(operation);
            if (info.Kind == OperationKind.Reduction)
                AccumulateReductionAdjoints(operation, instructionIndex, instruction, batch, upstream);
            else if (info.Kind == OperationKind.Selection)
                AccumulateSelectionAdjoints(instruction, batch, upstream);
            else if (info.Kind == OperationKind.ExternalCall)
                AccumulateCallAdjoints(instruction, batch);
            else if (info.Kind == OperationKind.Indexing)
                AccumulateTakenAdjoints(instruction, batch, upstream);
            else if (info.Arity == 1)
                AccumulateUnaryAdjoints(operation, instructionIndex, instruction, batch, upstream);
            else
                AccumulateBinaryAdjoints(operation, instructionIndex, instruction, batch, upstream);
        }
    }

    /// <summary>Gives every repeated element the sum over the places where it was repeated.</summary>
    private void AccumulateExpandedAdjoints(in Instruction instruction, BatchRange batch, ReadOnlySpan<double> upstream)
    {
        if (!TryGetAdjoints(instruction.LeftOperand, batch.Count, out var operandAdjoints))
            return;

        var expansion = program.Expansions[instruction.PayloadIndex];
        var sourceCount = expansion.Source.ElementCount;
        var targetCount = expansion.Target.ElementCount;
        for (var row = 0; row < batch.Count; row++)
        {
            ArrayExpansion.AddTo(
                operandAdjoints.Slice(row * sourceCount, sourceCount), expansion.Source.AsSpan(),
                upstream.Slice(row * targetCount, targetCount), expansion.Target.AsSpan());
        }
    }

    /// <summary>Gives the taken elements their adjoints. The others have no part in the result.</summary>
    private void AccumulateTakenAdjoints(in Instruction instruction, BatchRange batch, ReadOnlySpan<double> upstream)
    {
        if (!TryGetAdjoints(instruction.LeftOperand, batch.Count, out var operandAdjoints))
            return;

        var operandCount = operandAdjoints.Length / batch.Count;
        var count = instruction.ElementCount;
        for (var row = 0; row < batch.Count; row++)
        {
            var target = operandAdjoints.Slice((row * operandCount) + instruction.PayloadIndex, count);
            TensorPrimitives.Add(target, upstream.Slice(row * count, count), target);
        }
    }

    private void AccumulateReductionAdjoints(Operation operation, int instructionIndex, in Instruction instruction, BatchRange batch, ReadOnlySpan<double> upstream)
    {
        TryGetAdjoints(instruction.LeftOperand, batch.Count, out var leftAdjoints);
        Span<double> rightAdjoints = [];
        if (instruction.RightOperand >= 0)
            TryGetAdjoints(instruction.RightOperand, batch.Count, out rightAdjoints);

        var left = GetVectorPrimal(instruction.LeftOperand, batch);
        var right = instruction.RightOperand < 0 ? left : GetVectorPrimal(instruction.RightOperand, batch);
        var result = GetPrimalValues(instructionIndex, batch);
        var elementCount = left.Length / batch.Count;
        var differentiate = OperationCatalog.GetReductionUnchecked(operation).Adjoint!;
        for (var row = 0; row < batch.Count; row++)
        {
            var elements = new Range(row * elementCount, (row + 1) * elementCount);
            differentiate(
                upstream[row], left[elements], right[elements], result[row],
                leftAdjoints.IsEmpty ? [] : leftAdjoints[elements], rightAdjoints.IsEmpty ? [] : rightAdjoints[elements]);
        }
    }

    // A product with 0 or 1 instead of the selection would turn an infinite upstream value into NaN.
    private void AccumulateSelectionAdjoints(in Instruction instruction, BatchRange batch, ReadOnlySpan<double> upstream)
    {
        var condition = GetPrimalValues(instruction.Condition, batch);
        var hasTrueAdjoints = TryGetAdjoints(instruction.LeftOperand, batch.Count, out var trueAdjoints);
        var hasFalseAdjoints = TryGetAdjoints(instruction.RightOperand, batch.Count, out var falseAdjoints);
        for (var i = 0; i < upstream.Length; i++)
        {
            if (IsTrue(condition[i]))
            {
                if (hasTrueAdjoints)
                    trueAdjoints[i] += upstream[i];
            }
            else if (hasFalseAdjoints)
            {
                falseAdjoints[i] += upstream[i];
            }
        }
    }

    /// <remarks>
    /// A passive operand leaves a unary rule nothing to do, so the rule is skipped rather than told about it.
    /// </remarks>
    private void AccumulateUnaryAdjoints(Operation operation, int instructionIndex, in Instruction instruction, BatchRange batch, ReadOnlySpan<double> upstream)
    {
        if (!TryGetAdjoints(instruction.LeftOperand, batch.Count, out var operandAdjoints))
            return;

        OperationCatalog.GetUnaryUnchecked(operation).Adjoint(
            upstream,
            GetPrimalValues(instruction.LeftOperand, batch),
            GetPrimalValues(instructionIndex, batch),
            operandAdjoints,
            AdjointScratchFor(upstream.Length));
    }

    /// <remarks>
    /// Either operand can be passive while the other is active, so activity is passed through rather than resolved
    /// here. Only both being passive makes the whole rule pointless.
    /// </remarks>
    private void AccumulateBinaryAdjoints(Operation operation, int instructionIndex, in Instruction instruction, BatchRange batch, ReadOnlySpan<double> upstream)
    {
        var leftIsActive = TryGetAdjoints(instruction.LeftOperand, batch.Count, out var leftAdjoints);
        var rightIsActive = TryGetAdjoints(instruction.RightOperand, batch.Count, out var rightAdjoints);
        if (!leftIsActive && !rightIsActive)
            return;

        OperationCatalog.GetBinaryUnchecked(operation).Adjoint(
            upstream,
            GetPrimalValues(instruction.LeftOperand, batch),
            GetPrimalValues(instruction.RightOperand, batch),
            GetPrimalValues(instructionIndex, batch),
            leftAdjoints, leftIsActive,
            rightAdjoints, rightIsActive,
            AdjointScratchFor(upstream.Length));
    }

    /// <remarks>
    /// The instruction's own forward value is gathered for every rule, including the rules that differentiate from
    /// their operand instead. It is a slot lookup rather than a computation, and paying it unconditionally keeps the
    /// caller from having to know which derivatives reuse the result.
    /// </remarks>
    private Operand GetPrimalValues(int instructionIndex, BatchRange batch)
    {
        ref readonly var instruction = ref program.Instructions[instructionIndex];
        return instruction.DependsOnInput
            ? Operand.FromSpan(GetVectorPrimal(instructionIndex, batch))
            : Operand.FromScalar(scalarPrimals[instructionIndex]);
    }

    private bool TryGetAdjoints(int instructionIndex, int count, out Span<double> adjoints)
    {
        ref readonly var instruction = ref program.Instructions[instructionIndex];
        adjoints = instruction.DependsOnParameter ? GetAdjoints(instruction, count) : [];
        return instruction.DependsOnParameter;
    }

    private Span<double> GetAdjoints(in Instruction instruction, int count)
    {
        return batchAdjoints.AsSpan(instruction.AdjointSlot * count, count * instruction.ElementCount);
    }

    private ScratchSpans AdjointScratchFor(int count) =>
        adjointScratchSpanCount == 0 ? ScratchSpans.None : new ScratchSpans(scratch.AsSpan(0, adjointScratchSpanCount * count), adjointScratchSpanCount);
}
