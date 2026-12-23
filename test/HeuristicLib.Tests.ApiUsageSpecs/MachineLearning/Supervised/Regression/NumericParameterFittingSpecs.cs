using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Analysis;
using HEAL.HeuristicLib.Data;
using HEAL.HeuristicLib.Encodings.SymbolicExpressions;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Inspection;
using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Evaluators;
using HEAL.HeuristicLib.Problems.MachineLearning;
using HEAL.HeuristicLib.Random;
using static HEAL.HeuristicLib.Encodings.SymbolicExpressions.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.MachineLearning;

// Shows how symbolic regression fits the numeric parameters of its candidates.
// Genetic programming searches for the structure of an expression, and is poor at tuning the numeric values
// inside it, because it can only reach them through random perturbation. Numeric parameter fitting solves those
// values directly by nonlinear least squares, so the search can spend its effort on structure. The literature calls
// this parameter identification; PySR and HeuristicLab call it constant optimization.
public class NumericParameterFittingSpecs
{
    // The plain configuration: hand the algorithm a refiner and it fits every candidate's parameters before
    // evaluating it. The fitted expression is kept, which is the Lamarckian arrangement.
    [Fact]
    public void FittingNumericParametersDuringASymbolicRegressionRun()
    {
        var problem = CreateProblem();

        var algorithm = CreateAlgorithm(problem) with
        {
            Refiner = new NumericParameterFittingRefiner { MaximumIterations = 10 }
        };

        var bestError = BestMeanSquaredError(algorithm, problem);

        // The same run without a refiner, to show what the fitting is worth. Both use the same seed, so the search
        // makes the same structural decisions and only the numeric values differ.
        var bestErrorWithoutFitting = BestMeanSquaredError(CreateAlgorithm(problem), problem);

        bestError.ShouldBeLessThan(bestErrorWithoutFitting);
    }

    // Fitting never edits a candidate in place. It returns a new expression with the fitted values and leaves the
    // original as it was, so a caller that refines a candidate directly still holds the unfitted one.
    [Fact]
    public void FittingReturnsANewExpressionAndLeavesTheOriginalUnchanged()
    {
        var problem = CreateProblem();
        var original = (Constant(1.0) * Variable("x") + Constant(0.0)).Build();

        var fitted = new NumericParameterFittingRefiner { MaximumIterations = 10 }
            .RefineCandidate(original, RandomNumberGenerator.Create(42), problem.SearchSpace, problem, TestContext.Current.CancellationToken);

        ConstantValues(fitted).ShouldBe([2.5, 1.3], tolerance: 1e-6);
        ConstantValues(original).ShouldBe([1.0, 0.0]);
    }

    // Fitting minimizes squared error against the raw targets, which is not necessarily the problem's objective. Wrap
    // the refiner in an improvement check to keep a fitted candidate only when it actually improves that objective.
    // Passing the algorithm's own evaluator to the check makes its two comparison evaluations share that evaluator's
    // executor, so they count against the same budget and hit the same cache. Leaving the evaluator unset
    // gives the check a private one, whose evaluations stay invisible to budgets and analysis.
    [Fact]
    public void KeepingAFittedCandidateOnlyWhenItImprovesTheObjective()
    {
        var problem = CreateProblem();
        var evaluator = new ProblemEvaluator<ExpressionTree>();

        var algorithm = CreateAlgorithm(problem) with
        {
            Evaluator = evaluator,
            Refiner = new NumericParameterFittingRefiner { MaximumIterations = 10 }
                .CheckedForImprovement(evaluator)
        };

        var result = algorithm.RunToCompletion(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);

        result.Population.EvaluatedCandidates.ShouldNotBeEmpty();
    }

    // Fitting every candidate is expensive, so a run may fit only some of them. That needs no setting on the refiner:
    // applying an operator at a rate is ordinary composition, and every refiner has it.
    [Fact]
    public void FittingOnlyAProportionOfTheCandidates()
    {
        var problem = CreateProblem();

        var algorithm = CreateAlgorithm(problem) with
        {
            Refiner = new NumericParameterFittingRefiner().AppliedAtRate(0.25)
        };

        var result = algorithm.RunToCompletion(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);

        result.Population.EvaluatedCandidates.ShouldNotBeEmpty();
    }

    // Fitting on a subset of the rows trades accuracy for solver time. Supply the rows explicitly rather than a
    // percentage, so the run records which rows were fitted.
    [Fact]
    public void FittingAgainstASubsetOfTheTrainingRows()
    {
        var problem = CreateProblem();
        var everySecondRow = SubsetOfEverySecondRow(problem.TrainingData);

        var algorithm = CreateAlgorithm(problem) with
        {
            Refiner = new NumericParameterFittingRefiner { FittingData = everySecondRow }
        };

        var result = algorithm.RunToCompletion(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);

        result.Population.EvaluatedCandidates.ShouldNotBeEmpty();
    }

