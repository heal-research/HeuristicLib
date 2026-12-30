using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

// Deliberately not mirroring the folder: a Tests.SymbolicRegression.Metrics namespace would shadow
// the Metrics type for every unqualified reference in the parent test namespace.
namespace HEAL.HeuristicLib.Tests.SymbolicRegression;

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

    // x * x scores (1 + 2) * (1 + 2) = 9, which tells the operations apart.
    [Fact]
    public void Complexity_OfUnaryOperations_FollowsTheirFamily()
    {
        var product = Variable("x") * Variable("x");

        ComplexityOf(product).ShouldBe(9.0);
        ComplexityOf(Sin(product)).ShouldBe(512.0);
        ComplexityOf(Cos(product)).ShouldBe(512.0);
        ComplexityOf(Tan(product)).ShouldBe(512.0);
        ComplexityOf(Tanh(product)).ShouldBe(512.0);
        ComplexityOf(Sigmoid(product)).ShouldBe(512.0);
        ComplexityOf(Square(product)).ShouldBe(81.0);
        ComplexityOf(Cube(product)).ShouldBe(729.0);
        ComplexityOf(CubeRoot(product)).ShouldBe(729.0);
        ComplexityOf(Abs(product)).ShouldBe(10.0);
    }

    [Fact]
    public void Complexity_OfTheAnalyticQuotient_IsThatOfADivision()
    {
        ComplexityOf(AnalyticQuotient(Variable("x"), Constant(1.0))).ShouldBe(6.0);
    }

    // x + 1 scores 3. A constant exponent uses its magnitude, a fraction its reciprocal, and both round to the nearest
    // integer, halves to even: 3, |-3|, 1 / 0.5 and 2.5.
    [Theory]
    [InlineData(3.0, 27.0)]
    [InlineData(-3.0, 27.0)]
    [InlineData(0.5, 9.0)]
    [InlineData(2.5, 9.0)]
    [InlineData(1.0, 3.0)]
    [InlineData(0.0, double.PositiveInfinity)]
    public void Complexity_OfPowersAndRoots_UsesAConstantExponent(double exponent, double expected)
    {
        var operand = Variable("x") + Constant(1.0);

        ComplexityOf(Power(operand, Constant(exponent))).ShouldBe(expected);
        ComplexityOf(Power(operand, FixedConstant(exponent))).ShouldBe(expected);
        ComplexityOf(Root(operand, Constant(exponent))).ShouldBe(expected);
    }

    // A constant base scores 1, and Math.Pow(1, +Inf) is NaN in IEEE 754, so zero exponents must still score +Infinity.
    [Fact]
    public void Complexity_OfConstantBaseWithZeroExponent_IsPositiveInfinity()
    {
        ComplexityOf(Power(Constant(2.0), Constant(0.0))).ShouldBe(double.PositiveInfinity);
        ComplexityOf(Root(Constant(2.0), Constant(0.0))).ShouldBe(double.PositiveInfinity);
    }

    // Any other exponent of score E gives C^(2E): here 3^(2 * 2).
    [Fact]
    public void Complexity_OfPowersAndRoots_UsesTheScoreOfAVariableExponent()
    {
        var operand = Variable("x") + Constant(1.0);

        ComplexityOf(Power(operand, Variable("y"))).ShouldBe(81.0);
        ComplexityOf(Root(operand, Variable("y"))).ShouldBe(81.0);
    }

    private static double ComplexityOf(ExpressionDraft expression)
    {
        return ExpressionMetrics.Complexity.Evaluate(expression.Build());
    }
}
