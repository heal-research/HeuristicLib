using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.SymbolicRegression.Legacy;

public abstract record SymbolicExpressionTreeCreator
    : SingleCandidateCreator<SymbolicExpressionTree, SymbolicExpressionTreeSearchSpace>;
