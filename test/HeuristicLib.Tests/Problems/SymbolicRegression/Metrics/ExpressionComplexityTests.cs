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
    // to the score of an unknown operation, which is 1 plus the scores of its operands: 4 with one operand, 6 with two. The last ones have this score on purpose.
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
    [InlineData("exp2", 8.0)]
    [InlineData("expm1", 8.0)]
    [InlineData("log2", 8.0)]
    [InlineData("log10", 8.0)]
    [InlineData("log1p", 8.0)]
    [InlineData("logAddExp", 32.0)]
    [InlineData("logAddExp2", 32.0)]
    [InlineData("asin", 8.0)]
    [InlineData("acos", 8.0)]
    [InlineData("atan", 8.0)]
    [InlineData("atan2", 32.0)]
    [InlineData("sinh", 8.0)]
    [InlineData("cosh", 8.0)]
    [InlineData("asinh", 8.0)]
    [InlineData("acosh", 8.0)]
    [InlineData("atanh", 8.0)]
    [InlineData("reciprocal", 4.0)]
    [InlineData("sign", 4.0)]
    [InlineData("floorDivide", 6.0)]
    [InlineData("remainder", 6.0)]
    [InlineData("fMod", 6.0)]
    [InlineData("minimum", 6.0)]
    [InlineData("maximum", 6.0)]
    [InlineData("clip", 8.0)]
    [InlineData("hypot", 6.0)]
    [InlineData("degrees", 4.0)]
    [InlineData("radians", 4.0)]
    [InlineData("floor", 4.0)]
    [InlineData("ceil", 4.0)]
    [InlineData("trunc", 4.0)]
    [InlineData("round", 4.0)]
    public void Complexity_OfEveryOperation_IsFixed(string operation, double expected)
    {
        var symbol = Symbols.NumericOperations.Single(symbol => symbol.Name == operation);
        ExpressionDraft[] operands = [Variable("x") + Constant(1.0), Variable("y"), Variable("z")];

        ComplexityOf(Apply(symbol, operands[..symbol.Arity])).ShouldBe(expected);
    }

    // A function sees the current number of a constant or parameter, also of a shared one, and the score of every input:
    // a variable 2, a number 1, a truth value 1 and x + 1 together 3.
    [Fact]
    public void Complexity_OfACustomFunction_SeesTheScoresAndNumbersOfItsInputs()
    {
        var symbol = new RecordingSymbol(arity: 6);
        var expression = symbol.Call(Variable("x"), Constant(2), Parameter(-0.5), Parameter("a", 4.0), Constant(true), Variable("x") + Constant(1.0)).Build();

        ComplexityOf(expression.WithParameter("a", 5.0)).ShouldBe(42.0);

        symbol.Inputs.ShouldBe([new(2.0), new(1.0, 2.0), new(1.0, -0.5), new(1.0, 5.0), new(1.0), new(3.0)]);
    }

    // More inputs than the metric keeps on the stack.
    [Fact]
    public void Complexity_OfAFunctionWithManyInputs_AddsAllScores()
    {
        var function = Symbols.Define("first", 1000, inputs => inputs[0]);

        ComplexityOf(function.Call([.. Enumerable.Repeat(Variable("x"), 1000)])).ShouldBe(2001.0);
    }

    private static double ComplexityOf(ExpressionDraft expression) => ComplexityOf(expression.Build());

    private static double ComplexityOf(ExpressionTree expression) => ExpressionMetrics.Complexity.Evaluate(expression);

    private sealed record RecordingSymbol : FunctionSymbol
    {
        internal RecordingSymbol(int arity)
            : base("recording", arity)
        {
        }

        internal ValueArray<ComplexityInput> Inputs { get; private set; }

        public override double ScoreComplexity(ReadOnlySpan<ComplexityInput> inputs)
        {
            Inputs = [.. inputs];
            return 42.0;
        }

        protected override void Emit(IExpressionEmitter emitter) => emitter.EmitChild(0);
    }
}
