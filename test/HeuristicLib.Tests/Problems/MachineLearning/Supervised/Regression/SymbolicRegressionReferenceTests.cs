using HEAL.HeuristicLib.Problems.MachineLearning;
using static HEAL.HeuristicLib.Encodings.SymbolicExpressions.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.Problems.Regression;

/// <summary>
/// Pins the predictions, scores and parameter bindings of fixed scalar expressions, so that a change to creation,
/// compilation, evaluation or calibration can be checked against the same candidates.
/// </summary>
/// <remarks>
/// The expected numbers follow from the formula in each case by exact or high-precision arithmetic, not from a run of the
/// library. No case depends on a random draw.
/// </remarks>
public sealed class SymbolicRegressionReferenceTests
{
    private const double Tolerance = 1e-12;

    // Four training rows and two held-out rows. The expected predictions list the training rows first.
    private static readonly double[] TrainingX0 = [1.0, 2.0, 3.0, 4.0];
    private static readonly double[] TrainingX1 = [2.0, 1.0, 4.0, 3.0];
    private static readonly double[] HeldOutX0 = [5.0, 6.0];
    private static readonly double[] HeldOutX1 = [2.0, 4.0];
    private static readonly double[] Target = [3.0, 1.0, 4.0, 8.0];

    private static readonly RegressionData TrainingData = new(
        new DataFrame([new Series<double>("x0", TrainingX0), new Series<double>("x1", TrainingX1)]),
        new Series<double>("y", Target));

    // Reversed column order, because a predictor binds its inputs by name.
    private static readonly DataFrame HeldOutInputs = new([new Series<double>("x1", HeldOutX1), new Series<double>("x0", HeldOutX0)]);

    // Every symbol is an instance of its own, not the one a draft uses, so that a node keeping its draft's symbol is noticed.
    private static readonly ExpressionTreeSearchSpace SearchSpace = new(
        maximumLength: 15,
        maximumDepth: 5,
        symbols:
        [
            new AdditionSymbol(), new SubtractionSymbol(), new MultiplicationSymbol(), new DivisionSymbol(),
            new ExponentialSymbol(), new LogarithmSymbol(), new SquareRootSymbol(), new SquareSymbol(),
            new VariableSymbol(["x0", "x1"]), new EvolvableConstantSymbol(), new FixedConstantSymbol(1.0), new FixedConstantSymbol(2.0)
        ]);

    private static readonly ReferenceCase[] Cases = CreateCases();

    public static TheoryData<string> CaseNames => [.. Cases.Select(reference => reference.Name)];

    [Theory]
    [MemberData(nameof(CaseNames))]
    public void Expression_BindsToTheSearchSpaceAndRoundTripsAsText(string name)
    {
        var reference = GetCase(name);
        var expression = reference.Build();

        var parsed = InfixExpressionParser.Parse(reference.Text, SearchSpace);

        ShouldBelongToTheSearchSpace(expression);
        ShouldBelongToTheSearchSpace(parsed);
        parsed.ShouldBe(expression);
        expression.ToInfixString(InfixConstantNotation.MarkAll).ShouldBe(reference.Text);
    }

    [Theory]
    [MemberData(nameof(CaseNames))]
    public void ParameterBindings_InstallNewValuesWithoutChangingTheParent(string name)
    {
        var reference = GetCase(name);
        var parent = reference.Build();

        var edited = BindParameters(parent).WithParameterValues(reference.ReplacementParameters);

        BindParameters(parent).CreateInitialParameterValues().ShouldBe(reference.Parameters);
        BindParameters(edited).CreateInitialParameterValues().ShouldBe(reference.ReplacementParameters);
        ShouldBelongToTheSearchSpace(edited);
        ShouldPredict(edited.ToRegressor(), reference.PredictionsAfterReplacement);
        ShouldPredict(parent.ToRegressor(), reference.RawPredictions);
        parent.ShouldBe(reference.Build());
    }

    [Theory]
    [MemberData(nameof(CaseNames))]
    public void WithoutScaling_ScoreAndPredictionsAreRaw(string name)
    {
        var reference = GetCase(name);
        var expression = reference.Build();
        var problem = new SymbolicRegressionProblem(TrainingData, Metrics.MSE, SearchSpace, useLinearScaling: false);

        problem.Evaluate(expression)[0].ShouldBe(reference.RawError, Tolerance);
        ShouldPredict(expression.ToRegressor(), reference.RawPredictions);
    }

    [Theory]
    [MemberData(nameof(CaseNames))]
    public void WithScaling_ScoreAndPredictionsUseTheTrainingCalibration(string name)
    {
        var reference = GetCase(name);
        var expression = reference.Build();
        var problem = new SymbolicRegressionProblem(TrainingData, Metrics.MSE, SearchSpace, useLinearScaling: true);

        var model = expression.ToRegressor().FitLinearScaling(TrainingData);

        problem.Evaluate(expression)[0].ShouldBe(reference.CalibratedError, Tolerance);
        model.Parameters.Slope.ShouldBe(reference.Slope, Tolerance);
        model.Parameters.Intercept.ShouldBe(reference.Intercept, Tolerance);
        ShouldPredict(model, reference.CalibratedPredictions);
    }

