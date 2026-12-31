using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>A function that a single operation computes. It has the name of the operation.</summary>
internal sealed record BuiltInFunctionSymbol : FunctionSymbol
{
    private readonly Operation operation;

    internal BuiltInFunctionSymbol(Operation operation)
        : base(OperationCatalog.GetInfo(operation).Name, OperationCatalog.GetInfo(operation).Arity)
    {
        this.operation = operation;
    }

    public bool Equals(BuiltInFunctionSymbol? other) => other is not null && operation == other.operation;

    public override int GetHashCode() => HashCode.Combine(typeof(BuiltInFunctionSymbol), operation);

    public override double ScoreComplexity(ReadOnlySpan<ComplexityInput> inputs)
    {
        switch (operation)
        {
            case Operation.Negate:
                return inputs[0].Score;
            case Operation.Exp or Operation.Expm1
                or Operation.Log or Operation.Log2 or Operation.Log10 or Operation.Log1p
                or Operation.Sin or Operation.Cos or Operation.Tan or Operation.Asin or Operation.Acos or Operation.Atan
                or Operation.Sinh or Operation.Cosh or Operation.Tanh or Operation.Asinh or Operation.Acosh or Operation.Atanh:
                return Math.Pow(2.0, inputs[0].Score);
            case Operation.LogAddExp or Operation.LogAddExp2 or Operation.Atan2:
                return Math.Pow(2.0, inputs[0].Score + inputs[1].Score);
            case Operation.Square:
                return Math.Pow(inputs[0].Score, 2.0);
            case Operation.Sqrt or Operation.Cube or Operation.CubeRoot:
                return Math.Pow(inputs[0].Score, 3.0);
            case Operation.Add or Operation.Subtract:
                return inputs[0].Score + inputs[1].Score;
            case Operation.Multiply or Operation.Divide or Operation.AnalyticQuotient:
                return (1.0 + inputs[0].Score) * (1.0 + inputs[1].Score);
            case Operation.Power or Operation.Root:
                return ScorePowerOrRoot(inputs[0].Score, inputs[1]);
            default:
                return base.ScoreComplexity(inputs);
        }
    }

    protected override void Emit(IExpressionEmitter emitter)
    {
        for (var i = 0; i < Arity; i++)
            emitter.EmitChild(i);

        emitter.EmitOperation(operation);
    }

    private static double ScorePowerOrRoot(double baseScore, ComplexityInput exponent)
    {
        var exponentScore = exponent.Number is double number ? ScoreExponent(number) : 2.0 * exponent.Score;

        // Math.Pow(1.0, PositiveInfinity) is NaN in IEEE 754, so a constant base with a zero exponent must return infinity directly.
        if (double.IsPositiveInfinity(exponentScore) && !double.IsNaN(baseScore))
            return double.PositiveInfinity;

        return Math.Pow(baseScore, exponentScore);
    }

    // A constant exponent or degree counts by its magnitude, and by its reciprocal below one. Zero counts as infinite.
    private static double ScoreExponent(double number)
    {
        var magnitude = Math.Abs(number);
        return Math.Round(magnitude < 1.0 ? 1.0 / magnitude : magnitude);
    }
}
