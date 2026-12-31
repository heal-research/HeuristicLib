using System.Collections;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression.Refiners;

public sealed class NumericParameterFittingRefinerTests
{
    [Fact]
    public void RefineCandidate_FitsTheEvolvableConstantsToTheTrainingData()
    {
        var problem = CreateProblem();
        var expression = (Parameter(0.25) * Variable("x") + Parameter(-0.5)).Build();

        var refined = Refine(new NumericParameterFittingRefiner { MaximumIterations = 100 }, problem, expression);

        Predictions(refined, problem).ShouldBe(Targets, tolerance: 1e-8);
    }

    [Fact]
    public void RefineCandidate_LeavesTheSourceExpressionUnchanged()
    {
        var problem = CreateProblem();
        var expression = (Parameter(0.25) * Variable("x") + Parameter(-0.5)).Build();

        Refine(new NumericParameterFittingRefiner { MaximumIterations = 100 }, problem, expression);

        expression.RootPoint.Child(0).Child(0).Node.ShouldBeAssignableTo<ExpressionNode<double>>().Value.ShouldBe(0.25);
    }

    [Fact]
    public void RefineCandidate_WithoutEvolvableConstants_ReturnsTheSameInstance()
    {
        var problem = CreateProblem();
        var expression = (Constant(2.0) * Variable("x")).Build();

        Refine(new NumericParameterFittingRefiner { MaximumIterations = 100 }, problem, expression).ShouldBeSameAs(expression);
    }

    [Fact]
    public void RefineCandidate_WithZeroIterations_ReturnsTheSameInstance()
    {
        var problem = CreateProblem();
        var expression = (Parameter(0.25) * Variable("x")).Build();

        Refine(new NumericParameterFittingRefiner { MaximumIterations = 0 }, problem, expression).ShouldBeSameAs(expression);
    }

    // Calling the role method directly skips configuration validation, so the method rejects a negative iteration count
    // itself.
    [Fact]
    public void RefineCandidate_WithNegativeIterations_Throws()
    {
        var problem = CreateProblem();
        var expression = (Parameter(0.25) * Variable("x")).Build();

        Should.Throw<ArgumentOutOfRangeException>(() =>
            Refine(new NumericParameterFittingRefiner { MaximumIterations = -1 }, problem, expression));
    }

    [Fact]
    public void MaximumIterations_DefaultsToFive()
    {
        new NumericParameterFittingRefiner().MaximumIterations.ShouldBe(5);
    }

    [Fact]
    public void FittingData_DefaultsToNullMeaningTheProblemTrainingData()
    {
        new NumericParameterFittingRefiner().FittingData.ShouldBeNull();
    }

    [Fact]
    public void Configurations_WithEqualSettings_AreEqual()
    {
        var left = new NumericParameterFittingRefiner { MaximumIterations = 20 };
        var right = new NumericParameterFittingRefiner { MaximumIterations = 20 };

        left.ShouldBe(right);
        left.GetHashCode().ShouldBe(right.GetHashCode());
        left.ShouldNotBe(new NumericParameterFittingRefiner { MaximumIterations = 21 });
    }

    // A dataset takes part in configuration equality by reference, because comparing it by value would cost a pass
    // over every row on each comparison.
    [Fact]
    public void Configurations_CompareFittingDataByReference()
    {
        var data = CreateProblem().TrainingData;

        new NumericParameterFittingRefiner { FittingData = data }
            .ShouldBe(new NumericParameterFittingRefiner { FittingData = data });

        new NumericParameterFittingRefiner { FittingData = CreateProblem().TrainingData }
            .ShouldNotBe(new NumericParameterFittingRefiner { FittingData = CreateProblem().TrainingData });
    }

    [Fact]
    public void FittingData_WhenSupplied_FitsToItInsteadOfTheProblemTrainingData()
    {
        var problem = CreateProblem();
        var subset = new RegressionData(
            new DataFrame([Series<double>.FromOwnedArray("x", [1.0, 2.0])]),
            Series<double>.FromOwnedArray("y", [5.0, 10.0]));
        var expression = (Parameter(0.25) * Variable("x") + Parameter(-0.5)).Build();

        var refiner = new NumericParameterFittingRefiner { MaximumIterations = 100, FittingData = subset };
        var refined = Refine(refiner, problem, expression);

        // Fitted to y = 5x on the subset, so it reproduces the subset and not the problem's y = 2x + 3.
        ExpressionInterpreter.Interpret(refined.Compile(optimize: false), subset.Inputs)
            .ShouldBe([5.0, 10.0], tolerance: 1e-8);
        Predictions(refined, problem).Zip(Targets).ShouldContain(pair => Math.Abs(pair.First - pair.Second) > 1e-8);
    }

