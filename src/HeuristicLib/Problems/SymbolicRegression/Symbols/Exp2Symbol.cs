using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>The power 2^x. It writes its instructions itself, because <c>Symbols.Define</c> cannot set the complexity score of the exponential.</summary>
internal sealed record Exp2Symbol() : FunctionSymbol("exp2", arity: 1)
{
    public override double ScoreComplexity(ReadOnlySpan<ComplexityInput> inputs) => Math.Pow(2.0, inputs[0].Score);

    protected override void Emit(IExpressionEmitter emitter)
    {
        emitter.EmitConstant(2.0);
        emitter.EmitChild(0);
        emitter.EmitOperation(Operation.Power);
    }
}
