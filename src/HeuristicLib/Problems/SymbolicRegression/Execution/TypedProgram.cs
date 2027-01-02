using System.Runtime.CompilerServices;
using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Plans the evaluation of an expression with arrays, integers or Boolean values.</summary>
/// <remarks>
/// The plan settles everything that does not depend on the rows: the steps, the types and the place of every value.
/// <see cref="TypedExpressionInterpreter"/> repeats the steps for one block of rows after the other. There is one buffer for
/// each element type, which works like a stack.
/// </remarks>
internal sealed class TypedProgram
{
    private const int MaximumBlockRowCount = 4096;
    private const int MaximumBlockBytes = 256 * 1024;

    private TypedProgram(ValueArray<ExpressionType> types, ValueArray<TypedStep> steps, TypedValue result, BufferLength lengthPerRow)
    {
        Types = types;
        Steps = steps;
        Result = result;
        LengthPerRow = lengthPerRow;
        BlockRowCount = (int)Math.Clamp(MaximumBlockBytes / Math.Max(lengthPerRow.Bytes, 1), 1, MaximumBlockRowCount);
    }

    /// <summary>The type of the value of each instruction.</summary>
    internal ValueArray<ExpressionType> Types { get; }

    internal ValueArray<TypedStep> Steps { get; }

    internal TypedValue Result { get; }

    /// <summary>The number of elements that the buffers need for each row of a block.</summary>
    internal BufferLength LengthPerRow { get; }

    /// <summary>The number of rows in a block. It depends only on the expression.</summary>
    internal int BlockRowCount { get; }

    /// <exception cref="InvalidOperationException">One row needs more elements than an array can hold.</exception>
    internal static TypedProgram Create(
        Instruction[] instructions, ValueArray<ExpressionType> types, ValueArray<ExternalFunctionVersion> functions)
    {
        return new Planner(instructions, types, functions).Run();
    }

