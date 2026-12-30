using System.Buffers;
using System.Runtime.InteropServices;
using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.SymbolicRegression;

internal static class ExpressionCompiler
{
    public static CompiledExpression Compile(ExpressionTree expression, bool optimize = true)
    {
        return new Compilation(expression, optimize).Run();
    }

    private sealed class Compilation : ISymbolEmitter
    {
        private const int LinearVariableThreshold = 16;

        private readonly ExpressionTree expression;
        private readonly bool optimize;
        private Instruction[] instructions;
        private int instructionCount;
        private double[] constants;
        private int constantCount;
        private VariableReference[] variableReferences;
        private int variableCount;
        private Dictionary<string, int>? variableIndexByName;
        private CompileNode[] compileStack;
        private int stackCount;
        private ExpressionNode? current;
        private FunctionCall? call;
        private bool rolledBack;
        private bool disposed;

        internal Compilation(ExpressionTree expression, bool optimize)
        {
            this.expression = expression;
            this.optimize = optimize;
            var initialCapacity = Math.Max(4, expression.Length);
            instructions = ArrayPool<Instruction>.Shared.Rent(initialCapacity);
            constants = ArrayPool<double>.Shared.Rent(initialCapacity);
            variableReferences = ArrayPool<VariableReference>.Shared.Rent(Math.Min(initialCapacity, LinearVariableThreshold));
            compileStack = ArrayPool<CompileNode>.Shared.Rent(initialCapacity);
        }

        internal CompiledExpression Run()
        {
            try
            {
                CompileExpressionNode(expression.Root);
                return BuildProgram();
            }
            finally
            {
                disposed = true;
                current = null;

                var instructionsBuffer = instructions;
                var constantsBuffer = constants;
                var variablesBuffer = variableReferences;
                var stackBuffer = compileStack;

                instructions = [];
                constants = [];
                variableReferences = [];
                compileStack = [];

                if (instructionsBuffer.Length != 0)
                    ArrayPool<Instruction>.Shared.Return(instructionsBuffer);
                if (constantsBuffer.Length != 0)
                    ArrayPool<double>.Shared.Return(constantsBuffer);
                if (variablesBuffer.Length != 0)
                {
                    Array.Clear(variablesBuffer, 0, Math.Min(variableCount, variablesBuffer.Length));
                    ArrayPool<VariableReference>.Shared.Return(variablesBuffer);
                }

                if (stackBuffer.Length != 0)
                    ArrayPool<CompileNode>.Shared.Return(stackBuffer);
            }
        }

        public void EmitChild(int childIndex)
        {
            ThrowIfNotEmitting();

            var child = current!.GetChild(childIndex);
            CompileExpressionNode(child);
        }

        public void EmitVariable(string name)
        {
            ThrowIfNotEmitting();

            var variableIndex = FindOrAddVariable(name);
            var index = instructionCount;
            AddInstruction(Instruction.Variable(variableIndex));
            Push(new CompileNode(CompileNodeKind.Variable, index, 1));
        }

        public void EmitConstant(double value)
        {
            ThrowIfNotEmitting();

            var constantIndex = AddConstant(value);
            var index = instructionCount;
            AddInstruction(Instruction.Constant(constantIndex));
            Push(new CompileNode(CompileNodeKind.Constant, index, 1, value));
        }

        public void EmitParameter(double value) => EmitConstant(value);

        public void EmitSharedParameter(string name)
        {
            ThrowIfNotEmitting();

            EmitConstant(expression.SharedParameters.GetValue(name));
        }

        public void EmitLocalParameter(int slot)
        {
            ThrowIfNotEmitting();

            EmitConstant(call!.LocalValues[call.FirstSlot + slot]);
        }

        public void EmitArgument(int index)
        {
            ThrowIfNotEmitting();

            // The argument belongs to the formula that contains the call.
            CompileInCall(call!.Node.GetChild(index), call.Outer);
        }

        public void EmitBody(ExpressionNode body, ValueArray<double> localValues)
        {
            ThrowIfNotEmitting();

            CompileInCall(body, new FunctionCall(current!, call, localValues, FirstSlot: 0));
        }

