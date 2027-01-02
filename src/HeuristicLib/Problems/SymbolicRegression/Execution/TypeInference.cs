using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>What the search knows about the value of a part of an expression.</summary>
/// <param name="Type">The type, or <see langword="null"/> if it is still open.</param>
/// <param name="InstructionCount">
/// The number of instructions that calculate the value. The compiler may need fewer, because it folds constants.
/// </param>
/// <param name="BufferLength">
/// The number of elements for one row that all steps of the calculation use together. <see cref="TypedProgram"/> needs fewer,
/// because values share their place. A value that need not be calculated has none.
/// </param>
internal readonly record struct InferredValue(ExpressionType? Type, long InstructionCount = 1, long BufferLength = 0)
{
    internal long ElementCount => Type is ExpressionType type ? type.Shape.ElementCount : 0;

    /// <summary>Returns the value after the instruction that turns integers into <see cref="DType.Float64"/>.</summary>
    internal InferredValue ConvertToFloat64()
    {
        return new InferredValue(Type!.Value with { DType = DType.Float64 }, InstructionCount + 1, BufferLength + ElementCount);
    }
}

/// <summary>Finds the type of a calculation from what its symbols emit, without compiling it.</summary>
/// <remarks>
/// It asks <see cref="TypeRules"/>, as <see cref="ExpressionCompiler"/> does, but answers instead of throwing. It is
/// stricter, because every part must be able to calculate, also if its value is not used. Only a symbol that emits no
/// complete calculation throws, because this is a mistake of its author. One object must not be used by several threads.
/// </remarks>
/// <param name="variableTypes">The types of the readable columns, or <see langword="null"/> if each is one <see cref="double"/> per row.</param>
internal sealed class TypeInference(ColumnTypes? variableTypes) : IExpressionEmitter
{
    // Twice this number still fits, so adding never overflows.
    private const long MaximumCount = long.MaxValue / 4;

    private readonly List<InferredValue> values = [];
    private Frame? frame;
    private bool hasFailed;

    /// <summary>Returns the type of a column, or <see langword="null"/> if a formula cannot read it.</summary>
    internal ExpressionType? FindVariableType(string name)
    {
        return variableTypes is null ? new ExpressionType() : variableTypes.Find(name);
    }

    /// <summary>Finds the type of a complete expression, unless a part of it cannot calculate.</summary>
    internal bool TryInfer(ExpressionNode root, out InferredValue result)
    {
        if (root.Depth <= ExpressionNode.MaximumRecursionDepth)
            return TryInfer(new Frame(root, call: null), out result);

        // A deeper formula goes upwards from the leaves.
        var nodes = root.ListPreOrder();
        var known = new InferredValue[nodes.Length];
        result = default;
        for (var position = nodes.Length - 1; position >= 0; position--)
        {
            var nodeFrame = new Frame(nodes[position], call: null);
            var child = position + 1;
            for (var i = 0; i < nodeFrame.Children.Length; i++)
            {
                nodeFrame.Children[i] = known[child];
                child += nodes[child].Length;
            }

            if (!TryInfer(nodeFrame, out result))
                return false;

            known[position] = result;
        }

        return true;
    }

    /// <summary>Finds the type of one node from the types of its children.</summary>
    /// <param name="node">The node. Its own children do not matter.</param>
    /// <param name="children">
    /// The children. If the type of one is open, the result is open as well, and the method fails only if no type of this
    /// child would fit to the others.
    /// </param>
    /// <param name="result">The value of the node.</param>
    internal bool TryInfer(ExpressionNode node, ReadOnlySpan<InferredValue> children, out InferredValue result)
    {
        var nodeFrame = new Frame(node, call: null);
        for (var i = 0; i < children.Length; i++)
            nodeFrame.Children[i] = children[i];

        return TryInfer(nodeFrame, out result);
    }

    private bool TryInfer(Frame start, out InferredValue result)
    {
        values.Clear();
        hasFailed = false;
        result = Evaluate(start);
        return !hasFailed;
    }

    private InferredValue Evaluate(Frame evaluated)
    {
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
            throw ExpressionCompiler.CreateDepthException(evaluated.Call?.Node.Symbol);

        var (outer, start) = (frame, values.Count);
        evaluated.FirstValue = start;
        frame = evaluated;

        // The children come first, because every part must be able to calculate. So the formula of a function finds its
        // arguments finished, and they do not need the stack on top of it.
        for (var i = 0; i < evaluated.Children.Length; i++)
            GetChild(evaluated, i);

        evaluated.Node.Symbol.EmitNode(evaluated.Node, this);
        if (values.Count != start + 1)
            throw ExpressionCompiler.CreateValueCountException(evaluated.Node.Symbol, values.Count - start);

        frame = outer;
        var result = values[start];
        values.RemoveAt(start);
        return result;
    }

