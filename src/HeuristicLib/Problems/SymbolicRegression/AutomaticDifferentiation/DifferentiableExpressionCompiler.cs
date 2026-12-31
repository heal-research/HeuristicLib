using System.Diagnostics.CodeAnalysis;
using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Numerics;
using AD = HEAL.HeuristicLib.Numerics.AutomaticDifferentiation;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Creates the program that fits the numbers of an expression.</summary>
/// <remarks>
/// <see cref="ExpressionCompiler"/> settles the types and shapes. The program calculates only with <see cref="double"/>
/// values. A part that contains others and no fitted number is calculated once before the fit and becomes an input.
/// </remarks>
internal static class DifferentiableExpressionCompiler
{
    /// <summary>Compiles an expression whose variables have the types of <paramref name="schema"/>.</summary>
    /// <param name="parameters">All adjustable numbers of the expression, which also give the expression itself.</param>
    /// <param name="schema">The columns that the expression may read.</param>
    /// <param name="differentiableExpression">The compiled expression.</param>
    /// <param name="failure">What prevents a fit.</param>
    internal static bool TryCompile(
        ParameterList parameters, DataSchema schema,
        [NotNullWhen(true)] out DifferentiableExpression? differentiableExpression, [NotNullWhen(false)] out NumericParameterFittingFailure? failure)
    {
        differentiableExpression = null;
        if (!ExpressionCompiler.TryCompileForFitting(parameters, schema, out var program, out failure))
            return false;

        var resultType = program.Types[^1];
        if (resultType != new ExpressionType(DType.Float64) && !program.Parameters.IsEmpty)
        {
            failure = new NumericParameterFittingFailure.UnsuitableResult(resultType);
            return false;
        }

        differentiableExpression = new DifferentiableExpression(parameters, program);
        return true;
    }

    /// <summary>Lowers a program for rows that all take the same branch of every <see cref="Operation.If"/>.</summary>
    /// <param name="program">The program.</param>
    /// <param name="expressionLength">The number of nodes of the expression.</param>
    /// <param name="branches">For the instructions whose branch is known, whether the condition is true.</param>
    /// <param name="lowered">The result, if every branch that the calculation needs is known.</param>
    /// <param name="openBranch">Otherwise an instruction whose branch is unknown.</param>
    internal static bool TryLower(
        FittingProgram program, int expressionLength, IReadOnlyDictionary<int, bool> branches,
        [NotNullWhen(true)] out LoweredProgram? lowered, out int openBranch)
    {
        var lowering = new Lowering(program, expressionLength, branches);
        lowered = lowering.TryFollowBranches(out openBranch) ? lowering.Run() : null;
        return lowered is not null;
    }

    private sealed class Lowering
    {
        private readonly FittingProgram program;
        private readonly int expressionLength;
        private readonly IReadOnlyDictionary<int, bool> branches;
        private readonly AD.Builder builder;
        private readonly AD.Value?[] parameters;
        private readonly AD.Value?[] columns;
        private readonly List<int> usedParameters = [];
        private readonly List<FittingInput> inputs = [];

        // The position of the first equal calculation, so that each becomes one value, however often a function repeats an argument.
        private readonly int[] firstEqual;
        private readonly bool[] isFitted;

        // Whether the derivative engine could calculate the value, also if it depends on no fitted number.
        private readonly bool[] isPlain;
        private readonly AD.Value?[] values;
        private bool hasBranches;

        internal Lowering(FittingProgram program, int expressionLength, IReadOnlyDictionary<int, bool> branches)
        {
            this.program = program;
            this.expressionLength = expressionLength;
            this.branches = branches;
            builder = new AD.Builder(program.Instructions.Length);
            parameters = new AD.Value?[program.Parameters.Count];
            columns = new AD.Value?[program.Variables.Length];
            firstEqual = new int[program.Instructions.Length];
            isFitted = new bool[firstEqual.Length];
            isPlain = new bool[firstEqual.Length];
            values = new AD.Value?[firstEqual.Length];
            InspectCalculations();
        }