        public void EmitNestedBody(ExpressionNode body, int firstSlot)
        {
            ThrowIfNotEmitting();

            CompileInCall(body, new FunctionCall(current!, call, call!.LocalValues, call.FirstSlot + firstSlot));
        }

        public void EmitOperation(Operation operation)
        {
            ThrowIfNotEmitting();

            var arity = OperationCatalog.GetInfo(operation).Arity;
            if (stackCount < arity)
                throw new InvalidOperationException($"Operation {operation} requires {arity} operands but only {stackCount} are available.");

            if (optimize && (TryOptimizeConstantFold(operation, arity) || TryOptimizeIdentityElimination(operation, arity)))
                return;

            if (arity == 1)
            {
                var child = Pop();
                var index = instructionCount;
                AddInstruction(Instruction.Unary(operation, child.Length));
                Push(new CompileNode(CompileNodeKind.Complex, index, child.Length + 1));
            }
            else if (arity == 2)
            {
                var right = Pop();
                var left = Pop();
                var index = instructionCount;
                AddInstruction(Instruction.Binary(operation, left.Length, right.Length));
                Push(new CompileNode(CompileNodeKind.Complex, index, left.Length + right.Length + 1));
            }
            else
            {
                throw new NotSupportedException($"Operation {operation} has unsupported arity {arity}.");
            }
        }

        private void ThrowIfNotEmitting()
        {
            if (disposed || current is null)
                throw new InvalidOperationException("Expression emission is only available while compiling a symbol.");
        }

        private void CompileExpressionNode(ExpressionNode node)
        {
            var previous = current;
            current = node;
            try
            {
                node.Symbol.EmitNode(node, this);
            }
            finally
            {
                current = previous;
            }
        }

        private void CompileInCall(ExpressionNode node, FunctionCall? nodeCall)
        {
            var previous = call;
            call = nodeCall;
            try
            {
                CompileExpressionNode(node);
            }
            finally
            {
                call = previous;
            }
        }

        private CompiledExpression BuildProgram()
        {
            if (stackCount != 1)
                throw new InvalidOperationException($"Compilation must produce exactly one expression but produced {stackCount}.");

            var compactedInstructions = new Instruction[instructionCount];
            var rentedCompactedConstants = constantCount == 0 || StackAllocation.Fits<double>(constantCount)
                ? null
                : ArrayPool<double>.Shared.Rent(constantCount);
            VariableReference[]? rentedCompactedVars = null;
            try
            {
                Span<double> compactedConstants = rentedCompactedConstants is not null
                    ? rentedCompactedConstants.AsSpan(0, constantCount)
                    : stackalloc double[constantCount];
                var compactedConstantCount = 0;
                var compactVariables = rolledBack && variableCount > 0;
                rentedCompactedVars = compactVariables ? ArrayPool<VariableReference>.Shared.Rent(variableCount) : null;
                var compactedVarCount = 0;
                Dictionary<string, int>? compactedVarDict = null;

                for (var i = 0; i < instructionCount; i++)
                {
                    var instruction = instructions[i];
                    if (instruction.Operation == Operation.Constant)
                    {
                        var constant = constants[instruction.PayloadIndex];
                        var constantIndex = IndexOfConstant(compactedConstants[..compactedConstantCount], constant);
                        if (constantIndex < 0)
                        {
                            constantIndex = compactedConstantCount++;
                            compactedConstants[constantIndex] = constant;
                        }

                        compactedInstructions[i] = instruction with { PayloadIndex = constantIndex };
                    }
                    else if (compactVariables && instruction.Operation == Operation.Variable)
                    {
                        var variableName = variableReferences[instruction.PayloadIndex].Name;
                        var variableIndex = FindOrAddCompactedVariable(
                            variableName, rentedCompactedVars!, ref compactedVarCount, ref compactedVarDict);
                        compactedInstructions[i] = instruction with { PayloadIndex = variableIndex };
                    }
                    else
                    {
                        compactedInstructions[i] = instruction;
                    }
                }

                VariableReference[] finalVariables;
                if (compactVariables)
                {
                    finalVariables = compactedVarCount == 0
                        ? []
                        : rentedCompactedVars!.AsSpan(0, compactedVarCount).ToArray();
                }
                else
                {
                    finalVariables = variableCount == 0
                        ? []
                        : variableReferences.AsSpan(0, variableCount).ToArray();
                }

                var finalConstants = compactedConstantCount == 0
                    ? []
                    : compactedConstants[..compactedConstantCount].ToArray();

                return CompiledExpression.FromOwnedArrays(compactedInstructions, finalConstants, finalVariables);
            }
            finally
            {
                if (rentedCompactedConstants is not null)
                    ArrayPool<double>.Shared.Return(rentedCompactedConstants);
                if (rentedCompactedVars is not null)
                    ArrayPool<VariableReference>.Shared.Return(rentedCompactedVars, clearArray: true);
            }
        }

