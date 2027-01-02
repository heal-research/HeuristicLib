using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.SymbolicRegression;

internal static class ExpressionCompiler
{
    /// <summary>Compiles an expression whose variables are all one <see cref="double"/> per row.</summary>
    public static CompiledExpression Compile(ExpressionTree expression, bool optimize = true)
    {
        using var compilation = new Compilation(expression, optimize, schemaTypes: null);
        return compilation.Run();
    }

    /// <summary>Compiles an expression whose variables have the types of <paramref name="schema"/>.</summary>
    public static CompiledExpression Compile(ExpressionTree expression, DataSchema schema, string schemaParameterName, bool optimize)
    {
        using var compilation = new Compilation(expression, optimize, new SchemaTypes(schema, schemaParameterName));
        return compilation.Run();
    }

    /// <summary>Compiles an expression, but turns an integer result into a <see cref="double"/>.</summary>
    /// <param name="expression">The expression.</param>
    /// <param name="schema">The types of the variables, or <see langword="null"/> if each is one <see cref="double"/> per row.</param>
    /// <exception cref="InvalidOperationException">The result is Boolean.</exception>
    public static CompiledExpression CompileForRegression(ExpressionTree expression, DataSchema? schema = null)
    {
        using var compilation = new Compilation(expression, optimize: true, schema is null ? null : new SchemaTypes(schema, nameof(schema)));
        return compilation.Run(needsFloat64: true);
    }

    /// <summary>Compiles an expression whose variables have the types of <paramref name="schema"/> and keeps the numbers to be fitted as parameters.</summary>
    /// <param name="parameters">All adjustable numbers of the expression, which also give the expression itself.</param>
    /// <param name="schema">The columns that the expression may read.</param>
    /// <param name="program">The compiled expression.</param>
    /// <param name="failure">What prevents a fit.</param>
    internal static bool TryCompileForFitting(
        ParameterList parameters, DataSchema schema,
        [NotNullWhen(true)] out FittingProgram? program, [NotNullWhen(false)] out NumericParameterFittingFailure? failure)
    {
        using var compilation = new Compilation(
            parameters.Expression, optimize: true, new SchemaTypes(schema, nameof(schema)), new FittedParameters(parameters));
        return compilation.TryRunForFitting(out program, out failure);
    }

    /// <summary>What a compilation learns from a schema.</summary>
    /// <param name="schema">The columns that the expression may read.</param>
    /// <param name="parameterName">The parameter of the public method that received the schema, for an exception.</param>
    private sealed class SchemaTypes(DataSchema schema, string parameterName)
    {
        internal DataSchema Schema { get; } = schema;

        /// <summary>The type of each variable, in the order of their first use.</summary>
        internal List<int> Variables { get; } = [];

        internal string ParameterName { get; } = parameterName;
    }

    // Applies only to expressions with functions that can use an input several times.
    internal const int MaximumInstructionCount = 1 << 20;

    /// <summary>Whether an expression needs more instructions than the compiler allows. Without a function that can repeat an input, it never does.</summary>
    internal static bool IsTooLong(ExpressionNode root, long instructionCount)
    {
        return instructionCount > MaximumInstructionCount && Array.Exists(root.ListPreOrder(), node => CanRepeatInputs(node.Symbol));
    }

    private static bool CanRepeatInputs(Symbol symbol)
    {
        return symbol.Arity > 0 && (symbol is not FunctionSymbol function || CanEmitAnything(function));
    }

    /// <summary>Whether nobody knows what a function emits. The others need few instructions, use every input once and read no column.</summary>
    internal static bool CanEmitAnything(FunctionSymbol function) => function is not ExternalFunctionSymbol && !Symbols.IsBuiltIn(function);

    // TypeInference receives the same calls and reports the same mistakes.
    internal static ArgumentOutOfRangeException CreateChildIndexException(Symbol symbol, int childIndex)
    {
        return new ArgumentOutOfRangeException(nameof(childIndex), childIndex, $"Symbol '{symbol.Name}' has {symbol.Arity} children.");
    }

    internal static InsufficientExecutionStackException CreateDepthException(Symbol? function)
    {
        var subject = function is null ? "The formula" : $"The function '{function.Name}'";
        return new InsufficientExecutionStackException($"{subject} is nested too deeply. Together with the functions that it calls, it needs more stack than the thread has.");
    }

    internal static NotSupportedException CreateUnsupportedOperationException(Operation operation)
    {
        return new NotSupportedException($"{operation} is no operation that a symbol emits by itself. The emitter has a method of its own for it.");
    }

