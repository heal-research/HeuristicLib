using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.SymbolicRegression;

internal sealed record ExpressionCompilationFailure(Symbol Symbol, Operation UnsupportedOperation);
