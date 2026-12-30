using System.Diagnostics.CodeAnalysis;
using HEAL.HeuristicLib.Numerics;
using AD = HEAL.HeuristicLib.Numerics.AutomaticDifferentiation;

namespace HEAL.HeuristicLib.SymbolicRegression;

internal static class DifferentiableExpressionCompiler
{
    internal static bool TryCompile(ExpressionTree expression, [NotNullWhen(true)] out DifferentiableExpression? differentiableExpression) =>
        TryCompile(expression, out differentiableExpression, out _);

    internal static bool TryCompile(ExpressionTree expression, [NotNullWhen(true)] out DifferentiableExpression? differentiableExpression, [NotNullWhen(false)] out ExpressionCompilationFailure? failure)
    {
        return new Compilation(expression).TryRun(out differentiableExpression, out failure);
    }

    private sealed class Compilation : ISymbolEmitter
    {
        private readonly ExpressionTree expression;
        private readonly ParameterList parameterList;
        private readonly AD.Builder builder = new();
        private readonly List<AD.Value> valueStack = [];
        private readonly Dictionary<string, AD.Value> inputsByName = new(StringComparer.Ordinal);
        private readonly List<string> variableNames = [];
        private readonly List<ExpressionParameter<double>> parameters = [];
        private readonly AD.Value?[] parameterValues;
        private EmissionFrame? currentFrame;
        private ExpressionCompilationFailure? failure;
        private AD.Value? failurePlaceholder;

        internal Compilation(ExpressionTree expression)
        {
            this.expression = expression;
            parameterList = new ParameterList(expression);
            parameterValues = new AD.Value?[parameterList.Entries.Count];
        }

        internal bool TryRun([NotNullWhen(true)] out DifferentiableExpression? differentiableExpression, [NotNullWhen(false)] out ExpressionCompilationFailure? compilationFailure)
        {
            var root = Lower(expression.Root, position: 0, call: null);
            if (valueStack.Count != 1)
                throw new InvalidOperationException($"Expression lowering must produce exactly one value but produced {valueStack.Count}.");
            if (failure is not null)
            {
                differentiableExpression = null;
                compilationFailure = failure;
                return false;
            }

            differentiableExpression = new DifferentiableExpression(expression, builder.Build(root), [.. variableNames], [.. parameters]);
            compilationFailure = null;
            return true;
        }

        public void EmitChild(int childIndex) => EmitChild(GetCurrentFrame(), childIndex);

        public void EmitArgument(int index) => EmitChild(GetCurrentFrame().Call!, index);

        public void EmitVariable(string name)
        {
            GetCurrentFrame();
            if (!inputsByName.TryGetValue(name, out var input))
            {
                input = builder.Input();
                inputsByName.Add(name, input);
                variableNames.Add(name);
            }

            valueStack.Add(input);
        }

        public void EmitConstant(double value)
        {
            GetCurrentFrame();
            valueStack.Add(builder.Constant(value));
        }

        public void EmitParameter(double value) => EmitCoordinate(GetCurrentFrame().FirstParameterIndex);

        public void EmitSharedParameter(string name) => EmitCoordinate(GetCurrentFrame().FirstParameterIndex);

        public void EmitLocalParameter(int slot) => EmitCoordinate(GetCurrentFrame().Call!.FirstParameterIndex + slot);

        public void EmitBody(ExpressionNode body, ValueArray<double> localValues) => LowerBody(body);

        public void EmitNestedBody(ExpressionNode body, int firstSlot) => LowerBody(body);