    internal static InvalidOperationException CreateMissingOperandException(Symbol symbol, Operation operation, int arity, int availableValues)
    {
        return new InvalidOperationException($"Symbol '{symbol.Name}' emitted {operation}, which requires {arity} operands, but only {availableValues} are available.");
    }

    internal static InvalidOperationException CreateMissingArrayException(Symbol symbol)
    {
        return new InvalidOperationException($"Symbol '{symbol.Name}' has emitted no array from which to take elements.");
    }

    internal static InvalidOperationException CreateValueCountException(Symbol symbol, int count)
    {
        return new InvalidOperationException($"Symbol '{symbol.Name}' must emit exactly one value but emitted {count}.");
    }

    /// <summary>The numbers that a program for fitting adjusts, and what prevents one.</summary>
    /// <param name="parameterList">All adjustable numbers of the expression.</param>
    private sealed class FittedParameters(ParameterList parameterList)
    {
        /// <summary>The numbers in the order of their first use in the calculation.</summary>
        private readonly List<ExpressionParameter<double>> used = [];
        private readonly int?[] usedPositions = new int?[parameterList.Entries.Count];

        internal IReadOnlyList<ExpressionParameter<double>> Used => used;

        /// <summary>Why fitting cannot use a column that the calculation reads.</summary>
        internal List<string> ColumnProblems { get; } = [];

        internal ExpressionCompilationFailure? Failure { get; set; }

        internal bool HasFailed => Failure is not null || ColumnProblems.Count > 0;

        internal int GetFirstIndex(int position) => parameterList.GetFirstIndex(position);

        internal int GetSharedIndex(string name) => parameterList.FindShared(name)!.Index;

        /// <summary>Returns the position of a number in <see cref="Used"/>, or <see langword="null"/> if fitting leaves it unchanged.</summary>
        internal int? FindOrAdd(int index)
        {
            if (parameterList.Entries[index] is not ExpressionParameter<double> parameter || !NumericParameterFitter.IsFittable(parameter.Declaration))
                return null;

            if (usedPositions[index] is null)
            {
                usedPositions[index] = used.Count;
                used.Add(parameter);
            }

            return usedPositions[index];
        }
    }

    private sealed class Compilation : IExpressionEmitter, IDisposable
    {
        private const int LinearVariableThreshold = 16;

        // The compiler refers to a type by a number, because the nodes of its stack are pooled and must not hold references.
        private const int Float64 = 0;
        private const int Int32 = 1;
        private const int Boolean = 2;
        private const int FirstListedType = 3;

        private readonly ExpressionTree expression;
        private readonly bool optimize;
        private readonly SchemaTypes? schemaTypes;
        private readonly FittedParameters? fittedParameters;

        // The types of arrays and categories, to which an instruction refers by its position.
        private List<ExpressionType>? listedTypes;

        // The methods of the user, to which an instruction refers by its position.
        private List<ExternalFunctionVersion>? functions;

        // Empty as long as every value is one double per row. Otherwise it has a type for every instruction.
        private int[] instructionTypes = [];
        private Instruction[] instructions;
        private int instructionCount;
        private double[] constants;
        private int constantCount;
        private VariableReference[] variableReferences;
        private int variableCount;
        private Dictionary<string, int>? variableIndexByName;
        private CompileNode[] compileStack;
        private int stackCount;
        private int currentStackStart;
        private ExpressionNode? current;

        // Only fitting needs the position of the current node in the order from the root. A node of a formula has none.
        private int currentPosition;
        private FunctionCall? call;
        private bool rolledBack;
        private bool disposed;

        internal Compilation(ExpressionTree expression, bool optimize, SchemaTypes? schemaTypes, FittedParameters? fittedParameters = null)
        {
            this.expression = expression;
            this.optimize = optimize;
            this.schemaTypes = schemaTypes;
            this.fittedParameters = fittedParameters;
            var initialCapacity = Math.Max(4, expression.Length);
            instructions = ArrayPool<Instruction>.Shared.Rent(initialCapacity);
            constants = ArrayPool<double>.Shared.Rent(initialCapacity);
            variableReferences = ArrayPool<VariableReference>.Shared.Rent(Math.Min(initialCapacity, LinearVariableThreshold));
            compileStack = ArrayPool<CompileNode>.Shared.Rent(initialCapacity);
        }

