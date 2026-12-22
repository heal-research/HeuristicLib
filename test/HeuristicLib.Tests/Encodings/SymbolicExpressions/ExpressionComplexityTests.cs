using static HEAL.HeuristicLib.Encodings.SymbolicExpressions.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.Genotypes.SymbolicExpressions;

public sealed class ExpressionComplexityTests
{
    [Fact]
    public void Complexity_WeighsEachOperationByItsRule()
    {
        // A constant counts 1 and a variable 2, so the division gives (2 + 1) * (1 + 1).
        ComplexityOf(Negate(Variable("x"))).ShouldBe(2.0);
        ComplexityOf(Variable("x") - Constant(1.0)).ShouldBe(3.0);
        ComplexityOf(Variable("x") / Constant(1.0)).ShouldBe(6.0);
        ComplexityOf(Exp(Variable("x"))).ShouldBe(4.0);
        ComplexityOf(Log(Variable("x"))).ShouldBe(4.0);
        ComplexityOf(Sqrt(Variable("x"))).ShouldBe(8.0);
    }

    [Fact]
    public void Complexity_GrowsWithTheComplexityOfTheOperand()
    {
        // x + 1 counts 3, which tells 2^3 for the exponential and logarithm from 3^2. The square root gives 3^3.
        ComplexityOf(Exp(Variable("x") + Constant(1.0))).ShouldBe(8.0);
        ComplexityOf(Log(Variable("x") + Constant(1.0))).ShouldBe(8.0);
        ComplexityOf(Sqrt(Variable("x") + Constant(1.0))).ShouldBe(27.0);
    }

    private static double ComplexityOf(ExpressionDraft expression)
    {
        return ExpressionMetrics.Complexity.Evaluate(expression.Build());
    }
}