    // z = 2x against y = 1 - 6x, so the calibration is 1 - 3z.
    [Fact]
    public void NegativeSlope_CalibratesTheHeldOutPrediction()
    {
        var trainingData = new RegressionData(
            new DataFrame([new Series<double>("x", [0.0, 1.0, 2.0])]),
            new Series<double>("y", [1.0, -5.0, -11.0]));
        var heldOutInputs = new DataFrame([new Series<double>("x", [3.0])]);
        var searchSpace = new ExpressionTreeSearchSpace(maximumLength: 3, maximumDepth: 2, operations: [Symbols.Multiplication], variables: ["x"], constants: [new EvolvableConstantSymbol()]);
        var expression = (Constant(2.0) * Variable("x")).Build(searchSpace);
        var unscaled = new SymbolicRegressionProblem(trainingData, Metrics.MSE, searchSpace, useLinearScaling: false);
        var scaled = new SymbolicRegressionProblem(trainingData, Metrics.MSE, searchSpace, useLinearScaling: true);

        var raw = expression.ToRegressor();
        var calibrated = raw.FitLinearScaling(trainingData);

        raw.Predict(trainingData.Inputs).Values.ToArray().ShouldBe([0.0, 2.0, 4.0], Tolerance);
        raw.Predict(heldOutInputs).Values.ToArray().ShouldBe([6.0], Tolerance);
        unscaled.Evaluate(expression)[0].ShouldBe(275.0 / 3.0, Tolerance);

        calibrated.Parameters.Slope.ShouldBe(-3.0, Tolerance);
        calibrated.Parameters.Intercept.ShouldBe(1.0, Tolerance);
        calibrated.Predict(trainingData.Inputs).Values.ToArray().ShouldBe([1.0, -5.0, -11.0], Tolerance);
        calibrated.Predict(heldOutInputs).Values.ToArray().ShouldBe([-17.0], Tolerance);
        scaled.Evaluate(expression)[0].ShouldBe(0.0, Tolerance);
    }

    // Compares references, because equal symbols from another space would also pass a value comparison.
    private static void ShouldBelongToTheSearchSpace(ExpressionTree expression)
    {
        SearchSpace.Contains(expression).ShouldBeTrue();
        expression.TraversePreOrder().ShouldAllBe(node => SearchSpace.Symbols.Any(symbol => ReferenceEquals(symbol, node.Symbol)));
    }

    private static DifferentiableExpression BindParameters(ExpressionTree expression)
    {
        DifferentiableExpressionCompiler.TryCompile(expression, out var compiled).ShouldBeTrue();
        return compiled;
    }

    private static void ShouldPredict(IRegressor regressor, double[] expected)
    {
        double[] predictions = [.. regressor.Predict(TrainingData.Inputs).Values.Span, .. regressor.Predict(HeldOutInputs).Values.Span];
        predictions.ShouldBe(expected, Tolerance);
    }

    private static ReferenceCase GetCase(string name) => Cases.Single(reference => reference.Name == name);

