using System.Numerics.Tensors;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.SymbolicRegression;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.SymbolicRegression;

// Shows how to use a C# method as a function of formulas, from one number to arrays, and how to fit through it.
public class ExternalFunctionSpecs
{
    private static readonly ExpressionDraft X = Variable("x");

    [Fact]
    public void AMethodBecomesAFunctionInOneLine()
    {
        var power = Symbols.Function("secondPower", x => x * x);
        var positive = Symbols.Function("positive", x => x > 0);
        var exp = Symbols.Function("exp", TensorPrimitives.Exp); // one call for many numbers
        var table = new DataFrame([new Series<double>("x", [-2.0, 0.0, 3.0])]);

        var expression = If(positive.Call(X), power.Call(X), exp.Call(Constant(0.0) * X)).Build();

        // Backticks tell the method from the built-in function of the same name.
        expression.ToInfixString().ShouldBe("if(positive(x), secondPower(x), `exp`((0 * x)))");
        expression.Evaluate<double>(table).GetValues().ToArray().ShouldBe([1.0, 1.0, 9.0]);
    }

    // The version for integers wins for an integer. Without it, the integer would become a double.
    [Fact]
    public void AFunctionHasVersionsForSeveralTypes()
    {
        var abs = Symbols.Function("abs", Math.Abs).Overload((int x) => Math.Abs(x));
        var scale = Symbols.Function("scale", (int i, double v) => i * v);
        var table = new DataFrame([new Series<int>("n", [-2, 3]), new Series<double>("x", [-0.5, 1.5])]);

        abs.Call(Variable("n")).Build().Evaluate<int>(table).GetValues().ToArray().ShouldBe([2, 3]);
        abs.Call(X).Build().Evaluate<double>(table).GetValues().ToArray().ShouldBe([0.5, 1.5]);
        scale.Call(Variable("n"), X).Build().Evaluate<double>(table).GetValues().ToArray().ShouldBe([1.0, 4.5]);
        // Another conversion must be written.
        Should.Throw<InvalidOperationException>(() => scale.Call(X, X).Build().Compile()).Message.ShouldContain("has no version for");
        scale.Call(ToInt32(X), X).Build().Evaluate<double>(table).GetValues().ToArray().ShouldBe([0.0, 1.5]);
    }

    // The rule states the shapes of one row. The method gets many rows at once.
    [Fact]
    public void AMethodCalculatesWithArrays()
    {
        var n = ArrayShapeRule.Variable("n");
        var dot = Symbols.Function("dot", Dot, ArrayShapeRule.From([n], [n]).To([]));
        var table = new DataFrame([
            Series.FromRows("v", [[1.0, 2.0], [3.0, 4.0]]),
            Series.FromRows("w", [[1.0, 0.0], [0.5, 2.0]]),
            Series.FromRows("one", [[1.0], [2.0]])
        ]);

        dot.Call(Variable("v"), Variable("w")).Build().Evaluate<double>(table).GetValues().ToArray().ShouldBe([1.0, 9.5]);
        // A rule never expands an input, while a function of numbers does.
        Should.Throw<InvalidOperationException>(() => dot.Call(Variable("v"), Variable("one")).Build().Compile(table))
            .Message.ShouldContain("shape rule");
        Symbols.Function("product", (x, y) => x * y).Call(Variable("v"), Variable("one")).Build()
            .Evaluate<double>(table).Data.AsSpan().ToArray().ShouldBe([1.0, 2.0, 6.0, 8.0]);

        static void Dot(ReadOnlyTensorSpan<double> x, ReadOnlyTensorSpan<double> y, Span<double> result)
        {
            for (var row = 0; row < result.Length; row++)
            {
                result[row] = 0.0;
                for (var i = 0; i < x.Lengths[1]; i++)
                    result[row] += x[row, i] * y[row, i];
            }
        }
    }

    // A fit needs the derivative of a function only if a fitted parameter influences its input.
    [Fact]
    public void ParametersAreFittedThroughAMethod()
    {
        var sine = Symbols.Function("sine", Math.Sin);
        var sineWithDerivative = Symbols.Function("sine", Math.Sin, derivative: Math.Cos);
        // The third way states the derivative for many numbers at once.
        var exp = Symbols.Function(
            "exp", TensorPrimitives.Exp, backward: (x, result, upstream, dx) => TensorPrimitives.Multiply(result, upstream, dx));
        double[] x = [-1.0, -0.5, 0.0, 0.5, 1.0];

        Fit(Parameter("a", 1.0) * sine.Call(X), value => 1.5 * Math.Sin(value)).ShouldBe(1.5, tolerance: 1e-6);
        Fit(sineWithDerivative.Call(Parameter("a", 1.0) * X), value => Math.Sin(1.5 * value)).ShouldBe(1.5, tolerance: 1e-6);
        Fit(exp.Call(Parameter("a", 1.0) * X), value => Math.Exp(1.5 * value)).ShouldBe(1.5, tolerance: 1e-6);
        // Without a derivative, the refiner leaves the formula as it is.
        Fit(sine.Call(Parameter("a", 1.0) * X), value => Math.Sin(1.5 * value)).ShouldBe(1.0);

        double Fit(ExpressionDraft formula, Func<double, double> target)
        {
            var data = new RegressionData(new DataFrame([new Series<double>("x", x)]), new Series<double>("y", x.Select(target)));
            var searchSpace = new ExpressionTreeSearchSpace(
                maximumLength: 10, maximumDepth: 5,
                symbols: [.. Symbols.MinimalOperations, sine, sineWithDerivative, exp, Symbols.Variable(["x"]), Symbols.Parameter()]);
            return new NumericParameterFittingRefiner { MaximumIterations = 50 }
                .RefineCandidate(
                    formula.Build(), RandomNumberGenerator.Create(42), searchSpace, new SymbolicRegressionProblem(data, searchSpace),
                    TestContext.Current.CancellationToken)
                .GetParameter<double>("a").Value;
        }
    }

    [Fact]
    public void ASearchUsesAMethod()
    {
        var hinge = Symbols.Function("hinge", x => Math.Max(x, 0.0));
        double[] x = [.. Enumerable.Range(0, 40).Select(i => (i - 20) * 0.25)];
        var target = new Series<double>("y", x.Select(value => Math.Max(value, 0.0) + value));
        var data = new RegressionData(new DataFrame([new Series<double>("x", x)]), target);
        var searchSpace = new ExpressionTreeSearchSpace(
            maximumLength: 10, maximumDepth: 4,
            symbols: [Symbols.Addition, Symbols.Multiplication, hinge, Symbols.Variable(["x"]), Symbols.Parameter()]);
        var problem = new SymbolicRegressionProblem(data, Metrics.MSE, searchSpace);
        var algorithm = GeneticAlgorithm.Create(
            new RampedHalfAndHalfTreeCreator(),
            new SubtreeCrossover(),
            new SubtreeMutator(),
            selector: TournamentSelector.For(problem, tournamentSize: 3),
            populationSize: 200,
            maximumGenerations: 20,
            mutationRate: 0.25);

        var result = algorithm.RunToCompletion(
            problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);

        // The search finds hinge(x) + x.
        result.Population.EvaluatedCandidates.Min(candidate => candidate.ObjectiveVector[0]).ShouldBe(0.0, tolerance: 1e-20);
    }
}