        private static int FindOrAddCompactedVariable(
            string name,
            VariableReference[] compactedVars,
            ref int compactedVarCount,
            ref Dictionary<string, int>? compactedVarDict)
        {
            if (compactedVarDict is not null)
            {
                if (compactedVarDict.TryGetValue(name, out var existing))
                    return existing;

                var added = compactedVarCount++;
                compactedVars[added] = new VariableReference(name, added);
                compactedVarDict.Add(name, added);
                return added;
            }

            for (var i = 0; i < compactedVarCount; i++)
            {
                if (string.Equals(compactedVars[i].Name, name, StringComparison.Ordinal))
                    return i;
            }

            var index = compactedVarCount++;
            compactedVars[index] = new VariableReference(name, index);
            if (compactedVarCount == LinearVariableThreshold)
            {
                compactedVarDict = new Dictionary<string, int>(LinearVariableThreshold * 2, StringComparer.Ordinal);
                for (var i = 0; i < compactedVarCount; i++)
                    compactedVarDict.Add(compactedVars[i].Name, i);
            }

            return index;
        }

        // Compares bits, because 0 and -0 are equal as numbers but give different results, for example as a divisor.
        private static int IndexOfConstant(ReadOnlySpan<double> values, double constant)
        {
            return MemoryMarshal.Cast<double, long>(values).IndexOf(BitConverter.DoubleToInt64Bits(constant));
        }

        private bool TryOptimizeConstantFold(Operation operation, int arity)
        {
            if (arity == 1)
            {
                var child = Peek();
                if (child.Kind != CompileNodeKind.Constant)
                    return false;

                var value = OperationCatalog.GetUnaryUnchecked(operation).Scalar(child.ConstantValue);

                RollBackTo(child.RootIndex);
                Pop();
                EmitConstant(value);
                return true;
            }

            if (arity != 2)
                return false;

            var right = Peek();
            var left = compileStack[stackCount - 2];
            if (left.Kind != CompileNodeKind.Constant || right.Kind != CompileNodeKind.Constant)
                return false;

            var folded = OperationCatalog.GetBinaryUnchecked(operation).Scalar(left.ConstantValue, right.ConstantValue);

            RollBackTo(left.RootIndex);
            Pop();
            Pop();
            EmitConstant(folded);
            return true;
        }

        private bool TryOptimizeIdentityElimination(Operation operation, int arity)
        {
            if (arity != 2 || stackCount < 2)
                return false;

            var right = Peek();
            var left = compileStack[stackCount - 2];
            if (IsRightIdentity(operation, right))
            {
                RollBackTo(right.RootIndex);
                Pop();
                return true;
            }

            if (!IsLeftIdentity(operation, left))
                return false;

            var rightStartIndex = right.RootIndex - right.Length + 1;
            MoveInstructionSpan(rightStartIndex, right.Length, left.RootIndex);
            Pop();
            Pop();
            Push(right with { RootIndex = left.RootIndex + right.Length - 1 });
            return true;
        }

#pragma warning disable S1244 // only the exact constant is an identity
        private static bool IsRightIdentity(Operation operation, CompileNode node) =>
            node.Kind == CompileNodeKind.Constant
            && ((operation is Operation.Add or Operation.Subtract && node.ConstantValue == 0.0)
                || (operation is Operation.Multiply or Operation.Divide && node.ConstantValue == 1.0));

        private static bool IsLeftIdentity(Operation operation, CompileNode node) =>
            node.Kind == CompileNodeKind.Constant
            && ((operation == Operation.Add && node.ConstantValue == 0.0)
                || (operation == Operation.Multiply && node.ConstantValue == 1.0));
#pragma warning restore S1244

