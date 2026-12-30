namespace HEAL.HeuristicLib.SymbolicRegression;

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
        return expression.TraversePreOrder().Count(static node => node.Symbol is VariableSymbol);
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
        return Evaluate(expression.Root, expression);
    }

    private static double Evaluate(ExpressionNode node, ExpressionTree expression)
    {
        if (node.Arity == 0)
            return node.Symbol is VariableSymbol ? 2.0 : 1.0;
        if (node.Symbol is SigmoidSymbol)
            return Math.Pow(2.0, EvaluateChild(0));

        // A function of the user counts like any other operation, also if it has the name of a built-in one.
        return (node.Symbol as BuiltInFunctionSymbol)?.Function switch
        {
            BuiltInFunction.Negation =>
                EvaluateChild(0),
            BuiltInFunction.Exponential or BuiltInFunction.Logarithm or BuiltInFunction.Sine or BuiltInFunction.Cosine
                or BuiltInFunction.Tangent or BuiltInFunction.HyperbolicTangent =>
                Math.Pow(2.0, EvaluateChild(0)),
            BuiltInFunction.Square =>
                Math.Pow(EvaluateChild(0), 2.0),
            BuiltInFunction.SquareRoot or BuiltInFunction.Cube or BuiltInFunction.CubeRoot =>
                Math.Pow(EvaluateChild(0), 3.0),
            BuiltInFunction.Addition or BuiltInFunction.Subtraction =>
                EvaluateChild(0) + EvaluateChild(1),
            BuiltInFunction.Multiplication or BuiltInFunction.Division or BuiltInFunction.AnalyticQuotient =>
                (1.0 + EvaluateChild(0)) * (1.0 + EvaluateChild(1)),
            BuiltInFunction.Power or BuiltInFunction.Root =>
                EvaluatePowerOrRoot(EvaluateChild(0), EvaluateExponent(node.GetChild(1), expression)),
            _ => Enumerable.Range(0, node.Arity).Aggregate(1.0, (complexity, index) => complexity + EvaluateChild(index))
        };

        double EvaluateChild(int index) => Evaluate(node.GetChild(index), expression);
    }

    private static double EvaluatePowerOrRoot(double baseComplexity, double exponentComplexity)
    {
        // Math.Pow(1.0, PositiveInfinity) is NaN in IEEE 754, so a constant base with a zero exponent must return infinity directly.
        if (double.IsPositiveInfinity(exponentComplexity) && !double.IsNaN(baseComplexity))
            return double.PositiveInfinity;

        return Math.Pow(baseComplexity, exponentComplexity);
    }

    // A constant exponent or degree counts by its magnitude, and by its reciprocal below one. Zero counts as infinite.
    private static double EvaluateExponent(ExpressionNode exponent, ExpressionTree expression)
    {
        if (expression.GetNumber(exponent) is not double value)
            return 2.0 * Evaluate(exponent, expression);

        var magnitude = Math.Abs(value);
        return Math.Round(magnitude < 1.0 ? 1.0 / magnitude : magnitude);
    }
}
