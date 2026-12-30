using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>The logistic function 1 / (1 + exp(-x)), an example of a function that writes its instructions itself.</summary>
internal sealed record SigmoidSymbol() : FunctionSymbol("sigmoid", arity: 1)
{
    internal override void EmitNode(ExpressionNode node, ISymbolEmitter emitter)
    {
        emitter.EmitConstant(1.0);
        emitter.EmitConstant(1.0);
        emitter.EmitChild(0);
        emitter.EmitOperation(Operation.Negate);
        emitter.EmitOperation(Operation.Exp);
        emitter.EmitOperation(Operation.Add);
        emitter.EmitOperation(Operation.Divide);
    }
}