        private void MoveInstructionSpan(int sourceStart, int length, int targetStart)
        {
            if (sourceStart < 0 || length < 0 || sourceStart > instructionCount - length)
            {
                throw new InvalidOperationException(
                    $"Cannot move instruction span [{sourceStart}, {sourceStart + length}) "
                    + $"from a program containing {instructionCount} instructions.");
            }
            if (targetStart < 0 || targetStart > sourceStart)
                throw new InvalidOperationException($"Cannot move an instruction span from {sourceStart} to {targetStart}.");

            instructions.AsSpan(sourceStart, length).CopyTo(instructions.AsSpan(targetStart, length));
            RollBackTo(targetStart + length);
        }

        private void RollBackTo(int count)
        {
            instructionCount = count;
            rolledBack = true;
        }

        private int FindOrAddVariable(string name)
        {
            if (variableIndexByName is not null)
            {
                if (variableIndexByName.TryGetValue(name, out var existing))
                    return existing;

                var added = AddVariableReference(name);
                variableIndexByName.Add(name, added);
                return added;
            }

            for (var i = 0; i < variableCount; i++)
            {
                if (string.Equals(variableReferences[i].Name, name, StringComparison.Ordinal))
                    return i;
            }

            var index = AddVariableReference(name);
            if (variableCount == LinearVariableThreshold)
            {
                variableIndexByName = new Dictionary<string, int>(LinearVariableThreshold * 2, StringComparer.Ordinal);
                for (var i = 0; i < variableCount; i++)
                    variableIndexByName.Add(variableReferences[i].Name, i);
            }

            return index;
        }

        private int AddVariableReference(string name)
        {
            if (variableCount == variableReferences.Length)
            {
                var next = ArrayPool<VariableReference>.Shared.Rent(variableReferences.Length * 2);
                variableReferences.AsSpan(0, variableCount).CopyTo(next);
                ArrayPool<VariableReference>.Shared.Return(variableReferences, clearArray: true);
                variableReferences = next;
            }

            var index = variableCount++;
            variableReferences[index] = new VariableReference(name, index);
            return index;
        }

        private void AddInstruction(Instruction instruction)
        {
            if (instructionCount == instructions.Length)
            {
                var next = ArrayPool<Instruction>.Shared.Rent(instructions.Length * 2);
                instructions.AsSpan(0, instructionCount).CopyTo(next);
                ArrayPool<Instruction>.Shared.Return(instructions);
                instructions = next;
            }

            instructions[instructionCount++] = instruction;
        }

        private int AddConstant(double value)
        {
            if (constantCount == constants.Length)
            {
                var next = ArrayPool<double>.Shared.Rent(constants.Length * 2);
                constants.AsSpan(0, constantCount).CopyTo(next);
                ArrayPool<double>.Shared.Return(constants);
                constants = next;
            }

            var index = constantCount++;
            constants[index] = value;
            return index;
        }

        private void Push(CompileNode node)
        {
            if (stackCount == compileStack.Length)
            {
                var next = ArrayPool<CompileNode>.Shared.Rent(compileStack.Length * 2);
                compileStack.AsSpan(0, stackCount).CopyTo(next);
                ArrayPool<CompileNode>.Shared.Return(compileStack);
                compileStack = next;
            }

            compileStack[stackCount++] = node;
        }

        private CompileNode Pop() => compileStack[--stackCount];
        private CompileNode Peek() => compileStack[stackCount - 1];

        /// <param name="Node">The occurrence whose formula is compiled.</param>
        /// <param name="Outer">The call whose formula contains the occurrence, or <see langword="null"/> in the expression itself.</param>
        /// <param name="LocalValues">The parameter values of the outermost call.</param>
        /// <param name="FirstSlot">The position of the first value of this call.</param>
        private sealed record FunctionCall(ExpressionNode Node, FunctionCall? Outer, ValueArray<double> LocalValues, int FirstSlot);

        private readonly record struct CompileNode(CompileNodeKind Kind, int RootIndex, int Length, double ConstantValue = 0.0);

        private enum CompileNodeKind
        {
            Constant,
            Variable,
            Complex
        }
    }
}