        internal CompiledExpression Run(bool needsFloat64 = false)
        {
            CompileExpressionNode(expression.Root, position: 0);
            ThrowIfCategory();
            if (needsFloat64)
                ConvertResultToFloat64();

            var program = CompactInstructions(out var usedConstants, out var usedVariables);
            return CompiledExpression.FromOwnedArrays(
                program, usedConstants, usedVariables, schemaTypes?.Schema, CreateTypedProgram(program), GetFunctions());
        }

        internal bool TryRunForFitting([NotNullWhen(true)] out FittingProgram? program, [NotNullWhen(false)] out NumericParameterFittingFailure? failure)
        {
            CompileExpressionNode(expression.Root, position: 0);
            program = null;
            failure = null;
            if (fittedParameters!.Failure is ExpressionCompilationFailure compilationFailure)
                failure = new NumericParameterFittingFailure.Compilation(compilationFailure);
            else if (fittedParameters.ColumnProblems.Count > 0)
                failure = new NumericParameterFittingFailure.InputMismatch([.. fittedParameters.ColumnProblems]);
            if (failure is not null)
                return false;

            ThrowIfCategory();
            var instructionsInPostOrder = CompactInstructions(out var usedConstants, out var usedVariables);
            program = new FittingProgram(
                instructionsInPostOrder, GetTypes(), usedConstants, usedVariables, schemaTypes!.Schema, GetFunctions(),
                [.. fittedParameters.Used]);
            return true;
        }

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;
            if (instructionTypes.Length != 0)
                ArrayPool<int>.Shared.Return(instructionTypes);
            ArrayPool<Instruction>.Shared.Return(instructions);
            ArrayPool<double>.Shared.Return(constants);
            variableReferences.AsSpan(0, variableCount).Clear();
            ArrayPool<VariableReference>.Shared.Return(variableReferences);
            ArrayPool<CompileNode>.Shared.Return(compileStack);
        }

        public void EmitChild(int childIndex)
        {
            ThrowIfNotEmitting();

            if (childIndex < 0 || childIndex >= current!.Arity)
                throw CreateChildIndexException(current!.Symbol, childIndex);

            var position = fittedParameters is null ? 0 : GetChildPosition(current, currentPosition, childIndex);
            CompileExpressionNode(current.GetChild(childIndex), position);
        }

        private static int GetChildPosition(ExpressionNode node, int position, int childIndex)
        {
            position++;
            for (var i = 0; i < childIndex; i++)
                position += node.GetChild(i).Length;

            return position;
        }

        public void EmitVariable(string name)
        {
            ThrowIfNotEmitting();

            var variableIndex = FindOrAddVariable(name);
            var type = schemaTypes is null ? Float64 : GetVariableType(variableIndex, name, schemaTypes);
            var index = instructionCount;
            AddInstruction(Instruction.Variable(variableIndex), type);
            Push(new CompileNode(CompileNodeKind.Unfitted, index, 1, type));
        }

        public void EmitConstant(double value)
        {
            ThrowIfNotEmitting();

            PushConstant(value, Float64);
        }

        public void EmitConstant(int value)
        {
            ThrowIfNotEmitting();

            PushConstant(value, Int32);
        }

        public void EmitConstant(bool value)
        {
            ThrowIfNotEmitting();

            PushConstant(value ? 1.0 : 0.0, Boolean);
        }

        public void EmitParameter(double value, DType dType)
        {
            ThrowIfNotEmitting();

            EmitAdjustable(value, dType, fittedParameters?.GetFirstIndex(currentPosition));
        }

        public void EmitSharedParameter(string name, DType dType)
        {
            ThrowIfNotEmitting();

            EmitAdjustable(expression.SharedParameters.GetValue(name), dType, fittedParameters?.GetSharedIndex(name));
        }

        public void EmitLocalParameter(int slot, DType dType)
        {
            ThrowIfNotEmitting();

            var position = call!.FirstSlot + slot;
            EmitAdjustable(call.LocalValues[position], dType, fittedParameters?.GetFirstIndex(call.OutermostPosition) + position);
        }

        /// <param name="value">The current value.</param>
        /// <param name="dType">The element type.</param>
        /// <param name="index">The position among all adjustable numbers of the expression, or <see langword="null"/> without fitting.</param>
        private void EmitAdjustable(double value, DType dType, int? index)
        {
            if (index is not int parameterIndex || fittedParameters!.FindOrAdd(parameterIndex) is not int usedPosition)
            {
                PushConstant(value, GetScalarType(dType));
                return;
            }

            AddInstruction(new Instruction(Operation.Parameter, Arity: 0, SubtreeLength: 1, usedPosition), Float64);
            Push(new CompileNode(CompileNodeKind.Fitted, instructionCount - 1, 1, Float64));
        }