    private sealed class Planner(
        Instruction[] instructions, ValueArray<ExpressionType> types, ValueArray<ExternalFunctionVersion> functions)
    {
        private List<TypedStep> steps = [];
        private BufferLength used;
        private BufferLength maximum;

        internal TypedProgram Run()
        {
            var result = Plan(instructions.Length - 1);
            return new TypedProgram(types, [.. steps], result, maximum);
        }

        /// <summary>Adds the steps for an instruction and its operands and returns where the result is.</summary>
        /// <param name="index">The instruction.</param>
        /// <param name="place">Where the result must be, or <see langword="null"/> for any place.</param>
        private TypedValue Plan(int index, TypedValue? place = null)
        {
            if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
                throw ExpressionCompiler.CreateDepthException(function: null);

            var instruction = instructions[index];
            switch (instruction.Operation)
            {
                case Operation.Variable:
                    return PlanTerminal(new TypedValue(ValueSource.Column, instruction.PayloadIndex, types[index]), place);
                case Operation.Constant:
                    return PlanTerminal(new TypedValue(ValueSource.Constant, instruction.PayloadIndex, types[index]), place);
                case Operation.If:
                case Operation.Switch when !HasOnlyConstants(index):
                    return PlanBranches(index, place);
                case Operation.CallExternal:
                    return PlanCall(index, functions[instruction.PayloadIndex], place);
                default:
                    return PlanCalculation(index, instruction.Operation, place);
            }
        }

        private TypedValue PlanTerminal(TypedValue value, TypedValue? place)
        {
            if (place is not TypedValue target)
                return value;

            AddExpansion(value, target);
            return target;
        }

        private TypedValue PlanCalculation(int index, Operation operation, TypedValue? place)
        {
            var type = types[index];
            var usedBefore = used;
            var operands = PlanOperands(index);
            var kind = OperationCatalog.GetInfo(operation).Kind;
            if (kind is not (OperationKind.Reduction or OperationKind.Indexing) && operation != Operation.Switch)
                ExpandOperands(operands, type);

            // Without a given place, the result replaces an operand if it can. That operand has the same size or is longer.
            // The lowest one leaves the most memory for what follows.
            var lowest = operands.Where(operand => operand.Source == ValueSource.Buffer && operand.Type.DType == type.DType)
                .Min(operand => (int?)operand.Position);
            long position = place?.Position ?? lowest ?? usedBefore[type.DType];
            var elementCount = type.Shape.ElementCount;
            var usedAfter = place is null ? usedBefore.With(type.DType, position + elementCount) : usedBefore;
            var scratchPosition = Math.Max(used.Doubles, usedAfter.Doubles);
            var scratchLength = (long)OperationCatalog.GetInfo(operation).ScratchSpanCount * elementCount;
            RequireLength(usedAfter.With(DType.Float64, scratchPosition + scratchLength));

            var result = new TypedValue(ValueSource.Buffer, (int)position, type);
            steps.Add(new TypedStep(operation, [.. operands], result)
            {
                ScratchPosition = (int)scratchPosition,
                FirstElement = kind == OperationKind.Indexing ? instructions[index].GetFirstElement(types[index - 1].Shape) : 0
            });
            used = usedAfter;
            return result;
        }

        // The place of the result comes first, so that the method never writes into the memory of its inputs.
        private TypedValue PlanCall(int index, ExternalFunctionVersion function, TypedValue? place)
        {
            var result = place ?? Reserve(types[index]);
            var usedAfter = used;
            var operands = PlanOperands(index);
            for (var i = 0; i < operands.Length; i++)
                operands[i] = Expand(operands[i], function.Shape is null ? result.Type.Shape : operands[i].Type.Shape);

            steps.Add(new TypedStep(Operation.CallExternal, [.. operands], result) { Function = function });
            used = usedAfter;
            return result;
        }

        /// <summary>Whether a switch chooses from fixed numbers, so that it only has to look them up.</summary>
        private bool HasOnlyConstants(int index)
        {
            return Instruction.GetOperandIndices(instructions, index).Skip(1).All(operand => instructions[operand].Operation == Operation.Constant);
        }

        // The place of the result comes first here as well, because all branches write into it.
        private TypedValue PlanBranches(int index, TypedValue? place)
        {
            var result = place ?? Reserve(types[index]);
            var usedAfter = used;
            var operands = Instruction.GetOperandIndices(instructions, index);
            var condition = Expand(Plan(operands[0]), []);
            var branches = new TypedBranch[operands.Length - 1];
            for (var i = 0; i < branches.Length; i++)
                branches[i] = PlanBranch(operands[i + 1], result);

            steps.Add(new TypedStep(instructions[index].Operation, [condition], result) { Branches = ValueArray.FromOwnedArray(branches) });
            used = usedAfter;
            return result;
        }

        private TypedBranch PlanBranch(int index, TypedValue place)
        {
            var (outerSteps, usedBefore) = (steps, used);
            steps = [];
            if (types[index].Shape == place.Type.Shape)
                Plan(index, place);
            else
                AddExpansion(Plan(index), place);

            var length = instructions[index].SubtreeLength;
            var columns = instructions.Skip(index + 1 - length).Take(length)
                .Where(instruction => instruction.Operation == Operation.Variable)
                .Select(instruction => instruction.PayloadIndex)
                .Distinct();
            var branch = new TypedBranch([.. steps], [.. columns]);
            (steps, used) = (outerSteps, usedBefore);
            return branch;
        }

        private TypedValue[] PlanOperands(int index)
        {
            return [.. Instruction.GetOperandIndices(instructions, index).Select(operand => Plan(operand))];
        }

        /// <summary>
        /// Gives all operands the shape of the result. One constant can stay, because the kernels for two numbers take it as it is.
        /// </summary>
        private void ExpandOperands(TypedValue[] operands, ExpressionType type)
        {
            var constant = operands.Length == 2 && type.DType == DType.Float64
                ? Array.FindLastIndex(operands, operand => operand.Source == ValueSource.Constant)
                : -1;
            for (var i = 0; i < operands.Length; i++)
            {
                if (i != constant)
                    operands[i] = Expand(operands[i], type.Shape);
            }
        }

        /// <summary>Copies a constant or a value with fewer elements to a new place, where it has the given shape.</summary>
        private TypedValue Expand(TypedValue value, ArrayShape shape)
        {
            var type = value.Type with { Shape = shape };
            if (value.Source != ValueSource.Constant && value.Type.Shape.ElementCount == shape.ElementCount)
                return value with { Type = type };

            var expanded = Reserve(type);
            AddExpansion(value, expanded);
            return expanded;
        }

        private void AddExpansion(TypedValue value, TypedValue place) => steps.Add(new TypedStep(Operation: null, [value], place));

        /// <summary>Takes the next free place of the buffer.</summary>
        private TypedValue Reserve(ExpressionType type)
        {
            var position = used[type.DType];
            used = used.With(type.DType, position + type.Shape.ElementCount);
            RequireLength(used);
            return new TypedValue(ValueSource.Buffer, (int)position, type);
        }

        private void RequireLength(BufferLength length)
        {
            maximum = maximum.Max(length);
            if (Math.Max(maximum.Doubles, Math.Max(maximum.Integers, maximum.Booleans)) > Array.MaxLength)
                throw new InvalidOperationException($"The calculation needs more than {Array.MaxLength} elements for a single row.");
        }
    }
}

