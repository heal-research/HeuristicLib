namespace HEAL.HeuristicLib.Numerics.AutomaticDifferentiation;

/// <param name="capacity">The expected number of instructions.</param>
internal sealed class Builder(int capacity = 0)
{
    private const int NoIndex = -1;

    private readonly List<Instruction> instructions = new(capacity);
    private readonly List<double> constants = [];
    private readonly List<Expansion> expansions = [];
    private readonly List<ExternalCall> calls = [];
    private readonly List<int> parameterInstructionIndices = [];
    private int inputCount;
    private int vectorPrimalSlotCount;
    private int adjointSlotCount;
    private bool isBuilt;

    /// <summary>Adds a column.</summary>
    /// <param name="elementCount">The number of elements in each row.</param>
    internal Value Input(int elementCount = 1)
    {
        EnsureMutable();
        return Append(Operation.Variable, payloadIndex: inputCount++, elementCount: elementCount);
    }

    internal Value Parameter()
    {
        EnsureMutable();
        parameterInstructionIndices.Add(instructions.Count);
        return Append(Operation.Parameter, payloadIndex: parameterInstructionIndices.Count - 1, dependsOnParameter: true);
    }

    internal Value Constant(double value)
    {
        EnsureMutable();
        constants.Add(value);
        return Append(Operation.Constant, payloadIndex: constants.Count - 1);
    }

    internal Value Add(Value left, Value right) => Binary(Operation.Add, left, right);
    internal Value Subtract(Value left, Value right) => Binary(Operation.Subtract, left, right);
    internal Value Multiply(Value left, Value right) => Binary(Operation.Multiply, left, right);
    internal Value Divide(Value left, Value right) => Binary(Operation.Divide, left, right);
    internal Value Negate(Value value) => Unary(Operation.Negate, value);
    internal Value Exp(Value value) => Unary(Operation.Exp, value);
    internal Value Log(Value value) => Unary(Operation.Log, value);
    internal Value Sqrt(Value value) => Unary(Operation.Sqrt, value);
    internal Value Abs(Value value) => Unary(Operation.Abs, value);
    internal Value Square(Value value) => Unary(Operation.Square, value);
    internal Value Cube(Value value) => Unary(Operation.Cube, value);
    internal Value CubeRoot(Value value) => Unary(Operation.CubeRoot, value);
    internal Value Power(Value left, Value right) => Binary(Operation.Power, left, right);
    internal Value Root(Value left, Value right) => Binary(Operation.Root, left, right);
    internal Value AnalyticQuotient(Value left, Value right) => Binary(Operation.AnalyticQuotient, left, right);
    internal Value Sin(Value value) => Unary(Operation.Sin, value);
    internal Value Cos(Value value) => Unary(Operation.Cos, value);
    internal Value Tan(Value value) => Unary(Operation.Tan, value);
    internal Value Tanh(Value value) => Unary(Operation.Tanh, value);

    /// <summary>Returns the program that calculates <paramref name="root"/>.</summary>
    /// <exception cref="InvalidOperationException">A value is not needed to calculate the root.</exception>
    internal Program Build(Value root)
    {
        EnsureMutable();
        ThrowIfAnyIsUnused(GetInstructionIndex(root, nameof(root)));
        isBuilt = true;
        return new Program(
            [.. instructions], [.. constants], [.. expansions], [.. calls], [.. parameterInstructionIndices], inputCount,
            vectorPrimalSlotCount, adjointSlotCount);
    }

    /// <remarks>Operands with several elements must have equally many. Use <see cref="Expand"/> before.</remarks>
    internal Value Unary(Operation operation, Value value)
    {
        EnsureMutable();
        var operand = GetInstructionIndex(value, nameof(value));
        return Append(operation, leftOperand: operand, elementCount: GetElementCount(operation, instructions[operand].ElementCount));
    }

    /// <inheritdoc cref="Unary"/>
    internal Value Binary(Operation operation, Value left, Value right)
    {
        EnsureMutable();
        var leftOperand = GetInstructionIndex(left, nameof(left));
        var rightOperand = GetInstructionIndex(right, nameof(right));
        return Append(operation, leftOperand, rightOperand, elementCount: GetElementCount(operation, CombineElementCounts(leftOperand, rightOperand)));
    }

    /// <summary>Selects elements. Every condition other than 0 is true, and its derivative is never propagated.</summary>
    /// <inheritdoc cref="Unary"/>
    internal Value Where(Value condition, Value whenTrue, Value whenFalse)
    {
        EnsureMutable();
        ReadOnlySpan<int> operands = [GetInstructionIndex(condition, nameof(condition)), GetInstructionIndex(whenTrue, nameof(whenTrue)), GetInstructionIndex(whenFalse, nameof(whenFalse))];
        return Append(Operation.Where, operands[1], operands[2], elementCount: CombineElementCounts(operands), condition: operands[0]);
    }

    /// <summary>Repeats the elements of each row until they fill a larger shape.</summary>
    /// <param name="value">The value.</param>
    /// <param name="source">Its shape in one row.</param>
    /// <param name="target">The larger shape.</param>
    /// <param name="isPerRow">Whether the result must be stored for each row, even if the value is the same in all of them.</param>
    internal Value Expand(Value value, ArrayShape source, ArrayShape target, bool isPerRow = false)
    {
        EnsureMutable();
        expansions.Add(new Expansion(source, target));
        return Append(
            operation: null, GetInstructionIndex(value, nameof(value)), payloadIndex: expansions.Count - 1,
            elementCount: target.ElementCount, isPerRow: isPerRow);
    }

