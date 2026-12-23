using HEAL.HeuristicLib.Objectives;

namespace HEAL.HeuristicLib.Encodings.SymbolicExpressions;

public static class ExpressionMetrics
{
    public static IExpressionMetric Length { get; } = new ExpressionLengthMetric();
    public static IExpressionMetric VariableCount { get; } = new ExpressionVariableCountMetric();
    public static IExpressionMetric Complexity { get; } = new ExpressionComplexityMetric();
}

public sealed class ExpressionLengthMetric : IExpressionMetric
{
    public ObjectiveDirection Direction => ObjectiveDirection.Minimize;

    public double Evaluate(ExpressionTree expression)
    {
        return expression.Length;
    }
}

public sealed class ExpressionVariableCountMetric : IExpressionMetric
{
    public ObjectiveDirection Direction => ObjectiveDirection.Minimize;

    public double Evaluate(ExpressionTree expression)
    {
        return expression.TraversePreOrder().Count(static node => node is VariableExpressionNode);
    }
}

/// <summary>Scores an expression recursively, so that nested nonlinear operations score far above simple ones.</summary>
/// <remarks>
/// The scores are those of HeuristicLab, which adapt Kommenda et al. (2015), Complexity Measures for Multi-Objective
/// Symbolic Regression, EUROCAST 2015. HeuristicLab defines none for the hyperbolic tangent and the sigmoid, which score
/// like the sine, for the cube and the cube root, which score the cube of their operand's score, for the analytic
/// quotient, which scores like a division, and for any other operation, which scores 1 plus the scores of its operands.
/// </remarks>
public sealed class ExpressionComplexityMetric : IExpressionMetric
{
    public ObjectiveDirection Direction => ObjectiveDirection.Minimize;

    public double Evaluate(ExpressionTree expression)
    {
        return Evaluate(expression.Root);
    }

    private static double Evaluate(ExpressionNode node)
    {
        return node switch
        {
            VariableExpressionNode => 2.0,
            TerminalExpressionNode => 1.0,
            UnaryExpressionNode { Symbol: NegationSymbol } unary =>
                Evaluate(unary.Operand),
            UnaryExpressionNode { Symbol: ExponentialSymbol or LogarithmSymbol or SineSymbol or CosineSymbol or TangentSymbol or HyperbolicTangentSymbol or SigmoidSymbol } unary =>
                Math.Pow(2.0, Evaluate(unary.Operand)),
            UnaryExpressionNode { Symbol: SquareSymbol } unary =>
                Math.Pow(Evaluate(unary.Operand), 2.0),
            UnaryExpressionNode { Symbol: SquareRootSymbol or CubeSymbol or CubeRootSymbol } unary =>
                Math.Pow(Evaluate(unary.Operand), 3.0),
            BinaryExpressionNode { Symbol: AdditionSymbol or SubtractionSymbol } binary =>
                Evaluate(binary.Left) + Evaluate(binary.Right),
            BinaryExpressionNode { Symbol: MultiplicationSymbol or DivisionSymbol or AnalyticQuotientSymbol } binary =>
                (1.0 + Evaluate(binary.Left)) * (1.0 + Evaluate(binary.Right)),
            BinaryExpressionNode { Symbol: PowerSymbol or RootSymbol } binary =>
                EvaluatePowerOrRoot(binary),
            OperationExpressionNode operation =>
                EvaluateGenericOperation(operation),
            _ => throw new NotSupportedException(
                $"Expression complexity is not defined for node type '{node.GetType().Name}'.")
        };
    }

    private static double EvaluatePowerOrRoot(BinaryExpressionNode binary)
    {
        var baseComplexity = Evaluate(binary.Left);
        var exponentComplexity = EvaluateExponent(binary.Right);

        // Math.Pow(1.0, PositiveInfinity) is NaN in IEEE 754, so a constant base with a zero exponent must return infinity directly.
        if (double.IsPositiveInfinity(exponentComplexity) && !double.IsNaN(baseComplexity))
            return double.PositiveInfinity;

        return Math.Pow(baseComplexity, exponentComplexity);
    }

    // A constant exponent or degree counts by its magnitude, and by its reciprocal below one. Zero counts as infinite.
    private static double EvaluateExponent(ExpressionNode exponent)
    {
        if (exponent is not NumericConstantExpressionNode constant)
            return 2.0 * Evaluate(exponent);

        var magnitude = Math.Abs(constant.Value);
        return Math.Round(magnitude < 1.0 ? 1.0 / magnitude : magnitude);
    }

    private static double EvaluateGenericOperation(OperationExpressionNode operation)
    {
        var complexity = 1.0;
        for (var i = 0; i < operation.Arity; i++)
            complexity += Evaluate(operation.GetChild(i));

        return complexity;
    }
}