        public void EmitArgument(int index)
        {
            ThrowIfNotEmitting();

            // The argument belongs to the formula that contains the call.
            CompileInCall(call!.Node.GetChild(index), GetChildPosition(call.Node, call.Position, index), call.Outer);
        }

        public void EmitBody(ExpressionNode body)
        {
            ThrowIfNotEmitting();

            var (localValues, firstSlot) = current switch
            {
                ParameterizedFunctionNode occurrence => (occurrence.LocalValues, 0),
                NestedFunctionNode nested => (call!.LocalValues, call.FirstSlot + nested.FirstSlot),
                _ => ([], 0)
            };
            var outermostPosition = call?.OutermostPosition ?? currentPosition;
            CompileInCall(body, position: 0, new FunctionCall(current!, currentPosition, call, localValues, firstSlot, outermostPosition));
        }

        public void EmitOperation(Operation operation)
        {
            ThrowIfNotEmitting();

            ref readonly var info = ref OperationCatalog.GetInfo(operation);
            var arity = info.Arity;
            if (arity <= 0 || info.PayloadKind != PayloadKind.None)
                throw CreateUnsupportedOperationException(operation);

            var availableValues = stackCount - currentStackStart;
            if (availableValues < arity)
                throw CreateMissingOperandException(current!.Symbol, operation, arity, availableValues);

            if (fittedParameters?.HasFailed == true)
            {
                ReplaceOperands(arity);
                return;
            }

            // Most programs calculate only with doubles and need no look at the operands.
            var resultType = Float64;
            if (info.Kind != OperationKind.Calculation || (instructionTypes.Length != 0 && HasOtherOperands(arity)))
            {
                if (HasNoEffect(operation))
                    return;

                resultType = ResolveTypes(info);
            }

            var isFitted = fittedParameters is not null && IsAnyFitted(arity);
            if (isFitted && !info.IsDifferentiable)
            {
                fittedParameters!.Failure = new ExpressionCompilationFailure(current!.Symbol, operation);
                ReplaceOperands(arity);
                return;
            }

            if (optimize && (TryOptimizeConstantFold(info, resultType) || TryOptimizeIdentityElimination(operation, arity)))
                return;

            AddOperation(operation, arity, isFitted, resultType);
        }

        public void EmitElement(Index index)
        {
            if (!TryGetArray(out var array))
                return;
            if (!TypeRules.TryGetElement(array, index, out var result, out var position))
                throw CreateTypeException(TypeRules.DescribePositionProblem(array, $"no element at position {index}"));

            AddOperation(Operation.Element, arity: 1, IsAnyFitted(arity: 1), AddType(result), position);
        }

        public void EmitSegment(Range range)
        {
            if (!TryGetArray(out var array))
                return;
            if (!TypeRules.TryGetSegment(array, range, out var result, out var position))
                throw CreateTypeException(TypeRules.DescribePositionProblem(array, $"no elements in the segment {range}"));

            AddOperation(Operation.Segment, arity: 1, IsAnyFitted(arity: 1), AddType(result), position);
        }

        public void EmitSwitch(ValueArray<string> categories, bool hasOtherwise = false)
        {
            ThrowIfNotEmitting();

            var arity = categories.Count + (hasOtherwise ? 2 : 1);
            var availableValues = stackCount - currentStackStart;
            if (availableValues < arity)
                throw CreateMissingOperandException(current!.Symbol, Operation.Switch, arity, availableValues);

            if (fittedParameters?.HasFailed == true)
            {
                ReplaceOperands(arity);
                return;
            }

            var operands = GetOperandTypes(arity);
            var ofColumn = schemaTypes is null ? [] : operands[0].GetCategories(schemaTypes.Schema);
            if (TypeRules.FindSwitchProblem(categories, hasOtherwise, operands, ofColumn, out var result) is string problem)
                throw CreateTypeException(problem);

            var choice = stackCount - arity;
            for (var i = 1; i < arity && result.DType == DType.Float64; i++)
                ConvertToFloat64(choice + i);

            NumberByList(choice, ofColumn, categories);
            AddOperation(Operation.Switch, arity, IsAnyFitted(arity), AddType(result));
        }

