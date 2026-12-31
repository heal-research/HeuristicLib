using HEAL.HeuristicLib.Composition;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.SymbolicRegression;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.SymbolicRegression;

public class SymbolicRegressionRedesignSpecs
{
    [Fact]
    public void Formatting_AuthoringShape_PreservesMacros()
    {
        var expression = Sigmoid(Variable("x")).Build();

        expression.ToCSharpString().ShouldBe("sigmoid(x)");
        ExpressionFormatters.Python.Format(expression).ShouldBe("sigmoid(x)");
    }

    [Fact]
    public void Formatting_AuthoringShape_AllowsCustomFormatters()
    {
        var expression = (Variable("x") + Constant(2.0)).Build();
        var macro = Sigmoid(Variable("x")).Build();
        var formatter = new PrefixExpressionFormatter();

        formatter.Format(expression).ShouldBe("+[x, 2]");
        formatter.Format(macro).ShouldBe("sigmoid[x]");
    }

    [Fact]
    public void Parsing_AuthoringShape_ParsesInfixExpressions()
    {
        var expression = InfixExpressionParser.Parse("x0 + param(2) * x1");

        expression.ToInfixString().ShouldBe("(x0 + (2 * x1))");
        expression.ToInfixString(InfixConstantNotation.MarkParameters)
            .ShouldBe("(x0 + (param(2) * x1))");
        expression.TraversePreOrder()
            .OfType<ExpressionNode<double>>()
            .Single()
            .Symbol.ShouldBeOfType<ParameterSymbol<double>>();
    }

    [Fact]
    public void FeatureImportance_AuthoringShape_UsesPermutationDefaults()
    {
        var data = CreateLinearRegressionData();
        var predictor = (Variable("x0") + Constant(2.0) * Variable("x1")).Build()
            .ToRegressor()
            .ToBounded(double.NegativeInfinity, double.PositiveInfinity);

        var result = FeatureImportance.Permutation(
            predictor,
            data,
            RandomNumberGenerator.Create(42));

        result.Metric.ShouldBeSameAs(Metrics.MSE);
        result.Features.Select(feature => feature.FeatureName).ShouldBe(["x0", "x1"]);
        result.Features.ShouldAllBe(feature => feature.MeanImportance >= 0.0);
    }

    [Fact]
    public void ExpressionDraft_AuthoringShape_BuildsX0PlusTwoTimesX1()
    {
        var expression = (Variable("x0") + Constant(2.0) * Variable("x1")).Build();

        expression.ToInfixString().ShouldBe("(x0 + (2 * x1))");
        var root = expression.Root;
        root.GetChild(0).ShouldBeAssignableTo<ExpressionNode<string>>().Value.ShouldBe("x0");
        root.GetChild(1).GetChild(1)
            .ShouldBeAssignableTo<ExpressionNode<string>>().Value.ShouldBe("x1");
        var data = DataFrame.FromMatrix(
          ["x0", "x1"],
          new[,]
          {
              { 1.0, 3.0 },
              { 2.0, 4.0 },
              { 3.0, 5.0 }
          });

        expression.Evaluate<double>(data).GetValues().ToArray().ShouldBe([7.0, 10.0, 13.0]);
    }

    [Fact]
    public void Interpreter_AuthoringShape_EvaluatesCompiledExpressionAgainstRegressionData()
    {
        var data = CreateLinearRegressionData();
        var draft = Variable("x0") + Constant(2.0) * Variable("x1");
        var expression = draft.Build();

        var predictions = expression.Evaluate<double>(data.Inputs).GetValues().ToArray();

        predictions.ShouldBe([7.0, 10.0, 13.0], tolerance: 1e-12);
        data.Inputs.Columns.Select(column => column.Name).Order().ShouldBe(["x0", "x1"]);
        data.Target.Name.ShouldBe("y");
        data.Target.GetValues().ToArray().ShouldBe([7.0, 10.0, 13.0]);
    }

    [Fact]
    public void SymbolicExpression_AuthoringShape_NavigatesSubExpressionsAsTree()
    {
        var expression = (Variable("x0") + Constant(2.0) * Variable("x1")).Build();

        var root = expression.Root;
        var left = root.GetChild(0);
        var right = root.GetChild(1);
        var rightLeft = right.GetChild(0);
        var rightRight = right.GetChild(1);

        root.Symbol.ShouldBe(Symbols.Addition);
        left.ShouldBeAssignableTo<ExpressionNode<string>>().Value.ShouldBe("x0");
        right.Symbol.ShouldBe(Symbols.Multiplication);
        rightLeft.Symbol.ShouldBe(Symbols.Constant(2.0));
        rightRight.ShouldBeAssignableTo<ExpressionNode<string>>().Value.ShouldBe("x1");
    }

