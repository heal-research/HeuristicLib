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

    /// <summary>Lowers a program for rows that all take the same branches.</summary>
    /// <param name="structure">The program.</param>
    /// <param name="branches">
    /// The position of the branch that the rows take, for each known choice. This is the instruction that calculates the condition
    /// of <see cref="Operation.If"/> or the first operand of <see cref="Operation.Switch"/>.
    /// </param>
    /// <param name="lowered">The result, if every branch that the calculation needs is known.</param>
    /// <param name="openChoice">Otherwise an unknown choice.</param>
    internal static bool TryLower(
        FittingStructure structure, IReadOnlyDictionary<int, int> branches,
        [NotNullWhen(true)] out LoweredProgram? lowered, out int openChoice)
    {
        var lowering = new Lowering(structure, branches);
        lowered = lowering.TryFollowBranches(out openChoice) ? lowering.Run() : null;
        return lowered is not null;
    }

    private sealed class Lowering
    {
        private readonly FittingProgram program;
        private readonly FittingStructure structure;
        private readonly IReadOnlyDictionary<int, int> branches;
        private readonly AD.Builder builder;
        private readonly AD.Value?[] parameters;
        private readonly AD.Value?[] columns;
        private readonly List<int> usedParameters = [];
        private readonly List<FittingInput> inputs = [];
        private readonly AD.Value?[] values;

        internal Lowering(FittingStructure structure, IReadOnlyDictionary<int, int> branches)
        {
            this.structure = structure;
            this.branches = branches;
            program = structure.Program;
            // Rows with the same branches need only a small part of a long program.
            builder = new AD.Builder(structure.HasBranches ? 0 : program.Instructions.Length);
            parameters = new AD.Value?[program.Parameters.Count];
            columns = new AD.Value?[program.Variables.Length];
            values = new AD.Value?[program.Instructions.Length];
        }

        internal LoweredProgram Run()
        {
            var root = Lower(values.Length - 1);
            return new LoweredProgram(builder.Build(root), [.. inputs], [.. usedParameters]);
        }

        /// <summary>Finds the fitted numbers that the known branches use, unless it meets an unknown choice.</summary>
        internal bool TryFollowBranches(out int openChoice)
        {
            openChoice = -1;
            var isUsed = new bool[parameters.Length];
            if (!structure.HasBranches)
            {
                Array.Fill(isUsed, true);
            }
            else if (!TryFollowBranches(isUsed, out openChoice))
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

        private bool TryFollowBranches(bool[] isUsed, out int openChoice)
        {
            var pending = new Stack<int>([values.Length - 1]);
            while (pending.TryPop(out var index))
            {
                var instruction = program.Instructions[index];
                if (instruction.Operation == Operation.Parameter)
                    isUsed[instruction.PayloadIndex] = true;
                if (!structure.IsFitted[index] || structure.IsNumberChoice(index))
                    continue;

                var operands = program.GetOperandIndices(index);
                if (instruction.Operation is not (Operation.If or Operation.Switch))
                {
                    foreach (var operand in operands)
                        pending.Push(operand);
                    continue;
                }

                openChoice = structure.FirstEqual[operands[0]];
                if (!branches.TryGetValue(openChoice, out var branch))
                    return false;

                pending.Push(operands[1 + branch]);
            }

            openChoice = -1;
            return true;
        }

        private AD.Value Lower(int index)
        {
            ref var value = ref values[structure.FirstEqual[index]];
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

            if (!structure.IsFitted[index] && !structure.IsPlain[index])
                return AddInput(index, new FittingInput(VariableIndex: -1, program.CreatePart(index)));
            if (instruction.Operation == Operation.Variable)
                return columns[instruction.PayloadIndex] ??= AddInput(index, new FittingInput(instruction.PayloadIndex, Calculation: null));
            // The derivative by what is added to the chosen number is the derivative by this number, in each row.
            if (structure.IsNumberChoice(index))
                return builder.Add(AddInput(index, new FittingInput(VariableIndex: -1, Calculation: null, index)), builder.Parameter());
            if (instruction.Operation is Operation.If or Operation.Switch)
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
            var operands = program.GetOperandIndices(index);
            var branchIndex = operands[1 + branches[structure.FirstEqual[operands[0]]]];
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
    }
}

/// <summary>A program of the derivative engine for all rows or some of them.</summary>
/// <param name="Program">The program.</param>
/// <param name="Inputs">Its inputs.</param>
/// <param name="Parameters">
/// The positions of its parameters among those of the expression, in ascending order. One more follows in the program for each
/// input that is a chosen number, in the order of these inputs.
/// </param>
internal sealed record LoweredProgram(AD.Program Program, ValueArray<FittingInput> Inputs, ValueArray<int> Parameters);

/// <summary>One input of the program that fits the numbers of an expression.</summary>
/// <param name="VariableIndex">The position of the column in <see cref="DifferentiableExpression.VariableNames"/> if the input is a column.</param>
/// <param name="Calculation">The calculation of the input, or <see langword="null"/> if it is a column or a chosen number.</param>
/// <param name="ChoiceIndex">The instruction that chooses one of the fitted numbers for each row, if the input is its result.</param>
internal readonly record struct FittingInput(int VariableIndex, CompiledExpression? Calculation, int ChoiceIndex = -1);