    /// <summary>Takes some neighboring elements of each row.</summary>
    /// <param name="value">A value that depends on an input.</param>
    /// <param name="firstElement">The first taken element of each row.</param>
    /// <param name="elementCount">The number of taken elements.</param>
    internal Value Take(Value value, int firstElement, int elementCount)
    {
        EnsureMutable();
        return Append(Operation.Segment, GetInstructionIndex(value, nameof(value)), payloadIndex: firstElement, elementCount: elementCount);
    }

    /// <summary>Calls a method of the user. The result has one value for each row, even if no input depends on the row.</summary>
    /// <param name="compute">Calculates the result, as in <see cref="ExternalCall.Compute"/>.</param>
    /// <param name="backward">Calculates the derivatives, as in <see cref="ExternalCall.Backward"/>.</param>
    /// <param name="inputs">The inputs. A value with a single element may stand for a larger shape.</param>
    /// <param name="shape">The shape of the result in one row.</param>
    internal Value Call(
        RowCalculation compute, RowCalculation backward, IEnumerable<(Value Value, DType DType, ArrayShape Shape)> inputs, ArrayShape shape)
    {
        EnsureMutable();
        var callInputs = inputs.Select(input =>
            new ExternalInput(GetInstructionIndex(input.Value, nameof(inputs)), input.DType, input.Shape));
        var call = new ExternalCall(compute, backward, [.. callInputs], shape);
        calls.Add(call);
        return Append(
            Operation.CallExternal, payloadIndex: calls.Count - 1, elementCount: shape.ElementCount, isPerRow: true,
            dependsOnParameter: call.Inputs.Any(input => instructions[input.Instruction].DependsOnParameter));
    }

    // A single element is repeated as often as the other operands need it, which is not at all beside an array without elements.
    private int CombineElementCounts(params ReadOnlySpan<int> operands)
    {
        var elementCount = 1;
        foreach (var operand in operands)
        {
            if (instructions[operand].ElementCount != 1)
                elementCount = instructions[operand].ElementCount;
        }

        return elementCount;
    }

    private static int GetElementCount(Operation operation, int operandElementCount)
    {
        return OperationCatalog.GetInfo(operation).Kind == OperationKind.Reduction ? 1 : operandElementCount;
    }

    private Value Append(
        Operation? operation, int leftOperand = NoIndex, int rightOperand = NoIndex, int payloadIndex = NoIndex,
        int elementCount = 1, int condition = NoIndex, bool isPerRow = false, bool dependsOnParameter = false)
    {
        // A column stays where it is and needs no place of its own.
        var vectorPrimalSlot = NoIndex;
        if (isPerRow || DependsOnInput(leftOperand) || DependsOnInput(rightOperand) || DependsOnInput(condition))
        {
            vectorPrimalSlot = vectorPrimalSlotCount;
            vectorPrimalSlotCount = checked(vectorPrimalSlotCount + elementCount);
        }

        var adjointSlot = NoIndex;
        if (dependsOnParameter || DependsOnParameter(leftOperand) || DependsOnParameter(rightOperand))
        {
            adjointSlot = adjointSlotCount;
            adjointSlotCount = checked(adjointSlotCount + elementCount);
        }

        instructions.Add(new Instruction(
            operation, leftOperand, rightOperand, payloadIndex, vectorPrimalSlot, adjointSlot, elementCount, condition));
        return new Value(this, instructions.Count - 1);
    }

    private bool DependsOnInput(int operand) => operand != NoIndex && instructions[operand].DependsOnInput;

    private bool DependsOnParameter(int operand) => operand != NoIndex && instructions[operand].DependsOnParameter;

    private int GetInstructionIndex(Value value, string parameterName)
    {
        if (!ReferenceEquals(value.Owner, this))
            throw new ArgumentException("The value belongs to a different automatic-differentiation builder.", parameterName);

        if (value.InstructionIndex < 0 || value.InstructionIndex >= instructions.Count)
            throw new ArgumentException("The value is not a valid instruction handle.", parameterName);

        return value.InstructionIndex;
    }

    private void ThrowIfAnyIsUnused(int rootInstructionIndex)
    {
        var isUsed = new bool[instructions.Count];
        isUsed[rootInstructionIndex] = true;

        // Every operand stands before the operation that uses it.
        for (var instructionIndex = isUsed.Length - 1; instructionIndex >= 0; instructionIndex--)
        {
            var instruction = instructions[instructionIndex];
            if (!isUsed[instructionIndex])
            {
                var name = instruction.Operation switch
                {
                    Operation.Variable => $"Input {instruction.PayloadIndex}",
                    Operation.Parameter => $"Parameter {instruction.PayloadIndex}",
                    _ => $"Instruction {instructionIndex}"
                };
                throw new InvalidOperationException($"{name} is not reachable from the program root.");
            }

            ReadOnlySpan<int> operands = [instruction.LeftOperand, instruction.RightOperand, instruction.Condition];
            foreach (var operand in operands)
            {
                if (operand != NoIndex)
                    isUsed[operand] = true;
            }

            if (instruction.Operation != Operation.CallExternal)
                continue;

            foreach (var input in calls[instruction.PayloadIndex].Inputs)
                isUsed[input.Instruction] = true;
        }
    }

    private void EnsureMutable()
    {
        if (isBuilt)
            throw new InvalidOperationException("The automatic-differentiation builder has already been built.");
    }
}