    public void EmitChild(int childIndex)
    {
        var current = frame!;
        if (childIndex < 0 || childIndex >= current.Children.Length)
            throw ExpressionCompiler.CreateChildIndexException(current.Node.Symbol, childIndex);

        values.Add(GetChild(current, childIndex));
    }

    // A child that is used several times has the same value each time.
    private InferredValue GetChild(Frame parent, int childIndex)
    {
        ref var child = ref parent.Children[childIndex];
        child ??= hasFailed ? default(InferredValue) : Evaluate(new Frame(parent.Node.GetChild(childIndex), parent.Call));
        return child.Value;
    }

    public void EmitVariable(string name)
    {
        if (FindVariableType(name) is ExpressionType type)
            Add(type);
        else
            Fail();
    }

    public void EmitConstant(double value) => Add(new ExpressionType());

    public void EmitConstant(int value) => Add(new ExpressionType(DType.Int32));

    public void EmitConstant(bool value) => Add(new ExpressionType(DType.Boolean));

    void IExpressionEmitter.EmitParameter(double value, DType dType) => Add(new ExpressionType(dType));

    void IExpressionEmitter.EmitSharedParameter(string name, DType dType) => Add(new ExpressionType(dType));

    void IExpressionEmitter.EmitLocalParameter(int slot, DType dType) => Add(new ExpressionType(dType));

    void IExpressionEmitter.EmitArgument(int index) => values.Add(GetChild(frame!.Call!, index));

    void IExpressionEmitter.EmitBody(ExpressionNode body) => values.Add(Evaluate(new Frame(body, frame)));

    public void EmitOperation(Operation operation)
    {
        ref readonly var info = ref OperationCatalog.GetInfo(operation);
        if (info.Arity <= 0 || info.PayloadKind != PayloadKind.None)
            throw ExpressionCompiler.CreateUnsupportedOperationException(operation);

        var operands = TakeOperands(operation, info.Arity, out var isOpen);
        if (hasFailed)
        {
            Fail();
            return;
        }

        var types = GetTypes(operands);
        if (isOpen && !TryCompleteTypes(info.Kind, operands, types))
        {
            Add(type: null, operands);
            return;
        }

        if (TypeRules.Resolve(info, types, out var result, out var firstConverted) != TypeProblem.None)
        {
            Fail();
            return;
        }

        if (isOpen)
        {
            Add(type: null, operands);
            return;
        }

        // The compiler leaves out a conversion that changes nothing.
        if (info.Kind == OperationKind.Conversion && types[0].DType == result.DType)
        {
            values.Add(operands[0]);
            return;
        }

        for (var i = firstConverted; i < operands.Length; i++)
            operands[i] = operands[i].Type!.Value.DType == DType.Float64 ? operands[i] : operands[i].ConvertToFloat64();

        // A reduction reads its operands where they are. Other operations can need a copy of each in the shape of the result.
        var copyLength = info.Kind == OperationKind.Reduction ? 0 : result.Shape.ElementCount;
        Add(result, operands, copyLength, info.ScratchSpanCount * (long)result.Shape.ElementCount);
    }

    public void EmitElement(Index index)
    {
        var array = TakeArray();
        if (array.Type is not ExpressionType type)
            Add(type: null, [array]);
        else if (TypeRules.TryGetElement(type, index, out var result, out _))
            Add(result, [array]);
        else
            Fail();
    }

    public void EmitSegment(Range range)
    {
        var array = TakeArray();
        if (array.Type is not ExpressionType type)
            Add(type: null, [array]);
        else if (TypeRules.TryGetSegment(type, range, out var result, out _))
            Add(result, [array]);
        else
            Fail();
    }

    public void EmitSwitch(ValueArray<string> categories, bool hasOtherwise = false)
    {
        var operands = TakeOperands(Operation.Switch, categories.Count + (hasOtherwise ? 2 : 1), out var isOpen);
        var types = GetTypes(operands);
        if (isOpen)
        {
            // One number fits to every other number.
            var known = operands.Skip(1).Select(operand => operand.Type).FirstOrDefault(type => type is not null);
            types = [.. operands.Select((operand, i) => operand.Type ?? (i == 0 ? new ExpressionType(DType.Category) : known ?? default))];
        }

        var ofColumn = categories;
        if (operands[0].Type is ExpressionType choiceType && variableTypes is not null)
            ofColumn = variableTypes.GetCategories(choiceType);
        else
            hasFailed |= ColumnSchema.FindCategoryProblem("", categories) is not null; // The rules check a list only against a column.
        if (hasFailed || TypeRules.FindSwitchProblem(categories, hasOtherwise, types, ofColumn, out var result) is not null)
        {
            Fail();
            return;
        }

        // The compiler can add a switch with one constant for each category of the column.
        var choice = operands[0];
        operands[0] = choice with { InstructionCount = choice.InstructionCount + ofColumn.Count + 1, BufferLength = choice.BufferLength + 1 };
        Add(isOpen ? null : result, operands, copyLength: 1);
    }

