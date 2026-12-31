using HEAL.HeuristicLib.Numerics;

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
/// <para>
/// A variable scores 2 and a number 1. Every function scores itself by <see cref="FunctionSymbol.ScoreComplexity"/>. A
/// symbol with stored data and children scores 1 plus the scores of the children.
/// </para>
/// <para>
/// The scores are those of HeuristicLab, which adapt Kommenda et al. (2015), Complexity Measures for Multi-Objective
/// Symbolic Regression, EUROCAST 2015. HeuristicLab defines none for the hyperbolic tangent and the sigmoid, which score
/// like the sine, for the cube and the cube root, which score the cube of their operand's score, for the analytic
/// quotient, which scores like a division, and for any other operation, which scores 1 plus the scores of its operands.
/// </para>
/// </remarks>
public sealed class ExpressionComplexityMetric : IExpressionMetric
{
    public ObjectiveDirection Direction => ObjectiveDirection.Minimize;

    public double Evaluate(ExpressionTree expression)
    {
        return Evaluate(expression.Root, expression).Score;
    }

    private static ComplexityInput Evaluate(ExpressionNode node, ExpressionTree expression)
    {
        if (node.Symbol is FunctionSymbol function)
            return new ComplexityInput(EvaluateFunction(function, node, expression));
        if (node.Symbol is VariableSymbol)
            return new ComplexityInput(2.0);

        // A lambda would allocate for every node, also for one without children.
        var score = 1.0;
        for (var i = 0; i < node.Arity; i++)
            score += Evaluate(node.GetChild(i), expression).Score;

        return new ComplexityInput(score, expression.GetNumber(node));
    }

    private static double EvaluateFunction(FunctionSymbol function, ExpressionNode node, ExpressionTree expression)
    {
        Span<ComplexityInput> inputs = StackAllocation.Fits<ComplexityInput>(function.Arity)
            ? stackalloc ComplexityInput[function.Arity]
            : new ComplexityInput[function.Arity];
        for (var i = 0; i < inputs.Length; i++)
            inputs[i] = Evaluate(node.GetChild(i), expression);

        return function.ScoreComplexity(inputs);
    }
}
