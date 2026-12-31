using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.SymbolicRegression;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.SymbolicRegression;

// Shows how to write a function whose instructions or complexity score `Symbols.Define` cannot express. The logistic
// function here is a copy of `Symbols.Sigmoid`, so everything it does can be compared with the original.
public class CustomFunctionSpecs
{
    private static readonly LogisticSymbol Logistic = new();
    private static readonly ExpressionDraft X = Variable("x");

    [Fact]
    public void WritingAFunctionOfOnesOwn()
    {
        var expression = (Constant(2.0) * Logistic.Call(X)).Build();
        var original = (Constant(2.0) * Sigmoid(X)).Build();
        var data = new DataFrame([Series<double>.FromOwnedArray("x", [-3.0, 0.0, 0.5, 40.0])]);

        var values = ExpressionInterpreter.Interpret(expression.Compile(), data);

        expression.ToInfixString().ShouldBe("(2 * logistic(x))");
        values[1].ShouldBe(1.0);
        values.ShouldBe(ExpressionInterpreter.Interpret(original.Compile(), data));
    }

    [Fact]
    public void ScoringAFunctionOfOnesOwn()
    {
        var sum = X + Constant(1.0);

        // 2 to the power of 3, which is the score of the sum.
        ExpressionMetrics.Complexity.Evaluate(Logistic.Call(sum).Build()).ShouldBe(8.0);
        ExpressionMetrics.Complexity.Evaluate(Sigmoid(sum).Build()).ShouldBe(8.0);
    }

    // The library derives the function from its instructions, so fitting needs nothing else.
    [Fact]
    public void SearchingAndFittingWithAFunctionOfOnesOwn()
    {
        double[] x = [-4.0, -2.0, -1.0, 0.0, 1.0, 2.0, 4.0];
        var data = new RegressionData(
            new DataFrame([Series<double>.FromOwnedArray("x", x)]),
            Series<double>.FromOwnedArray("y", [.. x.Select(value => 1.0 / (1.0 + Math.Exp(-1.5 * value)))]));
        var searchSpace = new ExpressionTreeSearchSpace(
            maximumLength: 10, maximumDepth: 4,
            symbols: [.. Symbols.MinimalOperations, Logistic, Symbols.Sigmoid, Symbols.Variable(["x"]), Symbols.Parameter()]);
        var problem = new SymbolicRegressionProblem(data, Metrics.MSE, searchSpace);
        var parsed = InfixExpressionParser.Parse("logistic(x * param(1))", searchSpace);
        var original = InfixExpressionParser.Parse("sigmoid(x * param(1))", searchSpace);

        var fitted = Fit(parsed);

        fitted.GetParameters<double>().GetValues()[0].ShouldBe(1.5, tolerance: 1e-6);
        fitted.GetParameters<double>().GetValues().ShouldBe(Fit(original).GetParameters<double>().GetValues());

        ExpressionTree Fit(ExpressionTree expression)
        {
            return new NumericParameterFittingRefiner { MaximumIterations = 20 }
                .RefineCandidate(expression, RandomNumberGenerator.Create(42), searchSpace, problem, TestContext.Current.CancellationToken);
        }
    }

    // A symbol can store a value and emit constants of every type. Integers then stay integers.
    [Fact]
    public void WritingAFunctionOfIntegersWithAStoredChoice()
    {
        var parity = new ParitySymbol();
        var data = new DataFrame([new Series<int>("count", [0, 3, -5, 8])]);

        var isOdd = Apply(parity, true, Variable("count")).Build();
        var isEven = Apply(parity, false, Variable("count")).Build();

        isOdd.Evaluate<bool>(data).Data.AsSpan().ToArray().ShouldBe([false, true, true, false]);
        isEven.Evaluate<bool>(data).Data.AsSpan().ToArray().ShouldBe([true, false, false, true]);
    }

    private sealed record ParitySymbol() : Symbol<bool>("parity", arity: 1)
    {
        protected override bool CreateValue(IRandomNumberGenerator random) => random.NextDouble() < 0.5;

        // ((x % 2) != 0) == value
        protected override void Emit(ExpressionNode<bool> node, IExpressionEmitter emitter)
        {
            emitter.EmitChild(0);
            emitter.EmitConstant(2);
            emitter.EmitOperation(Operation.Remainder);
            emitter.EmitConstant(0);
            emitter.EmitOperation(Operation.NotEqual);
            emitter.EmitConstant(node.Value);
            emitter.EmitOperation(Operation.Equal);
        }
    }

    private sealed record LogisticSymbol() : FunctionSymbol("logistic", arity: 1)
    {
        // Optional. The default is 1 plus the scores of the inputs.
        public override double ScoreComplexity(ReadOnlySpan<ComplexityInput> inputs) => Math.Pow(2.0, inputs[0].Score);

        // 1 / (1 + exp(-x)), with the operands of every operation before it.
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
}
