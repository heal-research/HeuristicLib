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
        private readonly ExpressionTree expression;
        private readonly List<Instruction> instructions;
        private readonly List<double> constants;
        private readonly List<VariableReference> variableReferences;
        private readonly Dictionary<string, int> variableIndexByName;
        private readonly bool optimize;
        private CompileNode[] compileStack;
        private ExpressionNode? current;
        private FunctionCall? call;
        private int stackCount;

        internal Compilation(ExpressionTree expression, bool optimize)
        {
            this.expression = expression;
            this.optimize = optimize;
            instructions = new List<Instruction>(expression.Length);
            constants = new List<double>(expression.Length);
            variableReferences = new List<VariableReference>(expression.Length);
            variableIndexByName = new Dictionary<string, int>(StringComparer.Ordinal);
            compileStack = new CompileNode[Math.Max(1, expression.Length)];
        }

        internal CompiledExpression Run()
        {
            CompileExpressionNode(expression.Root);
            return BuildProgram();
        }

        public void EmitChild(int childIndex)
        {
            if (current is null)
                throw new InvalidOperationException("Child emission is only available while compiling a symbol.");

            var child = current.GetChild(childIndex);
            CompileExpressionNode(child);
        }

        public void EmitVariable(string name)
        {
            if (!variableIndexByName.TryGetValue(name, out var variableIndex))
            {
                variableIndex = variableReferences.Count;
                variableIndexByName.Add(name, variableIndex);
                variableReferences.Add(new VariableReference(name, variableIndex));
            }

            instructions.Add(Instruction.Variable(variableIndex));
            Push(new CompileNode(CompileNodeKind.Variable, instructions.Count - 1, 1));
        }

        public void EmitConstant(double value)
        {
            var constantIndex = constants.Count;
            constants.Add(value);
            instructions.Add(Instruction.Constant(constantIndex));
            Push(new CompileNode(CompileNodeKind.Constant, instructions.Count - 1, 1, value));
        }

        public void EmitParameter(double value) => EmitConstant(value);

        public void EmitSharedParameter(string name) => EmitConstant(expression.SharedParameters.GetValue(name));

        public void EmitLocalParameter(int slot) => EmitConstant(call!.LocalValues[call.FirstSlot + slot]);

        public void EmitArgument(int index)
        {
            // The argument belongs to the formula that contains the call.
            var argumentCall = call!;
            call = argumentCall.Outer;
            CompileExpressionNode(argumentCall.Node.GetChild(index));
            call = argumentCall;
        }

        public void EmitBody(ExpressionNode body, ValueArray<double> localValues) => CompileBody(body, new FunctionCall(current!, call, localValues, FirstSlot: 0));

        public void EmitNestedBody(ExpressionNode body, int firstSlot) => CompileBody(body, new FunctionCall(current!, call, call!.LocalValues, call.FirstSlot + firstSlot));

        public void EmitOperation(Operation operation)
        {
            var arity = OperationCatalog.GetInfo(operation).Arity;
            if (stackCount < arity)
                throw new InvalidOperationException($"Operation {operation} requires {arity} operands but only {stackCount} are available.");

            if (optimize && (TryOptimizeConstantFold(operation, arity) || TryOptimizeIdentityElimination(operation, arity)))
                return;

            if (arity == 1)
            {
                var child = Pop();
                instructions.Add(Instruction.Unary(operation, child.Length));
                Push(new CompileNode(CompileNodeKind.Complex, instructions.Count - 1, child.Length + 1));
            }
            else if (arity == 2)
            {
                var right = Pop();
                var left = Pop();
                instructions.Add(Instruction.Binary(operation, left.Length, right.Length));
                Push(new CompileNode(CompileNodeKind.Complex, instructions.Count - 1, left.Length + right.Length + 1));
            }
            else
            {
                throw new NotSupportedException($"Operation {operation} has unsupported arity {arity}.");
            }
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

        private void CompileBody(ExpressionNode body, FunctionCall bodyCall)
        {
            call = bodyCall;
            CompileExpressionNode(body);
            call = bodyCall.Outer;
        }

        private CompiledExpression BuildProgram()
        {
            if (stackCount != 1)
                throw new InvalidOperationException($"Compilation must produce exactly one expression but produced {stackCount}.");

            var compactedConstants = new List<double>();
            var compactedVariables = new List<VariableReference>();
            var compactedVariableIndices = new Dictionary<string, int>(StringComparer.Ordinal);
            var compactedInstructions = new Instruction[instructions.Count];

            for (var i = 0; i < instructions.Count; i++)
            {
                var instruction = instructions[i];
                switch (OperationCatalog.GetInfo(instruction.Operation).PayloadKind)
                {
                    case PayloadKind.Constant:
                        var constant = constants[instruction.PayloadIndex];
                        var constantIndex = IndexOfConstant(compactedConstants, constant);
                        if (constantIndex < 0)
                        {
                            constantIndex = compactedConstants.Count;
                            compactedConstants.Add(constant);
                        }

                        compactedInstructions[i] = instruction with { PayloadIndex = constantIndex };
                        break;
                    case PayloadKind.VariableReference:
                        var variableName = variableReferences[instruction.PayloadIndex].Name;
                        if (!compactedVariableIndices.TryGetValue(variableName, out var variableIndex))
                        {
                            variableIndex = compactedVariables.Count;
                            compactedVariableIndices.Add(variableName, variableIndex);
                            compactedVariables.Add(new VariableReference(variableName, variableIndex));
                        }

                        compactedInstructions[i] = instruction with { PayloadIndex = variableIndex };
                        break;
                    default:
                        compactedInstructions[i] = instruction;
                        break;
                }
            }

            return CompiledExpression.FromOwnedArrays(compactedInstructions, compactedConstants.ToArray(), compactedVariables.ToArray());
        }

        // Compares bits, because 0 and -0 are equal as numbers but give different results, for example as a divisor.
        private static int IndexOfConstant(List<double> constants, double constant)
        {
            return MemoryMarshal.Cast<double, long>(CollectionsMarshal.AsSpan(constants)).IndexOf(BitConverter.DoubleToInt64Bits(constant));
        }

        private bool TryOptimizeConstantFold(Operation operation, int arity)
        {
            if (arity == 1)
            {
                var child = Peek();
                if (child.Kind != CompileNodeKind.Constant)
                    return false;

                if (!OperationCatalog.TryGetInfo(operation, out var unaryInfo) || unaryInfo.Arity != 1)
                    return false;

                var value = OperationCatalog.GetUnary(operation).Scalar(child.ConstantValue);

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

            if (!OperationCatalog.TryGetInfo(operation, out var binaryInfo) || binaryInfo.Arity != 2)
                return false;

            var folded = OperationCatalog.GetBinary(operation).Scalar(left.ConstantValue, right.ConstantValue);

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
            if (sourceStart < 0 || length < 0 || sourceStart > instructions.Count - length)
                throw new InvalidOperationException($"Cannot move instruction span [{sourceStart}, {sourceStart + length}) from a program containing {instructions.Count} instructions.");
            if (targetStart < 0 || targetStart > sourceStart)
                throw new InvalidOperationException($"Cannot move an instruction span from {sourceStart} to {targetStart}.");

            for (var i = 0; i < length; i++)
                instructions[targetStart + i] = instructions[sourceStart + i];

            RollBackTo(targetStart + length);
        }

        private void RollBackTo(int count) => instructions.RemoveRange(count, instructions.Count - count);

        private void Push(CompileNode node)
        {
            if (stackCount == compileStack.Length)
                Array.Resize(ref compileStack, compileStack.Length * 2);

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