        public void EmitOperation(Operation operation)
        {
            var frame = GetCurrentFrame();
            if (operation is Operation.Variable or Operation.Constant)
                throw new InvalidOperationException($"Operation {operation} must be emitted through its terminal method.");

            ref readonly var definition = ref OperationCatalog.GetInfo(operation);
            var arity = definition.Arity;
            var availableValues = valueStack.Count - frame.StackStart;
            if (availableValues < arity)
                throw new InvalidOperationException($"Symbol '{frame.Node.Symbol.Name}' emitted {operation}, which requires {arity} operands, but only {availableValues} are available.");
            if (!definition.IsDifferentiable)
                failure ??= new ExpressionCompilationFailure(frame.Node.Symbol, operation);
            if (failure is not null)
            {
                valueStack.RemoveRange(valueStack.Count - arity, arity);
                valueStack.Add(failurePlaceholder ??= builder.Constant(double.NaN));
                return;
            }

            switch (arity)
            {
                case 1:
                    valueStack.Add(builder.Unary(operation, Pop()));
                    break;
                case 2:
                    // The operands come off the stack in reverse.
                    var right = Pop();
                    var left = Pop();
                    valueStack.Add(builder.Binary(operation, left, right));
                    break;
                default:
                    throw new NotSupportedException($"Operation {operation} has unsupported arity {arity}.");
            }
        }

        // One program value stands for all uses of a number, so the solver sees one coordinate and the sum of the contributions.
        private void EmitCoordinate(int index)
        {
            if (parameterValues[index] is AD.Value known)
            {
                valueStack.Add(known);
                return;
            }

            AD.Value value;
            var entry = parameterList.Entries[index];
            if (entry is ExpressionParameter<double> parameter && NumericParameterFitter.IsFittable(parameter.Declaration))
            {
                value = builder.Parameter();
                parameters.Add(parameter);
            }
            else
            {
                value = builder.Constant(entry.Number);
            }

            parameterValues[index] = value;
            valueStack.Add(value);
        }

        private void EmitChild(EmissionFrame parent, int childIndex)
        {
            if (childIndex < 0 || childIndex >= parent.Node.Arity)
                throw new ArgumentOutOfRangeException(nameof(childIndex));

            if (parent.ChildValues[childIndex] is AD.Value childValue)
            {
                valueStack.Add(childValue);
                return;
            }

            var position = parent.Position + 1;
            for (var i = 0; i < childIndex; i++)
                position += parent.Node.GetChild(i).Length;

            parent.ChildValues[childIndex] = Lower(parent.Node.GetChild(childIndex), position, parent.Call);
        }

        private void LowerBody(ExpressionNode body)
        {
            var frame = GetCurrentFrame();
            Lower(body, position: -1, frame);
        }

        /// <param name="node">The node to lower.</param>
        /// <param name="position">The position of the node in the expression. Nodes of a formula have none, so it is ignored for them.</param>
        /// <param name="call">The call whose formula contains the node, or <see langword="null"/> in the expression itself.</param>
        private AD.Value Lower(ExpressionNode node, int position, EmissionFrame? call)
        {
            var previousFrame = currentFrame;
            var firstParameterIndex = (node, call) switch
            {
                (NestedFunctionNode nested, not null) => call.FirstParameterIndex + nested.FirstSlot,
                (_, not null) => -1,
                _ => parameterList.GetFirstIndex(position)
            };
            var frame = new EmissionFrame(node, position, call, firstParameterIndex, valueStack.Count);
            currentFrame = frame;
            try
            {
                node.Symbol.EmitNode(node, this);
            }
            finally
            {
                currentFrame = previousFrame;
            }

            var emittedValueCount = valueStack.Count - frame.StackStart;
            if (emittedValueCount != 1)
                throw new InvalidOperationException($"Symbol '{node.Symbol.Name}' must emit exactly one value but emitted {emittedValueCount}.");

            return valueStack[^1];
        }

        private EmissionFrame GetCurrentFrame()
        {
            if (currentFrame is null)
                throw new InvalidOperationException("Expression emission is only available while lowering a symbol.");

            return currentFrame;
        }

        private AD.Value Pop()
        {
            var index = valueStack.Count - 1;
            var value = valueStack[index];
            valueStack.RemoveAt(index);
            return value;
        }

        private sealed class EmissionFrame(ExpressionNode node, int position, EmissionFrame? call, int firstParameterIndex, int stackStart)
        {
            internal ExpressionNode Node { get; } = node;
            internal int Position { get; } = position;
            internal EmissionFrame? Call { get; } = call;
            internal int FirstParameterIndex { get; } = firstParameterIndex;
            internal int StackStart { get; } = stackStart;
            internal AD.Value?[] ChildValues { get; } = new AD.Value?[node.Arity];
        }
    }
}
