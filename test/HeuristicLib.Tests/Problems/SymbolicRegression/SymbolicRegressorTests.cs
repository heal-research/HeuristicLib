using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression;

public sealed class SymbolicRegressorTests
{
    [Fact]
    public void ToRegressor_CreatesNamedRegressorForExpression()
    {
        var expression = Variable("x0").Build();

        var defaultRegressor = expression.ToRegressor();
        var namedRegressor = expression.ToRegressor("estimate");

        defaultRegressor.Expression.ShouldBeSameAs(expression);
        defaultRegressor.PredictionName.ShouldBe("prediction");
        namedRegressor.Expression.ShouldBeSameAs(expression);
        namedRegressor.PredictionName.ShouldBe("estimate");
    }

    [Fact]
    public void Predict_EvaluatesExpressionAndNamesThePrediction()
    {
        var expression = (Variable("x0") + Constant(1.0)).Build();
        var regressor = new SymbolicRegressor(expression, "estimate");
        var inputs = DataFrame.FromMatrix(
            ["x0"],
            new[,]
            {
                { 1.0 },
                { 2.0 }
            });

        var prediction = regressor.Predict(inputs);

        regressor.Expression.ShouldBeSameAs(expression);
        regressor.PredictionName.ShouldBe("estimate");
        prediction.Name.ShouldBe("estimate");
        prediction.GetValues().ToArray().ShouldBe([2.0, 3.0]);
    }

    [Fact]
    public void Predict_ResolvesCachedVariableReferencesByName()
    {
        var regressor = new SymbolicRegressor(
            (Variable("x0") + Constant(2.0) * Variable("x1")).Build());
        var x0ThenX1 = DataFrame.FromMatrix(
            ["x0", "x1"],
            new[,]
            {
                { 1.0, 3.0 },
                { 2.0, 4.0 }
            });
        var x1ThenX0 = DataFrame.FromMatrix(
            ["x1", "x0"],
            new[,]
            {
                { 3.0, 1.0 },
                { 4.0, 2.0 }
            });

        regressor.Predict(x0ThenX1).GetValues().ToArray().ShouldBe([7.0, 10.0]);
        regressor.Predict(x1ThenX0).GetValues().ToArray().ShouldBe([7.0, 10.0]);
    }

    [Fact]
    public void Predict_ReadsTheColumnsOfASchema()
    {
        var schema = new DataSchema([new ColumnSchema("machine", ["lathe", "mill", "press"]), new ColumnSchema("wet", DType.Boolean)]);
        var number = Parameter(by: schema["machine"], start: [("lathe", 1.0), ("mill", 2.0), ("press", 3.0)]);
        var regressor = (number + If(Variable("wet"), Constant(10.0), Constant(20.0))).Build().ToRegressor("estimate", schema);
        var count = If(Variable("wet"), Constant(1), Constant(0)).Build().ToRegressor(schema: schema);

        regressor.Predict(CreateTable(["mill", "press"], ["press", "mill"])).GetValues().ToArray().ShouldBe([12.0, 23.0]);
        regressor.PredictionName.ShouldBe("estimate");
        count.Predict(CreateTable(["mill", "press"], ["press", "mill"])).GetValues().ToArray().ShouldBe([1.0, 0.0]);
        Should.Throw<ArgumentException>(() => regressor.Predict(CreateTable(["mill", "saw"], ["mill", "saw"]))).Message.ShouldContain("Column 'machine' has the unknown category 'saw'.");

        static DataFrame CreateTable(string[] machines, string[] categories) =>
            new([new Series<bool>("wet", [true, false]), new CategoricalSeries("machine", machines, categories)]);
    }

    [Fact]
    public void Predict_WritesToTheSuppliedDestination()
    {
        var regressor = new SymbolicRegressor(Variable("x0").Build());
        var inputs = DataFrame.FromMatrix(
            ["x0"],
            new[,]
            {
                { -2.0 },
                { 0.0 },
                { 2.0 }
            });
        Span<double> destination = stackalloc double[3];

        regressor.Predict(inputs, destination);

        destination.ToArray().ShouldBe([-2.0, 0.0, 2.0]);
    }

    [Fact]
    public void Predict_RejectsMismatchedDestinationLength()
    {
        var regressor = new SymbolicRegressor(Variable("x0").Build());
        var inputs = DataFrame.FromMatrix(["x0"], new[,] { { 1.0 } });

        Should.Throw<ArgumentException>(() => regressor.Predict(inputs, new double[2]));
    }

    [Fact]
    public void Constructor_CompilesExpressionOnlyOnce()
    {
        var symbol = new CountingConstantSymbol();
        var expression = ExpressionTree.FromNode(symbol.CreateNode(0));
        var regressor = new SymbolicRegressor(expression);
        var inputs = DataFrame.FromMatrix(["x"], new[,] { { 0.0 }, { 0.0 } });

        regressor.Predict(inputs);
        regressor.Predict(inputs);

        symbol.EmitCount.ShouldBe(1);
        regressor.CompiledExpression.ShouldNotBeNull();
    }

    [Fact]
    public void Constructor_RejectsMissingPredictionName()
    {
        Should.Throw<ArgumentException>(() =>
            new SymbolicRegressor(Variable("x0").Build(), ""));
    }

    private sealed record CountingConstantSymbol() : Symbol<int>("counting-constant", 0)
    {
        protected override int CreateValue(IRandomNumberGenerator random) => 0;

        public int EmitCount { get; private set; }

        protected override void Emit(ExpressionNode<int> node, IExpressionEmitter emitter)
        {
            EmitCount++;
            emitter.EmitConstant(1.0);
        }
    }
}