    void IExpressionEmitter.EmitCall(ValueArray<ExternalFunctionVersion> versions)
    {
        var operands = TakeOperands(Operation.CallExternal, frame!.Node.Arity, out var isOpen);
        if (isOpen)
        {
            if (!hasFailed && TypeRules.CanResolveCall(versions, [.. operands.Select(operand => operand.Type)]))
                Add(type: null, operands);
            else
                Fail();
            return;
        }

        if (!TypeRules.TryResolveCall(versions, GetTypes(operands), out var version, out var result))
        {
            Fail();
            return;
        }

        for (var i = 0; i < operands.Length; i++)
        {
            if (version.Inputs[i] != operands[i].Type!.Value.DType)
                operands[i] = operands[i].ConvertToFloat64();
        }

        // Every input can need a copy, at least in its own shape.
        Add(result, operands, result.Shape.ElementCount, scratchLength: operands.Sum(operand => operand.ElementCount));
    }

    private InferredValue TakeArray()
    {
        if (values.Count == frame!.FirstValue)
            throw ExpressionCompiler.CreateMissingArrayException(frame.Node.Symbol);

        return TakeOperands(Operation.Element, operandCount: 1, out _)[0];
    }

    /// <summary>Removes the operands from the last values.</summary>
    private InferredValue[] TakeOperands(Operation operation, int operandCount, out bool isOpen)
    {
        var available = values.Count - frame!.FirstValue;
        if (available < operandCount)
            throw ExpressionCompiler.CreateMissingOperandException(frame.Node.Symbol, operation, operandCount, available);

        var operands = CollectionsMarshal.AsSpan(values)[^operandCount..].ToArray();
        values.RemoveRange(values.Count - operandCount, operandCount);
        isOpen = Array.Exists(operands, operand => operand.Type is null);
        return operands;
    }

    /// <summary>Returns the types of the operands. An open one gets the default type.</summary>
    private static ExpressionType[] GetTypes(InferredValue[] operands) => Array.ConvertAll(operands, operand => operand.Type.GetValueOrDefault());

    /// <summary>
    /// Gives open operands the type that fits best to the others, so that no other type fits if this one does not. Without
    /// any known operand, there is nothing to check.
    /// </summary>
    private static bool TryCompleteTypes(OperationKind kind, InferredValue[] operands, ExpressionType[] types)
    {
        var lastKnown = Array.FindLastIndex(operands, operand => operand.Type is not null);
        if (lastKnown < 0)
            return false;

        // The last known operand is a branch of a selection, unless only the condition is known, which fits to every branch.
        var isSelection = kind == OperationKind.Selection;
        var replacement = isSelection && lastKnown == 0 ? new ExpressionType() : types[lastKnown];
        for (var i = 0; i < operands.Length; i++)
        {
            if (operands[i].Type is null)
                types[i] = isSelection && i == 0 ? new ExpressionType(DType.Boolean) : replacement;
        }

        return true;
    }

    /// <summary>Adds the result of a calculation.</summary>
    /// <param name="type">The type of the result, or <see langword="null"/> if it is open.</param>
    /// <param name="operands">The operands.</param>
    /// <param name="copyLength">The length of the copy that each operand can need.</param>
    /// <param name="scratchLength">The number of further elements that the calculation uses.</param>
    private void Add(ExpressionType? type, ReadOnlySpan<InferredValue> operands, long copyLength = 0, long scratchLength = 0)
    {
        var resultLength = type is ExpressionType known ? known.Shape.ElementCount : 0;
        var (instructionCount, bufferLength) = (1L, resultLength + (operands.Length * copyLength) + scratchLength);
        foreach (var operand in operands)
        {
            instructionCount = Math.Min(instructionCount + operand.InstructionCount, MaximumCount);
            bufferLength = Math.Min(bufferLength + operand.BufferLength, MaximumCount);
        }

        values.Add(new InferredValue(type, instructionCount, bufferLength));
    }

    private void Add(ExpressionType type) => values.Add(new InferredValue(type));

    // The other parts still emit their values, so a mistake of a symbol shows also after a type that does not fit.
    private void Fail()
    {
        hasFailed = true;
        values.Add(default);
    }

    /// <summary>One occurrence while its symbol emits the calculation.</summary>
    /// <param name="node">The occurrence.</param>
    /// <param name="call">The occurrence of a defined function whose formula contains the node, or <see langword="null"/>.</param>
    private sealed class Frame(ExpressionNode node, Frame? call)
    {
        internal ExpressionNode Node => node;

        internal Frame? Call => call;

        /// <summary>The values of the children, as far as they are known already.</summary>
        internal InferredValue?[] Children { get; } = node.Arity == 0 ? [] : new InferredValue?[node.Arity];

        /// <summary>The number of values that belong to other occurrences.</summary>
        internal int FirstValue { get; set; }
    }
}
