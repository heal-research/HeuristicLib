using System.Buffers;
using System.Globalization;
using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.SymbolicRegression;

public sealed class CompiledExpression : IEquatable<CompiledExpression>
{
    private readonly Instruction[] instructions;
    private readonly double[] constants;
    private readonly VariableReference[] variableReferences;
    private int cachedHashCode;
    private bool hasCachedHashCode;

    private CompiledExpression(Instruction[] instructions, double[] constants, VariableReference[] variableReferences, bool takeOwnership)
    {
        this.instructions = takeOwnership ? instructions : instructions.ToArray();
        this.constants = takeOwnership ? constants : constants.ToArray();
        this.variableReferences = takeOwnership ? variableReferences : variableReferences.ToArray();

        (Depth, MaximumStackDepth, MaximumWorkspaceSlots, UnsupportedInterpreterOperation, UnsupportedInterpreterArity) =
            ValidateAndAnalyze(this.instructions, this.constants, this.variableReferences);
    }

    internal int InstructionCount => instructions.Length;
    internal int ConstantCount => constants.Length;
    internal int VariableReferenceCount => variableReferences.Length;
    internal int MaximumStackDepth { get; }
    internal int MaximumWorkspaceSlots { get; }
    internal Operation UnsupportedInterpreterOperation { get; }
    internal int UnsupportedInterpreterArity { get; }

    public int Length => instructions.Length;
    public int Depth { get; }

    /// <summary>
    /// The columns that the calculation reads, in the order of their first use. Each needs one <see cref="double"/> per row.
    /// </summary>
    /// <remarks>Every access creates the schema anew.</remarks>
    public DataSchema RequiredInputs => new([.. variableReferences.Select(variable => new ColumnSchema(variable.Name))]);

    public CompiledSubExpression Root => CreateSubExpression(instructions.Length - 1);

    public IEnumerable<CompiledSubExpression> TraversePreOrder() => Root.TraversePreOrder();
    public IEnumerable<CompiledSubExpression> TraversePostOrder() => Root.TraversePostOrder();
    public IEnumerable<CompiledSubExpression> TraverseBreadthFirst() => Root.TraverseBreadthFirst();

    internal static CompiledExpression Create(IEnumerable<Instruction> instructions, IEnumerable<double> constants, IEnumerable<VariableReference> variableReferences)
    {
        return new CompiledExpression(instructions.ToArray(), constants.ToArray(), variableReferences.ToArray(), takeOwnership: true);
    }

    internal static CompiledExpression FromOwnedArrays(Instruction[] instructions, double[] constants, VariableReference[] variableReferences)
    {
        return new CompiledExpression(instructions, constants, variableReferences, takeOwnership: true);
    }

    internal void ThrowIfUnsupportedForInterpreter()
    {
        if (UnsupportedInterpreterOperation == Operation.Invalid)
            return;

        if (UnsupportedInterpreterArity == 0)
            throw new NotSupportedException($"Operation {UnsupportedInterpreterOperation} cannot appear in an expression program.");

        throw new NotSupportedException(
            $"Operation {UnsupportedInterpreterOperation} has unsupported arity {UnsupportedInterpreterArity}.");
    }

    internal CompiledSubExpression CreateSubExpression(int rootInstructionIndex)
    {
        if (rootInstructionIndex < 0 || rootInstructionIndex >= instructions.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(rootInstructionIndex));
        }

