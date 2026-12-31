namespace HEAL.HeuristicLib.Numerics.AutomaticDifferentiation;

/// <param name="Operation">The operation, or <see langword="null"/> to repeat the elements of <paramref name="LeftOperand"/> in a larger shape.</param>
/// <param name="LeftOperand">The instruction of the left or only operand, or -1.</param>
/// <param name="RightOperand">The instruction of the right operand, or -1.</param>
/// <param name="PayloadIndex">The index of the input, the parameter, the constant, the pair of shapes, the call or the first taken element, or -1.</param>
/// <param name="VectorPrimalSlot">The first place of the values in one row, or -1 if they depend on no input.</param>
/// <param name="AdjointSlot">The first place of the adjoints in one row, or -1 if the value depends on no parameter.</param>
/// <param name="ElementCount">The number of elements in one row.</param>
/// <param name="Condition">The instruction of the first of three operands, or -1.</param>
internal readonly record struct Instruction(
    Operation? Operation, int LeftOperand, int RightOperand, int PayloadIndex, int VectorPrimalSlot, int AdjointSlot, int ElementCount = 1, int Condition = -1)
{
    internal bool DependsOnInput => Operation == Numerics.Operation.Variable || VectorPrimalSlot >= 0;

    internal bool DependsOnParameter => AdjointSlot >= 0;
}

/// <summary>The shapes of one row before and after its elements are repeated.</summary>
internal readonly record struct Expansion(ArrayShape Source, ArrayShape Target);
