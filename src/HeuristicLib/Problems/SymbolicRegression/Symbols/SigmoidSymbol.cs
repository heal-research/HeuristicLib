using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>The logistic function 1 / (1 + exp(-x)), an example of a function that writes its instructions itself.</summary>
internal sealed record SigmoidSymbol() : FunctionSymbol("sigmoid", arity: 1)
{
    public override double ScoreComplexity(ReadOnlySpan<ComplexityInput> inputs) => Math.Pow(2.0, inputs[0].Score);

    protected override void Emit(IExpressionEmitter emitter)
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