        return new CompiledSubExpression(this, rootInstructionIndex);
    }

    internal Instruction GetInstruction(int instructionIndex) => instructions[instructionIndex];

    internal double GetConstant(int constantIndex) => constants[constantIndex];

    internal VariableReference GetVariableReference(int variableIndex) => variableReferences[variableIndex];

    internal ReadOnlySpan<Instruction> InstructionsInPostOrder => instructions;

    public string ToInfixString()
    {
        var stack = new Stack<string>();
        foreach (var instruction in instructions)
        {
            ref readonly var info = ref OperationCatalog.GetInfo(instruction.Operation);
            switch (info)
            {
                case { PayloadKind: PayloadKind.VariableReference }:
                    stack.Push(variableReferences[instruction.PayloadIndex].Name);
                    break;
                case { PayloadKind: PayloadKind.Constant }:
                    stack.Push(constants[instruction.PayloadIndex].ToString("G", CultureInfo.InvariantCulture));
                    break;
                case { Arity: 1 }:
                    stack.Push($"{info.Name}({stack.Pop()})");
                    break;
                case { Arity: 2 }:
                    // The operands come off the stack in reverse.
                    var right = stack.Pop();
                    var left = stack.Pop();
                    stack.Push(info.Notation == OperationNotation.Infix
                        ? $"({left} {info.Name} {right})"
                        : $"{info.Name}({left}, {right})");
                    break;
                default:
                    throw new NotSupportedException($"Operation {info.Operation} has unsupported arity {info.Arity}.");
            }
        }

        return stack.Single();
    }

    public override string ToString() => ToInfixString();

    public bool Equals(CompiledExpression? other)
    {
        if (other is null)
            return false;
        if (ReferenceEquals(this, other))
            return true;

        return instructions.AsSpan().SequenceEqual(other.instructions)
               && constants.AsSpan().SequenceEqual(other.constants)
               && variableReferences.AsSpan().SequenceEqual(other.variableReferences);
    }

    public override bool Equals(object? obj) => obj is CompiledExpression other && Equals(other);

#pragma warning disable S2328 // lazily cached hash computed deterministically from immutable arrays
    public override int GetHashCode()
    {
        if (Volatile.Read(ref hasCachedHashCode))
            return cachedHashCode;

        var hash = CalculateHashCode();
        cachedHashCode = hash;
        Volatile.Write(ref hasCachedHashCode, true);
        return hash;
    }
