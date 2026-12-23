using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.SymbolicRegression.Legacy;

public abstract record SymbolicExpressionTreeManipulator : SingleCandidateMutator<SymbolicExpressionTree, SymbolicExpressionTreeSearchSpace>
{
    public abstract SymbolicExpressionTree Mutate(SymbolicExpressionTree parent, IRandomNumberGenerator random, SymbolicExpressionTreeSearchSpace searchSpace);

    public sealed override SymbolicExpressionTree MutateCandidate(SymbolicExpressionTree parent, IRandomNumberGenerator random, SymbolicExpressionTreeSearchSpace searchSpace) =>
        Mutate(parent, random, searchSpace);
}