/// <summary>One calculation for a block of rows.</summary>
/// <param name="Operation">
/// The operation, or <see langword="null"/> to repeat the elements of the only operand in the shape of the result.
/// </param>
/// <param name="Operands">The operands in their order. For an operation with <see cref="Branches"/>, this is only the first one.</param>
/// <param name="Result">The place of the result, which may be the place of an operand of the same size.</param>
internal sealed record TypedStep(Operation? Operation, ValueArray<TypedValue> Operands, TypedValue Result)
{
    /// <summary>The first or only operand.</summary>
    internal TypedValue Left => Operands[0];

    /// <summary>The last operand, which is the only one again for an operation with one.</summary>
    internal TypedValue Right => Operands[^1];

    /// <summary>The place in the buffer for numbers from which the kernel may use elements.</summary>
    internal int ScratchPosition { get; init; }

    /// <summary>The first copied element of each row for <see cref="Operation.Element"/> and <see cref="Operation.Segment"/>.</summary>
    internal int FirstElement { get; init; }

    /// <summary>The method that <see cref="Operation.CallExternal"/> calls.</summary>
    internal ExternalFunctionVersion? Function { get; init; }

    /// <summary>
    /// The calculations of which each row needs only one: both of <see cref="Operation.If"/>, first the one for true, or those
    /// of <see cref="Operation.Switch"/>.
    /// </summary>
    internal ValueArray<TypedBranch> Branches { get; init; } = [];
}

/// <summary>The calculation of one value of <see cref="Operation.If"/> or <see cref="Operation.Switch"/>.</summary>
/// <param name="Steps">The steps, which write into the result of the operation.</param>
/// <param name="Columns">The positions of the columns that the steps read.</param>
internal sealed record TypedBranch(ValueArray<TypedStep> Steps, ValueArray<int> Columns);

/// <summary>Where the elements of a value are.</summary>
/// <param name="Source">What <paramref name="Position"/> refers to.</param>
/// <param name="Position">The index of the constant or variable, or the first element in the buffer for a block of one row.</param>
/// <param name="Type">The type of the value in one row.</param>
internal readonly record struct TypedValue(ValueSource Source, int Position, ExpressionType Type);

internal enum ValueSource
{
    Constant,
    Column,
    Buffer
}

/// <summary>The number of elements in the buffer for each element type.</summary>
internal readonly record struct BufferLength(long Doubles, long Integers, long Booleans)
{
    internal long Bytes => (sizeof(double) * Doubles) + (sizeof(int) * Integers) + (sizeof(bool) * Booleans);

    internal long this[DType dType] => dType switch
    {
        DType.Int32 => Integers,
        DType.Boolean => Booleans,
        _ => Doubles
    };

    internal BufferLength With(DType dType, long length)
    {
        return dType switch
        {
            DType.Int32 => this with { Integers = length },
            DType.Boolean => this with { Booleans = length },
            _ => this with { Doubles = length }
        };
    }

    internal BufferLength Max(BufferLength other)
    {
        return new BufferLength(Math.Max(Doubles, other.Doubles), Math.Max(Integers, other.Integers), Math.Max(Booleans, other.Booleans));
    }
}