#pragma warning restore S2328

    public static bool operator ==(CompiledExpression? left, CompiledExpression? right) => Equals(left, right);

    public static bool operator !=(CompiledExpression? left, CompiledExpression? right) => !Equals(left, right);

    private static (int Depth, int MaxStackDepth, int MaxWorkspaceSlots, Operation UnsupportedOp, int UnsupportedArity) ValidateAndAnalyze(
        Instruction[] instructions,
        double[] constants,
        VariableReference[] variableReferences)
    {
        if (instructions.Length == 0)
            throw new ArgumentException("Expression must contain at least one instruction.", nameof(instructions));

        ValidateVariableReferences(variableReferences);

        var rented = StackAllocation.Fits<SubtreeState>(instructions.Length)
            ? null
            : ArrayPool<SubtreeState>.Shared.Rent(instructions.Length);
        try
        {
            Span<SubtreeState> stack = rented is not null
                ? rented.AsSpan(0, instructions.Length)
                : stackalloc SubtreeState[instructions.Length];
            var stackCount = 0;
            var maxStackDepth = 0;
            var maxWorkspaceSlots = 0;
            var unsupportedOp = Operation.Invalid;
            var unsupportedArity = 0;

            for (var i = 0; i < instructions.Length; i++)
            {
                var instruction = instructions[i];
                var info = ValidateInstructionShape(instruction, constants, variableReferences);

                if (stackCount < instruction.Arity)
                {
                    throw new ArgumentException(
                        $"Instruction {i} requires {instruction.Arity} operands but only {stackCount} are available.",
                        nameof(instructions));
                }

                var subtreeLength = 1;
                var depth = 1;
                bool resultIsVector;
                if (info.IsTerminal)
                {
                    if (info.PayloadKind == PayloadKind.VariableReference)
                    {
                        resultIsVector = true;
                    }
                    else if (info.PayloadKind == PayloadKind.Constant)
                    {
                        resultIsVector = false;
                    }
                    else
                    {
                        resultIsVector = false;
                        if (unsupportedOp == Operation.Invalid)
                        {
                            unsupportedOp = instruction.Operation;
                            unsupportedArity = 0;
                        }
                    }
                }
                else
                {
                    resultIsVector = false;
                    for (var j = 0; j < instruction.Arity; j++)
                    {
                        var child = stack[--stackCount];
                        subtreeLength += child.Length;
                        depth = Math.Max(depth, child.Depth + 1);
                        resultIsVector |= child.IsVector;
                    }

                    if (resultIsVector)
                        maxWorkspaceSlots = Math.Max(maxWorkspaceSlots, stackCount + 1 + info.ScratchSpanCount);

                    if (info.Arity is not (1 or 2) && unsupportedOp == Operation.Invalid)
                    {
                        unsupportedOp = instruction.Operation;
                        unsupportedArity = info.Arity;
                    }
                }

                if (instruction.SubtreeLength != subtreeLength)
                {
                    throw new ArgumentException(
                        $"Instruction {i} declares subtree length {instruction.SubtreeLength} but calculated length is {subtreeLength}.",
                        nameof(instructions));
                }

                stack[stackCount++] = new SubtreeState(subtreeLength, depth, resultIsVector);
                if (stackCount > maxStackDepth)
                    maxStackDepth = stackCount;
            }

            if (stackCount != 1)
                throw new ArgumentException("Expression instructions must contain exactly one root expression.", nameof(instructions));

            return (stack[0].Depth, maxStackDepth, maxWorkspaceSlots, unsupportedOp, unsupportedArity);
        }
        finally
        {
            if (rented is not null)
                ArrayPool<SubtreeState>.Shared.Return(rented);
        }
    }

    private static void ValidateVariableReferences(VariableReference[] variableReferences)
    {
        for (var i = 0; i < variableReferences.Length; i++)
        {
            if (variableReferences[i].Index != i)
            {
                throw new ArgumentException($"Variable reference '{variableReferences[i].Name}' declares index {variableReferences[i].Index} but is stored at index {i}.", nameof(variableReferences));
            }
        }
    }

    private static NumericOperationInfo ValidateInstructionShape(
        Instruction instruction, double[] constants, VariableReference[] variableReferences)
    {
        if (instruction.Operation == Operation.Invalid)
            throw new ArgumentException("An invalid operation is not allowed.");

        if (!OperationCatalog.TryGetInfo(instruction.Operation, out var info) || info.Arity != instruction.Arity)
            throw new ArgumentException($"Unsupported symbol operation {instruction.Operation} with arity {instruction.Arity}.");

        if (instruction.SubtreeLength <= 0)
            throw new ArgumentException("SubtreeLength must be positive.");

        switch (info.PayloadKind)
        {
            case PayloadKind.VariableReference:
                ValidatePayloadIndex(instruction.PayloadIndex, variableReferences.Length, "variable reference");
                break;
            case PayloadKind.Constant:
                ValidatePayloadIndex(instruction.PayloadIndex, constants.Length, "constant");
                break;
            case PayloadKind.None:
                if (instruction.PayloadIndex != -1)
                    throw new ArgumentException($"Operation {instruction.Operation} must not have a payload index.");
                break;
        }

        return info;
    }

    private static void ValidatePayloadIndex(int payloadIndex, int payloadCount, string payloadName)
    {
        if (payloadIndex < 0 || payloadIndex >= payloadCount)
            throw new ArgumentException($"Payload index {payloadIndex} is out of range for {payloadName} table of length {payloadCount}.");
    }

    private int CalculateHashCode()
    {
        var hash = new HashCode();
        foreach (var instruction in instructions)
        {
            hash.Add(instruction);
        }

        foreach (var constant in constants)
        {
            hash.Add(constant);
        }

        foreach (var variableReference in variableReferences)
        {
            hash.Add(variableReference);
        }

        return hash.ToHashCode();
    }

    private readonly record struct SubtreeState(int Length, int Depth, bool IsVector);
}