    private static ReferenceCase[] CreateCases()
    {
        var x0 = Variable("x0");
        var x1 = Variable("x1");
        var reused = Constant(0.5);

        return
        [
            new ReferenceCase("adjustable slope and offset", Constant(2.0) * x0 + Constant(-1.0))
            {
                Text = "((param(2) * x0) + param(-1))",
                Parameters = [2.0, -1.0],
                RawPredictions = [1.0, 3.0, 5.0, 7.0, 9.0, 11.0],
                RawError = 2.5,
                Slope = 0.9,
                Intercept = 0.4,
                CalibratedPredictions = [1.3, 3.1, 4.9, 6.7, 8.5, 10.3],
                CalibratedError = 2.45,
                ReplacementParameters = [-1.0, 0.5],
                PredictionsAfterReplacement = [-0.5, -1.5, -2.5, -3.5, -4.5, -5.5]
            },
            new ReferenceCase("fixed values only", FixedConstant(2.0) * x0 + FixedConstant(1.0))
            {
                Text = "((fixed(2) * x0) + fixed(1))",
                Parameters = [],
                RawPredictions = [3.0, 5.0, 7.0, 9.0, 11.0, 13.0],
                RawError = 6.5,
                Slope = 0.9,
                Intercept = -1.4,
                CalibratedPredictions = [1.3, 3.1, 4.9, 6.7, 8.5, 10.3],
                CalibratedError = 2.45,
                ReplacementParameters = [],
                PredictionsAfterReplacement = [3.0, 5.0, 7.0, 9.0, 11.0, 13.0]
            },
            // Only the second 2 is a parameter.
            new ReferenceCase("equal fixed and adjustable values", FixedConstant(2.0) * x0 + Constant(2.0) * x1)
            {
                Text = "((fixed(2) * x0) + (param(2) * x1))",
                Parameters = [2.0],
                RawPredictions = [6.0, 6.0, 14.0, 14.0, 14.0, 20.0],
                RawError = 42.5,
                Slope = 0.5,
                Intercept = -1.0,
                CalibratedPredictions = [2.0, 2.0, 6.0, 6.0, 6.0, 9.0],
                CalibratedError = 2.5,
                ReplacementParameters = [-1.0],
                PredictionsAfterReplacement = [0.0, 3.0, 2.0, 5.0, 8.0, 8.0]
            },
            // Each use of a draft is an independent parameter.
            new ReferenceCase("one draft used twice", reused * x0 + reused * x1)
            {
                Text = "((param(0.5) * x0) + (param(0.5) * x1))",
                Parameters = [0.5, 0.5],
                RawPredictions = [1.5, 1.5, 3.5, 3.5, 3.5, 5.0],
                RawError = 5.75,
                Slope = 2.0,
                Intercept = -1.0,
                CalibratedPredictions = [2.0, 2.0, 6.0, 6.0, 6.0, 9.0],
                CalibratedError = 2.5,
                ReplacementParameters = [1.0, -1.0],
                PredictionsAfterReplacement = [-1.0, 1.0, -1.0, 1.0, 3.0, 2.0]
            },
            new ReferenceCase("nested quotient", (x0 - Constant(3.0)) / (x1 + FixedConstant(1.0)))
            {
                Text = "((x0 - param(3)) / (x1 + fixed(1)))",
                Parameters = [3.0],
                RawPredictions = [-0.6666666666666666, -0.5, 0.0, 0.25, 0.6666666666666666, 0.6],
                RawError = 22.93923611111111,
                Slope = 5.79047619047619,
                Intercept = 5.326984126984127,
                CalibratedPredictions = [1.4666666666666666, 2.4317460317460315, 5.326984126984127, 6.7746031746031745, 9.187301587301587, 8.801269841269841],
                CalibratedError = 1.915873015873016,
                ReplacementParameters = [1.0],
                PredictionsAfterReplacement = [0.0, 0.5, 0.4, 0.75, 1.3333333333333333, 1.0]
            },
            new ReferenceCase("exponential and logarithm", Constant(0.5) * Exp(Constant(-0.25) * x0) + Log(x1))
            {
                Text = "((param(0.5) * exp((param(-0.25) * x0))) + log(x1))",
                Parameters = [0.5, -0.25],
                RawPredictions = [1.0825475720956477, 0.3032653298563167, 1.622477637490398, 1.282552009253831, 0.8363995789900404, 1.4978594411941055],
                RawError = 13.734695776617377,
                Slope = 3.343774075157794,
                Intercept = 0.41309798127141867,
                CalibratedPredictions = [4.032892487969859, 1.4271487291391474, 5.8382966430350764, 4.701662139855918, 3.2098292099712094, 5.421601548966609],
                CalibratedError = 3.876922528990908,
                ReplacementParameters = [2.0, 0.5],
                PredictionsAfterReplacement = [3.990589721960202, 5.43656365691809, 10.34967250179602, 15.87672448652941, 25.058135101966894, 41.55736820749522]
            },
            // The training rows cannot tell this expression from a constant, so its calibration is the mean target even
            // where the raw prediction varies.
            new ReferenceCase("constant on the training rows", Sqrt(Square(x0 - x1) + Constant(3.0)))
            {
                Text = "sqrt((square((x0 - x1)) + param(3)))",
                Parameters = [3.0],
                RawPredictions = [2.0, 2.0, 2.0, 2.0, 3.4641016151377544, 2.6457513110645907],
                RawError = 10.5,
                Slope = 0.0,
                Intercept = 4.0,
                CalibratedPredictions = [4.0, 4.0, 4.0, 4.0, 4.0, 4.0],
                CalibratedError = 6.5,
                ReplacementParameters = [8.0],
                PredictionsAfterReplacement = [3.0, 3.0, 3.0, 3.0, 4.123105625617661, 3.4641016151377544]
            },
            new ReferenceCase("adjustable constant", Constant(5.0))
            {
                Text = "param(5)",
                Parameters = [5.0],
                RawPredictions = [5.0, 5.0, 5.0, 5.0, 5.0, 5.0],
                RawError = 7.5,
                Slope = 0.0,
                Intercept = 4.0,
                CalibratedPredictions = [4.0, 4.0, 4.0, 4.0, 4.0, 4.0],
                CalibratedError = 6.5,
                ReplacementParameters = [-2.0],
                PredictionsAfterReplacement = [-2.0, -2.0, -2.0, -2.0, -2.0, -2.0]
            }
        ];
    }

    private sealed class ReferenceCase(string name, ExpressionDraft draft)
    {
        public string Name { get; } = name;
        public required string Text { get; init; }
        public required double[] Parameters { get; init; }
        public required double[] RawPredictions { get; init; }
        public required double RawError { get; init; }
        public required double Slope { get; init; }
        public required double Intercept { get; init; }
        public required double[] CalibratedPredictions { get; init; }
        public required double CalibratedError { get; init; }
        public required double[] ReplacementParameters { get; init; }
        public required double[] PredictionsAfterReplacement { get; init; }

        public ExpressionTree Build()
        {
            return draft.Build(SearchSpace);
        }
    }
}
