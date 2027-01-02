using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>What the instructions of a <see cref="FittingProgram"/> have to do with each other, for all rows.</summary>
internal sealed class FittingStructure
{
    // The fitted numbers that the program uses more than once, if it has switches on several columns.
    private readonly HashSet<int>? repeatedNumbers;
    private int lastSwitchColumn;
    private bool hasSwitchesOnSeveralColumns;

    /// <param name="program">The program.</param>
    /// <param name="expressionLength">The number of nodes of the expression.</param>
    internal FittingStructure(FittingProgram program, int expressionLength)
    {
        Program = program;
        FirstEqual = new int[program.Instructions.Length];
        IsFitted = new bool[FirstEqual.Length];
        IsPlain = new bool[FirstEqual.Length];
        Inspect(expressionLength);
        if (hasSwitchesOnSeveralColumns)
            repeatedNumbers = FindRepeatedNumbers();
    }

    internal FittingProgram Program { get; }

    /// <summary>
    /// The position of the first equal calculation, so that each becomes one value, however often a function repeats an argument.
    /// </summary>
    internal int[] FirstEqual { get; }

    /// <summary>Whether the value depends on a fitted number.</summary>
    internal bool[] IsFitted { get; }

    /// <summary>Whether the derivative engine could calculate the value, also if it depends on no fitted number.</summary>
    internal bool[] IsPlain { get; }

    /// <summary>Whether rows can take different branches that contain fitted numbers.</summary>
    internal bool HasBranches { get; private set; }

    /// <summary>Whether a switch chooses between fitted numbers, so that each row uses only some of them.</summary>
    internal bool HasFittedSwitch { get; private set; }

    /// <summary>
    /// Whether an instruction chooses between fitted numbers, without a calculation, so that all rows can share a program. For a
    /// single column, groups of rows are faster. For several, there would be a group for each combination of their categories. A number
    /// that the formula uses again stays in the groups, because only there the program adds up its derivatives in a row.
    /// </summary>
    internal bool IsNumberChoice(int index)
    {
        var instruction = Program.Instructions[index];
        if (repeatedNumbers is null || instruction.Operation != Operation.Switch)
            return false;

        // A fitted number is a single instruction, so the values stand directly before the operation.
        foreach (var value in Program.Instructions.Slice(index - instruction.Arity + 1, instruction.Arity - 1))
        {
            if (value.Operation != Operation.Parameter || repeatedNumbers.Contains(value.PayloadIndex))
                return false;
        }

        return true;
    }

    private HashSet<int> FindRepeatedNumbers()
    {
        var used = new HashSet<int>();
        var repeated = new HashSet<int>();
        foreach (var instruction in Program.Instructions)
        {
            if (instruction.Operation == Operation.Parameter && !used.Add(instruction.PayloadIndex))
                repeated.Add(instruction.PayloadIndex);
        }

        return repeated;
    }

    private void Inspect(int expressionLength)
    {
        // Only a function that repeats an argument makes the program longer than the expression. Without one, the search
        // for equal calculations would take longer than it saves.
        var positions = FirstEqual.Length > expressionLength ? new Dictionary<Calculation, int>(FirstEqual.Length) : null;
        Span<int> operands = stackalloc int[3];
        for (var i = 0; i < FirstEqual.Length; i++)
        {
            var instruction = Program.Instructions[i];
            IsFitted[i] = instruction.Operation == Operation.Parameter;
            IsPlain[i] = Program.Types[i].DType == DType.Float64 && instruction.Operation != Operation.CallExternal;
            operands.Fill(-1);
            var operandIndex = i - 1;
            for (var operand = 0; operand < instruction.Arity; operand++)
            {
                if (operand < operands.Length)
                    operands[operand] = FirstEqual[operandIndex];
                IsFitted[i] |= IsFitted[operandIndex];
                IsPlain[i] &= IsPlain[operandIndex];
                operandIndex -= Program.Instructions[operandIndex].SubtreeLength;
            }

            if (IsFitted[i] && instruction.Operation == Operation.Switch)
            {
                // The choice comes first, and it starts with its column.
                var column = Program.Instructions[i - instruction.SubtreeLength + 1].PayloadIndex;
                hasSwitchesOnSeveralColumns |= HasFittedSwitch && column != lastSwitchColumn;
                lastSwitchColumn = column;
                HasFittedSwitch = true;
            }

            HasBranches |= IsFitted[i] && instruction.Operation is Operation.If or Operation.Switch;
            FirstEqual[i] = i;
            if (positions is null || instruction.Arity > operands.Length)
                continue;

            var calculation = new Calculation(instruction.Operation, instruction.PayloadIndex, Program.Types[i], operands[0], operands[1], operands[2]);
            if (!positions.TryAdd(calculation, i))
                FirstEqual[i] = positions[calculation];
        }
    }

    private readonly record struct Calculation(Operation Operation, int PayloadIndex, ExpressionType Type, int Last, int SecondLast, int ThirdLast);
}
