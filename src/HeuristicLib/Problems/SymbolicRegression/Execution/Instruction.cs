using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.SymbolicRegression;

public readonly record struct Instruction(Operation Operation, int Arity, int SubtreeLength, int PayloadIndex = -1)
{
    public static Instruction Variable(int payloadIndex) =>
        new(Operation.Variable, Arity: 0, SubtreeLength: 1, payloadIndex);

    public static Instruction Constant(int payloadIndex) =>
        new(Operation.Constant, Arity: 0, SubtreeLength: 1, payloadIndex);

    public static Instruction Unary(Operation operation, int childSubtreeLength) =>
        new(operation, Arity: 1, SubtreeLength: checked(childSubtreeLength + 1));

    public static Instruction Binary(Operation operation, int leftSubtreeLength, int rightSubtreeLength) =>
        new(operation, Arity: 2, SubtreeLength: checked(leftSubtreeLength + rightSubtreeLength + 1));

    /// <summary>Returns the first element that an element or a segment takes from each row.</summary>
    /// <param name="array">The shape of the array in one row.</param>
    internal int GetFirstElement(ArrayShape array) => PayloadIndex * (array.ElementCount / array[0]);

    /// <summary>Returns the instructions in post-order that calculate the operands of one of them, in the order of the operands.</summary>
    internal static int[] GetOperandIndices(ReadOnlySpan<Instruction> instructions, int index)
    {
        var operands = new int[instructions[index].Arity];
        var operandIndex = index - 1;
        for (var i = operands.Length - 1; i >= 0; i--)
        {
            operands[i] = operandIndex;
            operandIndex -= instructions[operandIndex].SubtreeLength;
        }

        return operands;
    }
}