        /// <summary>
        /// Turns the position of a category in its column into the position of its value, unless both are the same. This is
        /// another switch, which chooses from fixed numbers. Nothing after the compiler knows that there are categories.
        /// </summary>
        private void NumberByList(int stackPosition, ValueArray<string> ofColumn, ValueArray<string> categories)
        {
            if (categories.AsSpan().StartsWith(ofColumn.AsSpan()))
                return;

            var node = compileStack[stackPosition];
            var index = InsertInstructions(stackPosition, ofColumn.Count + 1);
            foreach (var category in ofColumn)
            {
                // The value for all other categories follows after those of the list.
                var position = categories.AsSpan().IndexOf(category);
                instructions[index] = Instruction.Constant(AddConstant(position < 0 ? categories.Count : position));
                instructionTypes[index++] = Int32;
            }

            var length = node.Length + ofColumn.Count + 1;
            instructions[index] = new Instruction(Operation.Switch, ofColumn.Count + 1, length);
            instructionTypes[index] = Int32;
            compileStack[stackPosition] = new CompileNode(CompileNodeKind.Unfitted, index, length, Int32);
        }

        /// <summary>Finds the type of the last value, unless there will be no program because fitting has failed.</summary>
        private bool TryGetArray(out ExpressionType array)
        {
            ThrowIfNotEmitting();

            if (stackCount == currentStackStart)
                throw CreateMissingArrayException(current!.Symbol);

            array = GetType(Peek());
            return fittedParameters?.HasFailed != true;
        }

        public void EmitCall(ValueArray<ExternalFunctionVersion> versions)
        {
            ThrowIfNotEmitting();

            var arity = current!.Arity;
            if (fittedParameters?.HasFailed == true)
            {
                ReplaceOperands(arity);
                return;
            }

            var operands = GetOperandTypes(arity);
            if (!TypeRules.TryResolveCall(versions, operands, out var version, out var result))
                throw CreateTypeException(TypeRules.DescribeCallProblem(versions, operands));

            for (var i = 0; i < arity; i++)
            {
                if (version.Inputs[i] == DType.Float64)
                    ConvertToFloat64(stackCount - arity + i);
            }

            var resultType = AddType(result);
            var isFitted = fittedParameters is not null && IsAnyFitted(arity);
            if (isFitted && version.Backward is null)
            {
                fittedParameters!.Failure = new ExpressionCompilationFailure(current.Symbol, Operation.CallExternal);
                ReplaceOperands(arity);
                return;
            }

            functions ??= [];
            if (!functions.Contains(version))
                functions.Add(version);

            AddOperation(Operation.CallExternal, arity, isFitted, resultType, functions.IndexOf(version));
        }

        private void AddOperation(Operation operation, int arity, bool isFitted, int resultType, int payloadIndex = -1)
        {
            var length = 1;
            for (var operand = 0; operand < arity; operand++)
                length += Pop().Length;

            AddInstruction(new Instruction(operation, arity, length, payloadIndex), resultType);
            Push(new CompileNode(isFitted ? CompileNodeKind.Fitted : CompileNodeKind.Unfitted, instructionCount - 1, length, resultType));
        }

        private bool IsAnyFitted(int arity)
        {
            for (var operand = 1; operand <= arity; operand++)
            {
                if (compileStack[stackCount - operand].Kind == CompileNodeKind.Fitted)
                    return true;
            }

            return false;
        }

        // There will be no program, so the types of the remaining values no longer matter.
        private void ReplaceOperands(int arity)
        {
            stackCount -= arity;
            PushConstant(double.NaN, Float64);
        }

        private void PushConstant(double value, int type)
        {
            var constantIndex = AddConstant(value);
            var index = instructionCount;
            AddInstruction(Instruction.Constant(constantIndex), type);
            Push(new CompileNode(CompileNodeKind.Constant, index, 1, type, value));
        }

        /// <summary>Whether an operand is not one double per row.</summary>
        private bool HasOtherOperands(int arity)
        {
            for (var operand = 1; operand <= arity; operand++)
            {
                if (compileStack[stackCount - operand].Type != Float64)
                    return true;
            }

            return false;
        }

        /// <summary>Whether the operation converts a value to the type it already has.</summary>
        private bool HasNoEffect(Operation operation)
        {
            return operation switch
            {
                Operation.ToFloat64 => GetType(Peek()).DType == DType.Float64,
                Operation.ToInt32 => GetType(Peek()).DType == DType.Int32,
                Operation.ToBoolean => GetType(Peek()).DType == DType.Boolean,
                _ => false
            };
        }