        internal LoweredProgram Run()
        {
            var root = Lower(firstEqual.Length - 1);
            return new LoweredProgram(builder.Build(root), [.. inputs], [.. usedParameters]);
        }

        /// <summary>Finds the fitted numbers that the known branches use, unless it meets an unknown branch.</summary>
        internal bool TryFollowBranches(out int openBranch)
        {
            openBranch = -1;
            var isUsed = new bool[parameters.Length];
            if (!hasBranches)
            {
                Array.Fill(isUsed, true);
            }
            else if (!TryFollowBranches(isUsed, out openBranch))
            {
                return false;
            }

            for (var i = 0; i < isUsed.Length; i++)
            {
                if (!isUsed[i])
                    continue;

                parameters[i] = builder.Parameter();
                usedParameters.Add(i);
            }

            return true;
        }

        private bool TryFollowBranches(bool[] isUsed, out int openBranch)
        {
            var pending = new Stack<int>([firstEqual.Length - 1]);
            while (pending.TryPop(out var index))
            {
                var instruction = program.Instructions[index];
                if (instruction.Operation == Operation.Parameter)
                    isUsed[instruction.PayloadIndex] = true;
                if (!isFitted[index])
                    continue;

                var operands = program.GetOperandIndices(index);
                if (instruction.Operation != Operation.If)
                {
                    foreach (var operand in operands)
                        pending.Push(operand);
                    continue;
                }

                openBranch = firstEqual[index];
                if (!branches.TryGetValue(openBranch, out var isTrue))
                    return false;

                pending.Push(operands[isTrue ? 1 : 2]);
            }

            openBranch = -1;
            return true;
        }

        private void InspectCalculations()
        {
            // Only a function that repeats an argument makes the program longer than the expression. Without one, the search
            // for equal calculations would take longer than it saves.
            var positions = firstEqual.Length > expressionLength ? new Dictionary<Calculation, int>(firstEqual.Length) : null;
            Span<int> operands = stackalloc int[3];
            for (var i = 0; i < firstEqual.Length; i++)
            {
                var instruction = program.Instructions[i];
                isFitted[i] = instruction.Operation == Operation.Parameter;
                isPlain[i] = program.Types[i].DType == DType.Float64 && instruction.Operation != Operation.CallExternal;
                operands.Fill(-1);
                var operandIndex = i - 1;
                for (var operand = 0; operand < instruction.Arity; operand++)
                {
                    if (operand < operands.Length)
                        operands[operand] = firstEqual[operandIndex];
                    isFitted[i] |= isFitted[operandIndex];
                    isPlain[i] &= isPlain[operandIndex];
                    operandIndex -= program.Instructions[operandIndex].SubtreeLength;
                }

                hasBranches |= isFitted[i] && instruction.Operation == Operation.If;
                firstEqual[i] = i;
                if (positions is null || instruction.Arity > operands.Length)
                    continue;

                var calculation = new Calculation(instruction.Operation, instruction.PayloadIndex, program.Types[i], operands[0], operands[1], operands[2]);
                if (!positions.TryAdd(calculation, i))
                    firstEqual[i] = positions[calculation];
            }
        }

        private AD.Value Lower(int index)
        {
            ref var value = ref values[firstEqual[index]];
            value ??= LowerNew(index);
            return value.Value;
        }

