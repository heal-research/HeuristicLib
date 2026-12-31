namespace HEAL.HeuristicLib.Numerics.AutomaticDifferentiation;

/// <summary>A call of a method of the user, which calculates many rows at once.</summary>
/// <param name="Compute">Takes the inputs and the result.</param>
/// <param name="Backward">
/// Takes the inputs, the result, the adjoints of the result and one destination for each input of type
/// <see cref="DType.Float64"/>.
/// </param>
/// <param name="Inputs">The inputs.</param>
/// <param name="Shape">The shape of the result in one row.</param>
internal sealed record ExternalCall(RowCalculation Compute, RowCalculation Backward, ValueArray<ExternalInput> Inputs, ArrayShape Shape);

/// <param name="Instruction">The instruction that calculates the input as <see cref="double"/> values.</param>
/// <param name="DType">The element type that the method takes.</param>
/// <param name="Shape">The shape of the input in one row.</param>
internal readonly record struct ExternalInput(int Instruction, DType DType, ArrayShape Shape);