        /// <summary>Converts the operands where the operation needs it and returns the type of the result.</summary>
        private int ResolveTypes(in NumericOperationInfo info)
        {
            var operands = GetOperandTypes(info.Arity);
            var problem = TypeRules.Resolve(info, operands, out var result, out var firstConverted);
            if (problem != TypeProblem.None)
                throw CreateTypeException(TypeRules.Describe(problem, operands));

            for (var operand = firstConverted; operand < operands.Length; operand++)
                ConvertToFloat64(stackCount - operands.Length + operand);

            return AddType(result);
        }

        private ExpressionType[] GetOperandTypes(int arity)
        {
            var operands = new ExpressionType[arity];
            for (var i = 0; i < operands.Length; i++)
                operands[i] = GetType(compileStack[stackCount - arity + i]);

            return operands;
        }

        private void ThrowIfCategory()
        {
            if (!GetType(Peek()).IsResult)
                throw new InvalidOperationException("The expression gives a category. Choose a value for each category with Switch.");
        }

        private void ConvertResultToFloat64()
        {
            var type = GetType(Peek());
            if (type.DType == DType.Boolean)
                throw new InvalidOperationException("The expression gives a Boolean value, but a regression needs a number. Convert it with ToFloat64.");
            if (type.Shape.Rank != 0)
                throw new InvalidOperationException($"The expression gives a {type} for each row, but a regression needs one number.");

            ConvertToFloat64(stackCount - 1);
        }

        /// <summary>Converts an integer value on the stack, also one that is not the last.</summary>
        private void ConvertToFloat64(int stackPosition)
        {
            var node = compileStack[stackPosition];
            var type = GetType(node);
            if (type.DType == DType.Float64)
                return;

            // The constants store integers as doubles, so only the type changes.
            if (node.Kind == CompileNodeKind.Constant)
            {
                instructionTypes[node.RootIndex] = Float64;
                compileStack[stackPosition] = node with { Type = Float64 };
                return;
            }

            var convertedType = AddType(type with { DType = DType.Float64 });
            var index = InsertInstructions(stackPosition, count: 1);
            instructions[index] = Instruction.Unary(Operation.ToFloat64, node.Length);
            instructionTypes[index] = convertedType;

            compileStack[stackPosition] = new CompileNode(CompileNodeKind.Unfitted, index, node.Length + 1, convertedType);
        }

        /// <summary>Makes room directly after the calculation of a value on the stack and returns the index of the first new instruction.</summary>
        private int InsertInstructions(int stackPosition, int count)
        {
            var index = compileStack[stackPosition].RootIndex + 1;
            var movedCount = instructionCount - index;
            for (var i = 0; i < count; i++)
                AddInstruction(default, Float64);

            instructions.AsSpan(index, movedCount).CopyTo(instructions.AsSpan(index + count));
            instructionTypes.AsSpan(index, movedCount).CopyTo(instructionTypes.AsSpan(index + count));
            for (var position = stackPosition + 1; position < stackCount; position++)
                compileStack[position] = compileStack[position] with { RootIndex = compileStack[position].RootIndex + count };

            return index;
        }

        private int GetVariableType(int variableIndex, string name, SchemaTypes types)
        {
            if (variableIndex == types.Variables.Count)
                types.Variables.Add(ReadColumnType(name, types));

            return types.Variables[variableIndex];
        }

        private int ReadColumnType(string name, SchemaTypes types)
        {
            if (TypeRules.FindColumnProblem(types.Schema, name) is string problem)
            {
                if (fittedParameters is null)
                    throw CreateColumnException(name, types);

                fittedParameters.ColumnProblems.Add(problem);
                return Float64;
            }

            return AddType(ExpressionType.Of(types.Schema, types.Schema[name]));
        }

        // One exception names all unsuitable columns, so nobody has to correct the table one column at a time.
        private ArgumentException CreateColumnException(string firstName, SchemaTypes types)
        {
            var names = expression.TraversePreOrder().OfType<ExpressionNode<string>>().Where(node => node.Symbol is VariableSymbol).Select(node => node.Value);
            var problems = names.Prepend(firstName).Distinct(StringComparer.Ordinal).Select(name => TypeRules.FindColumnProblem(types.Schema, name)).OfType<string>();
            return new ArgumentException(string.Join(" ", problems), types.ParameterName);
        }