    [Fact]
    public void Refine_FitsEveryCandidateInTheBatchIndependently()
    {
        var problem = CreateProblem();
        ExpressionTree[] candidates =
        [
            (Parameter(0.25) * Variable("x") + Parameter(-0.5)).Build(),
            (Parameter(-3.0) * Variable("x") + Parameter(9.0)).Build()
        ];

        var refined = new NumericParameterFittingRefiner { MaximumIterations = 100 }
            .Refine(candidates, RandomNumberGenerator.Create(42), problem.SearchSpace, problem, TestContext.Current.CancellationToken);

        refined.Count.ShouldBe(2);
        foreach (var expression in refined)
        {
            Predictions(expression, problem).ShouldBe(Targets, tolerance: 1e-8);
        }
    }

    // Linear scaling already makes the unfitted expression score perfectly, so the fit cannot improve the objective.
    [Fact]
    public void RefineCandidate_DoesNotConsultTheProblemObjective()
    {
        var problem = CreateProblem(useLinearScaling: true);
        var expression = (Parameter(0.25) * Variable("x") + Parameter(-0.5)).Build();

        var refined = Refine(new NumericParameterFittingRefiner { MaximumIterations = 100 }, problem, expression);

        problem.Evaluate(expression)[0].ShouldBe(0.0, tolerance: 1e-12);
        problem.Evaluate(refined)[0].ShouldBe(0.0, tolerance: 1e-12);
        refined.ShouldNotBeSameAs(expression);
    }

    [Fact]
    public void UnderAnImprovementCheck_ANonImprovingFitIsRejected()
    {
        var problem = CreateProblem(useLinearScaling: true);
        var expression = (Parameter(0.25) * Variable("x") + Parameter(-0.5)).Build();

        var refiner = new NumericParameterFittingRefiner { MaximumIterations = 100 }.CheckedForImprovement();
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<ExpressionTree, ExpressionTreeSearchSpace, SymbolicRegressionProblem>(refiner, problem);

        var refined = executor.Refine([expression], RandomNumberGenerator.Create(42));

        refined.ShouldHaveSingleItem().ShouldBeSameAs(expression);
    }

    [Fact]
    public void UnderAnImprovementCheck_AnImprovingFitIsAccepted()
    {
        var problem = CreateProblem();
        var expression = (Parameter(0.25) * Variable("x") + Parameter(-0.5)).Build();

        var refiner = new NumericParameterFittingRefiner { MaximumIterations = 100 }.CheckedForImprovement();
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<ExpressionTree, ExpressionTreeSearchSpace, SymbolicRegressionProblem>(refiner, problem);

        var refined = executor.Refine([expression], RandomNumberGenerator.Create(42));

        Predictions(refined.ShouldHaveSingleItem(), problem).ShouldBe(Targets, tolerance: 1e-8);
    }

    // The best slope for the problem's y = 2x + 3 lies outside the bounds.
    [Fact]
    public void RefineCandidate_WhenTheResultIsOutsideTheBounds_ReturnsTheSameInstance()
    {
        var problem = CreateProblem();
        var expression = (Parameter(0.25, maximum: 1.0) * Variable("x") + Parameter(-0.5)).Build();

        Refine(new NumericParameterFittingRefiner { MaximumIterations = 100 }, problem, expression).ShouldBeSameAs(expression);
    }

    // A solve that does not converge describes one candidate, so only that candidate is left as it was.
    [Fact]
    public void Refine_WhenOneCandidateCannotBeSolved_LeavesItAloneAndStillFitsTheOthers()
    {
        var problem = CreateProblem();
        var unsolvable = (Constant(1.0) / Parameter(0.0)).Build();
        var fittable = (Parameter(0.25) * Variable("x") + Parameter(-0.5)).Build();

        var refined = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<ExpressionTree, ExpressionTreeSearchSpace, SymbolicRegressionProblem>(new NumericParameterFittingRefiner { MaximumIterations = 100 }, problem)
            .Refine([unsolvable, fittable], RandomNumberGenerator.Create(42));

        refined[0].ShouldBeSameAs(unsolvable);
        Predictions(refined[1], problem).ShouldBe(Targets, tolerance: 1e-8);
    }

