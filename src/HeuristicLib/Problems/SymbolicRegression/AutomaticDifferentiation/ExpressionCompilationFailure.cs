using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.SymbolicRegression;

internal sealed record ExpressionCompilationFailure(ExpressionPoint Point, Operation UnsupportedOperation)
{
    internal Symbol Symbol => Point.Node.Symbol;
}