        private AD.Value LowerNew(int index)
        {
            var instruction = program.Instructions[index];
            if (instruction.Operation == Operation.Parameter)
                return parameters[instruction.PayloadIndex]!.Value;
            if (instruction.Operation == Operation.Constant)
                return builder.Constant(program.GetConstant(instruction));

            if (!isFitted[index] && !isPlain[index])
                return AddInput(index, new FittingInput(VariableIndex: -1, program.CreatePart(index)));
            if (instruction.Operation == Operation.Variable)
                return columns[instruction.PayloadIndex] ??= AddInput(index, new FittingInput(instruction.PayloadIndex, Calculation: null));
            if (instruction.Operation == Operation.If)
                return LowerBranch(index);
            if (instruction.Operation == Operation.CallExternal)
                return LowerCall(index, program.GetFunction(instruction));

            // The last operand stands before the operation, and the others before it.
            var lastIndex = index - 1;
            if (instruction.Operation is Operation.Element or Operation.Segment)
            {
                var firstElement = instruction.GetFirstElement(program.Types[lastIndex].Shape);
                return builder.Take(Lower(lastIndex), firstElement, program.Types[index].Shape.ElementCount);
            }

            var last = LowerOperand(index, lastIndex);
            if (instruction.Arity == 1)
                return builder.Unary(instruction.Operation, last);

            var secondLastIndex = lastIndex - program.Instructions[lastIndex].SubtreeLength;
            var secondLast = LowerOperand(index, secondLastIndex);
            if (instruction.Arity == 2)
                return builder.Binary(instruction.Operation, secondLast, last);

            var condition = LowerOperand(index, secondLastIndex - program.Instructions[secondLastIndex].SubtreeLength);
            return builder.Where(condition, secondLast, last);
        }

        private AD.Value AddInput(int index, FittingInput input)
        {
            inputs.Add(input);
            return builder.Input(program.Types[index].Shape.ElementCount);
        }

        // For the rows of this program, only one branch exists. A reduction needs all of its elements in each row.
        private AD.Value LowerBranch(int index)
        {
            var branchIndex = program.GetOperandIndices(index)[branches[firstEqual[index]] ? 1 : 2];
            var value = Lower(branchIndex);
            var (source, target) = (program.Types[branchIndex].Shape, program.Types[index].Shape);
            return source == target ? value : builder.Expand(value, source, target, isPerRow: true);
        }

        private AD.Value LowerCall(int index, ExternalFunctionVersion function)
        {
            var operands = program.GetOperandIndices(index);
            var shape = program.Types[index].Shape;
            var callInputs = operands.Select((operand, i) => (
                function.Shape is null ? LowerOperand(index, operand) : Lower(operand),
                function.Inputs[i],
                function.Shape is null ? shape : program.Types[operand].Shape));
            return builder.Call(function.Compute, function.Backward!, callInputs, shape);
        }

        /// <summary>Repeats the elements of an operand if the operation calculates element by element with more of them.</summary>
        private AD.Value LowerOperand(int index, int operandIndex)
        {
            var value = Lower(operandIndex);
            var shape = program.Types[index].Shape;
            var operandShape = program.Types[operandIndex].Shape;
            var isConstant = program.Instructions[operandIndex].Operation == Operation.Constant;
            var isReduced = OperationCatalog.GetInfo(program.Instructions[index].Operation).Kind == OperationKind.Reduction;
            return isConstant || isReduced || operandShape.ElementCount == shape.ElementCount ? value : builder.Expand(value, operandShape, shape);
        }

        private readonly record struct Calculation(Operation Operation, int PayloadIndex, ExpressionType Type, int Last, int SecondLast, int ThirdLast);
    }
}

/// <summary>A program of the derivative engine for all rows or some of them.</summary>
/// <param name="Program">The program.</param>
/// <param name="Inputs">Its inputs.</param>
/// <param name="Parameters">The positions of its parameters among those of the expression, in ascending order.</param>
internal sealed record LoweredProgram(AD.Program Program, ValueArray<FittingInput> Inputs, ValueArray<int> Parameters);

/// <summary>One input of the program that fits the numbers of an expression.</summary>
/// <param name="VariableIndex">The position of the column in <see cref="DifferentiableExpression.VariableNames"/> if the input is a column.</param>
/// <param name="Calculation">The calculation of the input, or <see langword="null"/> if it is a column.</param>
internal readonly record struct FittingInput(int VariableIndex, CompiledExpression? Calculation);
