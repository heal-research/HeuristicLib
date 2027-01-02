using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>A compiled expression in which <see cref="Operation.Parameter"/> reads the numbers to be fitted.</summary>
/// <param name="instructions">The instructions in the order of <see cref="CompiledExpression.InstructionsInPostOrder"/>.</param>
/// <param name="types">The type of the value of each instruction.</param>
/// <param name="constants">The numbers to which the instructions refer.</param>
/// <param name="variables">The columns to which the instructions refer.</param>
/// <param name="schema">The schema with which the expression was compiled.</param>
/// <param name="functions">The methods of the user to which the instructions refer.</param>
/// <param name="parameters">The fitted numbers in the order of their first use.</param>
internal sealed class FittingProgram(
    Instruction[] instructions, ValueArray<ExpressionType> types, double[] constants, VariableReference[] variables, DataSchema schema,
    ValueArray<ExternalFunctionVersion> functions, ValueArray<ExpressionParameter<double>> parameters)
{
    internal ReadOnlySpan<Instruction> Instructions => instructions;

    internal ReadOnlySpan<ExpressionType> Types => types.AsSpan();

    internal ValueArray<ExpressionParameter<double>> Parameters => parameters;

    internal ReadOnlySpan<VariableReference> Variables => variables;

    internal ImmutableArray<string> VariableNames => [.. variables.Select(variable => variable.Name)];

    /// <summary>Returns the used columns of a table that matches the schema.</summary>
    internal Series[] SelectColumns(DataFrame data)
    {
        var columns = new Series[variables.Length];
        for (var i = 0; i < columns.Length; i++)
            columns[i] = schema[variables[i].Name].SelectFrom(data);

        return columns;
    }

    internal double GetConstant(Instruction instruction) => constants[instruction.PayloadIndex];

    /// <summary>Returns the method that an instruction calls.</summary>
    internal ExternalFunctionVersion GetFunction(Instruction instruction) => functions[instruction.PayloadIndex];

    /// <summary>Returns the instructions that calculate the operands, in their order.</summary>
    internal int[] GetOperandIndices(int index) => Instruction.GetOperandIndices(instructions, index);

    /// <summary>Returns the calculation of one instruction and its operands, which contain no fitted number, as <see cref="double"/> values.</summary>
    internal CompiledExpression CreatePart(int rootIndex)
    {
        var length = instructions[rootIndex].SubtreeLength;
        var start = rootIndex - length + 1;
        List<Instruction> partInstructions = [.. instructions.AsSpan(start, length)];
        List<ExpressionType> partTypes = [.. types.AsSpan().Slice(start, length)];
        if (types[rootIndex].DType != DType.Float64)
        {
            partInstructions.Add(Instruction.Unary(Operation.ToFloat64, length));
            partTypes.Add(new ExpressionType(DType.Float64, types[rootIndex].Shape));
        }

        Instruction[] program = [.. partInstructions];
        var typedProgram = TypedProgram.Create(program, [.. partTypes], functions);
        return CompiledExpression.FromOwnedArrays(program, constants, variables, schema, typedProgram, functions);
    }
}
