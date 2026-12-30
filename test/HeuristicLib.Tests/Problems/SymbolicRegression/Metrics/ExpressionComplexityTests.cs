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
        ComplexityOf(Variable("x") - Parameter(1.0)).ShouldBe(3.0);
        ComplexityOf(Variable("x") / Parameter(1.0)).ShouldBe(6.0);
        ComplexityOf(Exp(Variable("x"))).ShouldBe(4.0);
        ComplexityOf(Log(Variable("x"))).ShouldBe(4.0);
        ComplexityOf(Sqrt(Variable("x"))).ShouldBe(8.0);
    }

    [Fact]
    public void Complexity_GrowsWithTheComplexityOfTheOperand()
    {
        // x + 1 counts 3, which tells 2^3 for the exponential and logarithm from 3^2. The square root gives 3^3.
        ComplexityOf(Exp(Variable("x") + Parameter(1.0))).ShouldBe(8.0);
        ComplexityOf(Log(Variable("x") + Parameter(1.0))).ShouldBe(8.0);
        ComplexityOf(Sqrt(Variable("x") + Parameter(1.0))).ShouldBe(27.0);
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
        ComplexityOf(AnalyticQuotient(Variable("x"), Parameter(1.0))).ShouldBe(6.0);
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
        var operand = Variable("x") + Parameter(1.0);

        ComplexityOf(Power(operand, Parameter(exponent))).ShouldBe(expected);
        ComplexityOf(Power(operand, Constant(exponent))).ShouldBe(expected);
        ComplexityOf(Root(operand, Parameter(exponent))).ShouldBe(expected);
    }

    // A constant base scores 1, and Math.Pow(1, +Inf) is NaN in IEEE 754, so zero exponents must still score +Infinity.
    [Fact]
    public void Complexity_OfConstantBaseWithZeroExponent_IsPositiveInfinity()
    {
        ComplexityOf(Power(Parameter(2.0), Parameter(0.0))).ShouldBe(double.PositiveInfinity);
        ComplexityOf(Root(Parameter(2.0), Parameter(0.0))).ShouldBe(double.PositiveInfinity);
    }

    // Any other exponent of score E gives C^(2E): here 3^(2 * 2).
    [Fact]
    public void Complexity_OfPowersAndRoots_UsesTheScoreOfAVariableExponent()
    {
        var operand = Variable("x") + Parameter(1.0);

        ComplexityOf(Power(operand, Variable("y"))).ShouldBe(81.0);
        ComplexityOf(Root(operand, Variable("y"))).ShouldBe(81.0);
    }

    // x + 1 scores 3 and y scores 2. Every operation of the library is listed, so that a changed symbol cannot fall back
    // to the score of an unknown operation, which is 1 plus the scores of its operands: 4 with one operand, 6 with two.
    [Theory]
    [InlineData("+", 5.0)]
    [InlineData("-", 5.0)]
    [InlineData("*", 12.0)]
    [InlineData("/", 12.0)]
    [InlineData("negate", 3.0)]
    [InlineData("exp", 8.0)]
    [InlineData("log", 8.0)]
    [InlineData("sqrt", 27.0)]
    [InlineData("sin", 8.0)]
    [InlineData("cos", 8.0)]
    [InlineData("tan", 8.0)]
    [InlineData("tanh", 8.0)]
    [InlineData("abs", 4.0)]
    [InlineData("square", 9.0)]
    [InlineData("cube", 27.0)]
    [InlineData("cbrt", 27.0)]
    [InlineData("pow", 81.0)]
    [InlineData("root", 81.0)]
    [InlineData("aq", 12.0)]
    [InlineData("sigmoid", 8.0)]
    public void Complexity_OfEveryOperation_IsFixed(string operation, double expected)
    {
        var symbol = Symbols.ExtendedOperations.Single(symbol => symbol.Name == operation);
        var operand = Variable("x") + Constant(1.0);

        ComplexityOf(Apply(symbol, symbol.Arity == 1 ? [operand] : [operand, Variable("y")])).ShouldBe(expected);
    }

    private static double ComplexityOf(ExpressionDraft expression)
    {
        return ExpressionMetrics.Complexity.Evaluate(expression.Build());
    }
}