    [Fact]
    public void Refine_WhenAParameterInfluencesAFunctionWithoutDerivative_LeavesTheCandidateAloneAndStillFitsTheOthers()
    {
        var problem = CreateProblem();
        var hinge = Symbols.Function("hinge", x => Math.Max(x, 0.0));
        var rounded = (Parameter(0.25) + Floor(Parameter(0.5) * Variable("x"))).Build();
        var external = hinge.Call(Parameter(0.25) * Variable("x")).Build();
        var fittable = (Parameter(0.25) * Variable("x") + Parameter(-0.5)).Build();

        var refined = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<ExpressionTree, ExpressionTreeSearchSpace, SymbolicRegressionProblem>(new NumericParameterFittingRefiner { MaximumIterations = 100 }, problem)
            .Refine([rounded, external, fittable], RandomNumberGenerator.Create(42));

        refined[0].ShouldBeSameAs(rounded);
        refined[1].ShouldBeSameAs(external);
        Predictions(refined[2], problem).ShouldBe(Targets, tolerance: 1e-8);
    }

    // An unbound variable describes the configuration rather than the candidate, so every affected candidate would
    // fail the same way.
    [Fact]
    public void Refine_WithAVariableTheFittingDataDoesNotSupply_Throws()
    {
        var problem = CreateProblem();
        var expression = (Parameter(0.25) * Variable("missing") + Parameter(-0.5)).Build();

        Should.Throw<ArgumentException>(() => Refine(new NumericParameterFittingRefiner { MaximumIterations = 100 }, problem, expression))
            .Message.ShouldContain("missing");
    }

    [Fact]
    public void RefineCandidate_WithoutAColumnForAVariable_ReportsTheDataThatLacksIt()
    {
        var problem = CreateProblem();
        var otherData = new RegressionData(new DataFrame([new Series<double>("z", [1.0, 2.0])]), new Series<double>("y", [5.0, 10.0]));
        var refiner = new NumericParameterFittingRefiner { MaximumIterations = 100 };

        Should.Throw<ArgumentException>(() => Refine(refiner, problem, (Parameter(0.25) * Variable("missing")).Build()))
            .ParamName.ShouldBe("problem");
        Should.Throw<ArgumentException>(() => Refine(refiner with { FittingData = otherData }, problem, (Parameter(0.25) * Variable("x")).Build()))
            .ParamName.ShouldBe("FittingData");
    }

    [Fact]
    public void AVariableTheFittingDataDoesNotSupply_IsRejectedBeforeTheRunStarts()
    {
        var problem = new SymbolicRegressionProblem(
            new RegressionData(
                new DataFrame([Series<double>.FromOwnedArray("x", [.. Inputs])]),
                Series<double>.FromOwnedArray("y", [.. Targets])),
            Metrics.MSE,
            new ExpressionTreeSearchSpace(
                maximumLength: 15,
                maximumDepth: 4,
                operations: Symbols.MinimalOperations,
                variables: ["x"],
                constants: [Symbols.Parameter()]));
        // The refiner fits against data that has no "x" column, so every candidate using the variable would fail alike.
        var fittingData = new RegressionData(
            new DataFrame([Series<double>.FromOwnedArray("other", [.. Inputs])]),
            Series<double>.FromOwnedArray("y", [.. Targets]));
        var algorithm = new GeneticAlgorithm<ExpressionTree>
        {
            PopulationSize = 4,
            Creator = new GrowTreeCreator(),
            Crossover = new SubtreeCrossover(),
            Mutator = new SubtreeMutator(),
            Selector = RandomSelector.For(problem),
            MaximumGenerations = 2,
            Refiner = new NumericParameterFittingRefiner { MaximumIterations = 5, FittingData = fittingData }
        };

        Should.Throw<InvalidOperationException>(() => algorithm.CreateRun(problem, RandomNumberGenerator.Create(42)))
            .Message.ShouldContain("Refiner.FittingData: must supply the variables of the search space. Column 'x' is missing.");
    }

