namespace HEAL.HeuristicLib.Numerics.AutomaticDifferentiation;

internal sealed class Program
{
    private readonly Instruction[] instructions;
    private readonly double[] constants;
    private readonly Expansion[] expansions;
    private readonly int[] parameterInstructionIndices;

    internal Program(
        Instruction[] instructions, double[] constants, Expansion[] expansions, ValueArray<ExternalCall> calls,
        int[] parameterInstructionIndices, int inputCount, int vectorPrimalSlotCount, int adjointSlotCount)
    {
        this.instructions = instructions;
        this.constants = constants;
        this.expansions = expansions;
        Calls = calls;
        this.parameterInstructionIndices = parameterInstructionIndices;
        InputCount = inputCount;
        VectorPrimalSlotCount = vectorPrimalSlotCount;
        AdjointSlotCount = adjointSlotCount;
        foreach (ref readonly var instruction in Instructions)
            MaximumElementCount = Math.Max(MaximumElementCount, instruction.ElementCount);
    }

    internal ReadOnlySpan<Instruction> Instructions => instructions;

    internal ReadOnlySpan<double> Constants => constants;

    internal ReadOnlySpan<Expansion> Expansions => expansions;

    /// <summary>The calls of methods of the user.</summary>
    internal ValueArray<ExternalCall> Calls { get; }

    internal ReadOnlySpan<int> ParameterInstructionIndices => parameterInstructionIndices;

    internal int InstructionCount => instructions.Length;

    internal int InputCount { get; }

    internal int ParameterCount => parameterInstructionIndices.Length;

    /// <summary>The number of elements in one row of all values that depend on an input.</summary>
    internal int VectorPrimalSlotCount { get; }

    /// <summary>The number of elements in one row of all values that depend on a parameter.</summary>
    internal int AdjointSlotCount { get; }

    /// <summary>The number of elements in one row of the largest value.</summary>
    internal int MaximumElementCount { get; }

    internal int RootInstructionIndex => instructions.Length - 1;

    internal Execution CreateExecution()
    {
        if (InputCount != 0)
            throw new InvalidOperationException("Input-dependent programs require a bound execution.");

        return CreateExecution([], 1, 1);
    }

    /// <param name="inputColumns">The elements of every input, one row after the other.</param>
    /// <param name="rowCount">The number of rows.</param>
    /// <param name="batchCapacity">The number of rows to calculate at once. Values with several elements per row reduce it.</param>
    internal Execution CreateExecution(ReadOnlySpan<ReadOnlyMemory<double>> inputColumns, int rowCount, int batchCapacity = 256)
    {
        if (inputColumns.Length != InputCount)
            throw new ArgumentException($"Expected {InputCount} input columns but received {inputColumns.Length}.", nameof(inputColumns));

        if (rowCount <= 0)
            throw new ArgumentOutOfRangeException(nameof(rowCount), rowCount, "The row count must be positive.");

        if (batchCapacity <= 0)
            throw new ArgumentOutOfRangeException(nameof(batchCapacity), batchCapacity, "The batch capacity must be positive.");

        foreach (ref readonly var instruction in Instructions)
        {
            if (instruction.Operation != Operation.Variable)
                continue;

            var length = inputColumns[instruction.PayloadIndex].Length;
            var expectedLength = (long)rowCount * instruction.ElementCount;
            if (length != expectedLength)
                throw new ArgumentException($"Input column {instruction.PayloadIndex} has length {length}; expected {expectedLength}.", nameof(inputColumns));
        }

        return new Execution(this, inputColumns, rowCount, Math.Min(rowCount, Math.Max(1, batchCapacity / MaximumElementCount)));
    }
}