    [Fact]
    public void Problem_AuthoringShape_ConstructsSymbolicRegressionProblemWithExplicitMetric()
    {
        var data = CreateLinearRegressionData();
        var searchSpace = CreateSearchSpace();
        var problem = new SymbolicRegressionProblem(data, Metrics.RMSE, searchSpace);

        problem.PredictionMetrics.ShouldBe([Metrics.RMSE]);
        problem.ExpressionMetrics.ShouldBeEmpty();
        problem.SearchSpace.ShouldBe(searchSpace.ForResult(new ExpressionType(DType.Float64)));
        problem.Objective.Directions.ShouldBe([ObjectiveDirection.Minimize]);
    }

    [Fact]
    public void LinearScaling_AuthoringShape_AffectsFitnessWithoutChangingTheExpression()
    {
        var data = new RegressionData(
            DataFrame.FromMatrix(
                ["x0"],
                new[,]
                {
                    { 1.0 },
                    { 2.0 },
                    { 3.0 }
                }),
            new Series<double>("y", [5.0, 8.0, 11.0]));
        var searchSpace = new ExpressionTreeSearchSpace(
            maximumLength: 15, maximumDepth: 4,
            symbols: [.. Symbols.MinimalOperations, Symbols.Variable(["x0"]), Symbols.Parameter()]);
        var expression = Variable("x0").Build();
        var problem = new SymbolicRegressionProblem(
            data,
            Metrics.MSE,
            searchSpace,
            useLinearScaling: true);

        problem.Evaluate(expression).ShouldBe(new ObjectiveVector(0.0));
        expression.ShouldBe(Variable("x0").Build());

        var fitted = expression.ToRegressor("estimate").FitLinearScaling(data);
        fitted.Parameters.Slope.ShouldBe(3.0, tolerance: 1e-12);
        fitted.Parameters.Intercept.ShouldBe(2.0, tolerance: 1e-12);
        fitted.Predict(data.Inputs).GetValues().ToArray().ShouldBe(data.Target.GetValues().ToArray(), tolerance: 1e-12);
    }

    [Fact]
    public void Problem_AuthoringShape_CombinesPredictionAndExpressionObjectives()
    {
        var data = CreateLinearRegressionData();
        var searchSpace = CreateSearchSpace();
        var problem = new SymbolicRegressionProblem(
            data,
            Metrics.MSE,
            ExpressionMetrics.Length,
            searchSpace);

        problem.Evaluate((Variable("x0") + Constant(2.0) * Variable("x1")).Build())
            .ShouldBe(new ObjectiveVector(0.0, 5.0));
        problem.Objective.Directions.ShouldBe(
            [ObjectiveDirection.Minimize, ObjectiveDirection.Minimize]);
    }

    [Fact]
    public async Task GeneticAlgorithm_AuthoringShape_RunsWithNewCreatorCrossoverAndMutator()
    {
        var data = CreateLinearRegressionData();
        var searchSpace = CreateSearchSpace();
        var problem = new SymbolicRegressionProblem(data, Metrics.RMSE, searchSpace);
        var algorithm = GeneticAlgorithm.Create(
            new RampedHalfAndHalfTreeCreator(),
            new SubtreeCrossover(),
            ChoosePerItemOperator.Create(
                [new NodeReplacementMutator(), new SubtreeMutator(), new LocalPerturbationMutator()],
                [1.0, 1.0, 1.0]),
            selector: TournamentSelector.For(problem, tournamentSize: 2),
            populationSize: 24,
            maximumGenerations: 8,
            mutationRate: 0.2);

        var finalState = await algorithm.RunToCompletionAsync(
          problem,
          RandomNumberGenerator.Create(123),
          cancellationToken: TestContext.Current.CancellationToken);

        finalState.Population.EvaluatedCandidates.All(candidate => problem.SearchSpace.Contains(candidate.Candidate)).ShouldBeTrue();
        finalState.Population.EvaluatedCandidates.Count.ShouldBe(24);
    }

    private sealed class PrefixExpressionFormatter : ExpressionFormatter
    {
        protected override string FormatOperation(FunctionSymbol symbol, IReadOnlyList<string> children) =>
            $"{symbol.Name}[{string.Join(", ", children)}]";
    }

    private static RegressionData CreateLinearRegressionData() =>
        new(
            DataFrame.FromMatrix(
                ["x0", "x1"],
                new[,]
                {
                    { 1.0, 3.0 },
                    { 2.0, 4.0 },
                    { 3.0, 5.0 }
                }),
            new Series<double>("y", [7.0, 10.0, 13.0]));

    private static ExpressionTreeSearchSpace CreateSearchSpace() =>
      new(
        maximumLength: 31, maximumDepth: 6,
        symbols: [Symbols.Addition, Symbols.Subtraction, Symbols.Multiplication, Symbols.Variable(["x0", "x1"]), Symbols.Parameter()]);
}