    [Fact]
    public void CancelingTheToken_EndsOneFit()
    {
        using var cancellation = new CancellationTokenSource();
        var expression = (Parameter(0.25) * Variable("x")).Build();
        var refiner = ResolutionScope.Create(cancellation.Token)
            .For<ExpressionTree, ExpressionTreeSearchSpace, SymbolicRegressionProblem>(CreateProblem())
            .Resolve(new NumericParameterFittingRefiner());

        Should.Throw<OperationCanceledException>(() => refiner.Refine(new CancelingBatch(expression, cancellation.Cancel), RandomNumberGenerator.Create(42)));
    }

    // Cancels when its only candidate is read. The batch has checked the token by then, so only the fit can notice.
    private sealed class CancelingBatch(ExpressionTree candidate, Action cancel) : IReadOnlyList<ExpressionTree>
    {
        public int Count => 1;

        public ExpressionTree this[int index]
        {
            get
            {
                cancel();
                return candidate;
            }
        }

        public IEnumerator<ExpressionTree> GetEnumerator() => throw new NotSupportedException();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private static readonly double[] Inputs = [-2.0, -1.0, 0.0, 1.0, 2.0];
    private static readonly double[] Targets = [-1.0, 1.0, 3.0, 5.0, 7.0];

    private static ExpressionTree Refine(NumericParameterFittingRefiner refiner, SymbolicRegressionProblem problem, ExpressionTree expression) =>
        refiner.RefineCandidate(expression, RandomNumberGenerator.Create(42), problem.SearchSpace, problem);

    private static double[] Predictions(ExpressionTree expression, SymbolicRegressionProblem problem) =>
        ExpressionInterpreter.Interpret(expression.Compile(optimize: false), problem.TrainingData.Inputs);

    private static SymbolicRegressionProblem CreateProblem(bool useLinearScaling = false) =>
        new(
            new RegressionData(
                new DataFrame([Series<double>.FromOwnedArray("x", [.. Inputs])]),
                Series<double>.FromOwnedArray("y", [.. Targets])),
            Metrics.MSE,
            new ExpressionTreeSearchSpace(
                maximumLength: 31,
                maximumDepth: 6,
                operations: Symbols.MinimalOperations,
                variables: ["x"],
                constants: [Symbols.Constant(2.0)]),
            useLinearScaling);

    // Only an expression that holds a number to fit beside the variable reads the fitting data.
    [Theory]
    [InlineData("fittable", 2, true)]
    [InlineData("fittable", 1, false)]
    [InlineData("equal bounds", 2, false)]
    [InlineData("integer", 2, false)]
    public void AVariableTheFittingDataDoesNotSupply_MattersOnlyIfAFunctionHoldsANumberToFit(string kind, int maximumLength, bool isRejected)
    {
        var scaled = Symbols.Define("scaled", x => x * kind switch
        {
            "integer" => Parameter(1),
            "equal bounds" => Parameter(1.0, minimum: 1.0, maximum: 1.0),
            _ => Parameter(1.0)
        });
        ValidateWithoutTheVariable(new ExpressionTreeSearchSpace(maximumLength, 3, [scaled], ["x"], constants: []), isRejected);
    }

    [Fact]
    public void AVariableTheFittingDataDoesNotSupply_DoesNotMatterForAnIntegerTerminal()
    {
        ValidateWithoutTheVariable(new ExpressionTreeSearchSpace(5, 3, Symbols.MinimalOperations, ["x"], constants: [Symbols.Parameter(1)]), isRejected: false);
        ValidateWithoutTheVariable(new ExpressionTreeSearchSpace(5, 3, Symbols.MinimalOperations, ["x"], constants: [Symbols.Parameter(1.0)]), isRejected: true);
    }

    private static void ValidateWithoutTheVariable(ExpressionTreeSearchSpace searchSpace, bool isRejected)
    {
        var target = Series<double>.FromOwnedArray("y", [.. Targets]);
        var problem = new SymbolicRegressionProblem(new RegressionData(new DataFrame([Series<double>.FromOwnedArray("x", [.. Inputs])]), target), Metrics.MSE, searchSpace);
        var refiner = new NumericParameterFittingRefiner { FittingData = new RegressionData(new DataFrame([Series<double>.FromOwnedArray("other", [.. Inputs])]), target) };

        void CreateRun() => ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<ExpressionTree, ExpressionTreeSearchSpace, SymbolicRegressionProblem>(refiner, problem);

        if (isRejected)
            Should.Throw<InvalidOperationException>(CreateRun).Message.ShouldContain("Column 'x' is missing.");
        else
            Should.NotThrow(CreateRun);
    }
}