    private static double BestMeanSquaredError(
        GeneticAlgorithm<ExpressionTree> algorithm,
        SymbolicRegressionProblem problem)
    {
        var state = algorithm.RunToCompletion(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);
        return state.Population.EvaluatedCandidates.Min(candidate => candidate.ObjectiveVector[0]);
    }

    private static double[] ConstantValues(ExpressionTree expression) =>
        [.. expression.TraversePreOrder().OfType<NumericConstantExpressionNode>().Select(node => node.Value)];

    private static SymbolicRegressionProblem CreateProblem()
    {
        // y = 2.5 * x + 1.3, which needs both a scale and an offset that the search has to get numerically right.
        var x = Enumerable.Range(0, 40).Select(index => (index - 20) * 0.25).ToArray();
        var y = x.Select(value => (2.5 * value) + 1.3).ToArray();

        var data = new RegressionData(
            new DataFrame([Series<double>.FromOwnedArray("x", x)]),
            Series<double>.FromOwnedArray("y", y));

        var evolvableConstant = new EvolvableConstantSymbol(
            new UniformDoubleDistribution(-5.0, 5.0),
            new AdditiveNumericPerturbation(new NormalDoubleDistribution(0.0, 1.0)));

        var searchSpace = new ExpressionTreeSearchSpace(
            maximumLength: 15,
            maximumDepth: 5,
            operations: [Symbols.Addition, Symbols.Subtraction, Symbols.Multiplication],
            variables: ["x"],
            constants: [evolvableConstant]);

        return new SymbolicRegressionProblem(data, Metrics.MSE, searchSpace);
    }

    // Whether refinement effort counts against the run's evaluation budget is decided by one thing: whether the
    // algorithm and the improvement check hold the same evaluator object. Executors resolve by reference, so
    // one object means one counter. Sharing it makes the budget describe total effort including refinement; leaving the
    // check on its own evaluator keeps refinement outside the budget. Neither is a hidden default, and both are here.
    [Fact]
    public void DecidingWhetherRefinementEffortCountsAgainstTheEvaluationBudget()
    {
        var problem = CreateProblem();
        var sharedEvaluator = new ProblemEvaluator<ExpressionTree>();
        var sharedCounter = new Counter();
        var algorithmEvaluator = new ProblemEvaluator<ExpressionTree>();
        var ownCounter = new Counter();

        var sharing = CreateAlgorithm(problem) with
        {
            Evaluator = sharedEvaluator,
            Refiner = new NumericParameterFittingRefiner().CheckedForImprovement(sharedEvaluator)
        };
        var notSharing = CreateAlgorithm(problem) with
        {
            Evaluator = algorithmEvaluator,
            Refiner = new NumericParameterFittingRefiner().CheckedForImprovement()
        };

        var sharedRun = sharing.CreateRun(problem, RandomNumberGenerator.Create(42), [sharedEvaluator.Invocations.CountingCandidates(sharedCounter)], cancellationToken: TestContext.Current.CancellationToken);
        sharedRun.Complete();
        var ownRun = notSharing.CreateRun(problem, RandomNumberGenerator.Create(42), [algorithmEvaluator.Invocations.CountingCandidates(ownCounter)], cancellationToken: TestContext.Current.CancellationToken);
        ownRun.Complete();

        // The shared counter saw the algorithm's evaluations plus the two comparison evaluations per refined candidate.
        // The private one saw only the algorithm's, over the very same search.
        sharedRun.Result(sharedCounter).CurrentCount.ShouldBeGreaterThan(ownRun.Result(ownCounter).CurrentCount);
    }

    private static GeneticAlgorithm<ExpressionTree> CreateAlgorithm(
        SymbolicRegressionProblem problem) =>
        new()
        {
            PopulationSize = 30,
            MaximumGenerations = 10,
            Creator = new RampedHalfAndHalfTreeCreator(),
            Crossover = new SubtreeCrossover(),
            Mutator = ChoosePerItemOperator.Create(
                new NodeReplacementMutator(),
                new LocalPerturbationMutator(),
                new SubtreeMutator()),
            MutationRate = 0.25,
            Selector = TournamentSelector.For(problem, tournamentSize: 3),
            Elites = 1
        };

    private static RegressionData SubsetOfEverySecondRow(RegressionData data)
    {
        var x = data.Inputs.Get<double>("x").Values.ToArray().Where((_, index) => index % 2 == 0).ToArray();
        var y = data.Target.Values.ToArray().Where((_, index) => index % 2 == 0).ToArray();

        return new RegressionData(
            new DataFrame([Series<double>.FromOwnedArray("x", x)]),
            Series<double>.FromOwnedArray("y", y));
    }
}
