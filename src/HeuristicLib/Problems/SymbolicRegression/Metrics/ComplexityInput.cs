namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Describes one input of a function to <see cref="FunctionSymbol.ScoreComplexity"/>.</summary>
/// <param name="Score">The complexity score of the input.</param>
/// <param name="Number">The current number if the input is a constant or a parameter, or <see langword="null"/> for any other input.</param>
public readonly record struct ComplexityInput(double Score, double? Number = null);
