using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <param name="Symbol">The symbol that emitted the operation.</param>
/// <param name="UnsupportedOperation">The operation, which has no derivative although a fitted number influences its operands.</param>
internal sealed record ExpressionCompilationFailure(Symbol Symbol, Operation UnsupportedOperation);