        private int AddType(ExpressionType type)
        {
            if (type.Shape.Rank == 0 && type.DType != DType.Category)
                return GetScalarType(type.DType);

            listedTypes ??= [];
            listedTypes.Add(type);
            return FirstListedType + listedTypes.Count - 1;
        }

        private static int GetScalarType(DType dType)
        {
            return dType switch
            {
                DType.Float64 => Float64,
                DType.Int32 => Int32,
                DType.Boolean => Boolean,
                _ => throw new ArgumentOutOfRangeException(nameof(dType), dType, "An expression cannot calculate with this type.")
            };
        }

        private ExpressionType GetType(CompileNode node) => GetType(node.Type);

        private ExpressionType GetType(int type)
        {
            return type switch
            {
                Float64 => new ExpressionType(DType.Float64),
                Int32 => new ExpressionType(DType.Int32),
                Boolean => new ExpressionType(DType.Boolean),
                _ => listedTypes![type - FirstListedType]
            };
        }

        private InvalidOperationException CreateTypeException(string reason) => new($"Symbol '{current!.Symbol.Name}' {reason}");

        private void ThrowIfNotEmitting()
        {
            if (disposed || current is null)
                throw new InvalidOperationException("Expression emission is only available while compiling a symbol.");
        }

        private void CompileExpressionNode(ExpressionNode node, int position)
        {
            // A stack overflow would end the process. A short formula can be deep as well, with the formulas of its functions.
            if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
                throw CreateDepthException(call?.Node.Symbol);

            var previous = current;
            var previousPosition = currentPosition;
            var previousStackStart = currentStackStart;
            var stackStart = stackCount;
            current = node;
            currentPosition = position;
            currentStackStart = stackStart;
            try
            {
                node.Symbol.EmitNode(node, this);
            }
            finally
            {
                // A symbol of the user can catch the exception of a child and go on.
                current = previous;
                currentPosition = previousPosition;
                currentStackStart = previousStackStart;
            }

            if (stackCount != stackStart + 1)
                throw CreateValueCountException(node.Symbol, stackCount - stackStart);
        }

        private void CompileInCall(ExpressionNode node, int position, FunctionCall? nodeCall)
        {
            var previous = call;
            call = nodeCall;
            try
            {
                CompileExpressionNode(node, position);
            }
            finally
            {
                call = previous;
            }
        }

        /// <summary>Returns the instructions with only the constants and variables that they use.</summary>
        private Instruction[] CompactInstructions(out double[] usedConstants, out VariableReference[] usedVariables)
        {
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

                usedVariables = compactVariables
                    ? rentedCompactedVars.AsSpan(0, compactedVarCount).ToArray()
                    : variableReferences.AsSpan(0, variableCount).ToArray();
                usedConstants = compactedConstants[..compactedConstantCount].ToArray();
                return compactedInstructions;
            }
            finally
            {
                if (rentedCompactedConstants is not null)
                    ArrayPool<double>.Shared.Return(rentedCompactedConstants);
                if (rentedCompactedVars is not null)
                    ArrayPool<VariableReference>.Shared.Return(rentedCompactedVars, clearArray: true);
            }
        }

        /// <summary>
        /// Returns the plan for a program with other values than one double per row or with methods of the user, otherwise
        /// <see langword="null"/>.
        /// </summary>
        private TypedProgram? CreateTypedProgram(Instruction[] program)
        {
            // The table can also exist for integers that were folded or became doubles.
            var hasOtherTypes = instructionTypes.Length != 0 && instructionTypes.AsSpan(0, instructionCount).ContainsAnyExcept(Float64);
            return hasOtherTypes || functions is not null ? TypedProgram.Create(program, GetTypes(), GetFunctions()) : null;
        }

        /// <summary>Returns the type of the value of each instruction. A category is its position in the list of the schema.</summary>
        private ValueArray<ExpressionType> GetTypes()
        {
            var types = new ExpressionType[instructionCount];
            for (var i = 0; i < types.Length; i++)
            {
                var type = GetType(instructionTypes.Length == 0 ? Float64 : instructionTypes[i]);
                types[i] = type.DType == DType.Category ? new ExpressionType(DType.Int32) : type;
            }

            return ValueArray.FromOwnedArray(types);
        }

        private ValueArray<ExternalFunctionVersion> GetFunctions() => functions is null ? [] : [.. functions];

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

        private bool TryOptimizeConstantFold(in NumericOperationInfo info, int resultType)
        {
            if (info.Kind is not (OperationKind.Calculation or OperationKind.Conversion))
                return false;

            var (operation, arity) = (info.Operation, info.Arity);
            var left = compileStack[stackCount - arity];
            var right = Peek();
            if (left.Kind != CompileNodeKind.Constant || right.Kind != CompileNodeKind.Constant)
                return false;

            // Of the operations that give a double, only the conversion to it takes constants and has no kernel.
            double folded;
            if (resultType == Float64 && operation != Operation.ToFloat64)
            {
                folded = arity == 1
                    ? OperationCatalog.GetUnaryUnchecked(operation).Scalar(left.ConstantValue)
                    : OperationCatalog.GetBinaryUnchecked(operation).Scalar(left.ConstantValue, right.ConstantValue);
            }
            else if (!TryCalculate(operation, left.ConstantValue, right.ConstantValue, out folded))
            {
                // A calculation that fails stays in the program, so compiling does not fail.
                return false;
            }

            RollBackTo(left.RootIndex);
            stackCount -= arity;
            PushConstant(folded, resultType);
            return true;
        }

        /// <summary>Calculates one value as <see cref="TypedKernels"/> does. A unary operation ignores <paramref name="right"/>.</summary>
        private static bool TryCalculate(Operation operation, double left, double right, out double result)
        {
            Span<int> integer = [0];
            Span<bool> flag = [false];
            var isValid = operation switch
            {
                Operation.ToFloat64 => true,
                Operation.ToInt32 => TypedKernels.TryConvert([left], integer),
                Operation.ToBoolean => TypedKernels.TryConvert([left], flag),
                _ => TypedKernels.TryCalculate(operation, [(int)left], [(int)right], integer)
            };

            result = operation switch
            {
                Operation.ToFloat64 => left,
                Operation.ToBoolean => flag[0] ? 1.0 : 0.0,
                _ => integer[0]
            };
            return isValid;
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
            if (instructionTypes.Length != 0)
                instructionTypes.AsSpan(sourceStart, length).CopyTo(instructionTypes.AsSpan(targetStart, length));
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

        private void AddInstruction(Instruction instruction, int type)
        {
            if (instructionCount == instructions.Length)
            {
                ThrowIfTooManyInstructions(instructionCount);
                var next = ArrayPool<Instruction>.Shared.Rent(instructions.Length * 2);
                instructions.AsSpan(0, instructionCount).CopyTo(next);
                ArrayPool<Instruction>.Shared.Return(instructions);
                instructions = next;
            }

            if (type != Float64 || instructionTypes.Length != 0)
                SetInstructionType(instructionCount, type);
            instructions[instructionCount++] = instruction;
        }

        private void SetInstructionType(int index, int type)
        {
            if (index >= instructionTypes.Length)
            {
                var next = ArrayPool<int>.Shared.Rent(instructions.Length);
                next.AsSpan().Clear();
                instructionTypes.CopyTo(next, 0);
                if (instructionTypes.Length != 0)
                    ArrayPool<int>.Shared.Return(instructionTypes);
                instructionTypes = next;
            }

            instructionTypes[index] = type;
        }

        private void ThrowIfTooManyInstructions(int count)
        {
            if (!IsTooLong(expression.Root, count + 1L))
                return;

            throw new InvalidOperationException(
                $"The expression of length {expression.Length} needs more than {MaximumInstructionCount} instructions. "
                + "A function that uses an input several times computes it several times, so nested calls multiply the instructions.");
        }

        private int AddConstant(double value)
        {
            if (constantCount == constants.Length)
            {
                // Folding removes instructions but keeps the constants, so their number also bounds the time.
                ThrowIfTooManyInstructions(constantCount);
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
        /// <param name="Position">The position of the occurrence if the expression itself contains it.</param>
        /// <param name="Outer">The call whose formula contains the occurrence, or <see langword="null"/> in the expression itself.</param>
        /// <param name="LocalValues">The parameter values of the outermost call.</param>
        /// <param name="FirstSlot">The position of the first value of this call.</param>
        /// <param name="OutermostPosition">The position of the occurrence of the outermost call.</param>
        private sealed record FunctionCall(
            ExpressionNode Node, int Position, FunctionCall? Outer, ValueArray<double> LocalValues, int FirstSlot, int OutermostPosition);

        private readonly record struct CompileNode(CompileNodeKind Kind, int RootIndex, int Length, int Type, double ConstantValue = 0.0);

        private enum CompileNodeKind
        {
            Constant,

            /// <summary>Reads a column and does not depend on a fitted number.</summary>
            Unfitted,
            Fitted
        }
    }
}
