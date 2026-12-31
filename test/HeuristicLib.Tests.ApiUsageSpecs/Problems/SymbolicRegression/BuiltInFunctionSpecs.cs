using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.SymbolicRegression;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.SymbolicRegression;

// Shows formulas that decide, read whole arrays, and use more functions than arithmetic.
public class BuiltInFunctionSpecs
{
    [Fact]
    public void AFormulaSelectsBetweenTwoValues()
    {
        var (speed, isBraking) = (Variable("speed"), Variable("isBraking"));
        var table = new DataFrame([new Series<double>("speed", [2.0, 12.0, 30.0]), new Series<bool>("isBraking", [false, false, true])]);

        // Operators compare numbers and combine conditions.
        var drag = Where(speed > Constant(10.0) & !isBraking, Square(speed), Constant(0.0)).Build();

        drag.Evaluate<double>(table).GetValues().ToArray().ShouldBe([0.0, 144.0, 0.0]);
        drag.ToInfixString().ShouldBe("where(and(greater(speed, 10), not(isBraking)), square(speed), 0)");
    }

    // `Where` calculates both values. `If` calculates only the one that applies, so the other one cannot fail.
    [Fact]
    public void AFormulaCalculatesOnlyTheBranchThatApplies()
    {
        var (parts, total) = (Variable("parts"), Variable("total"));
        var table = new DataFrame([new Series<double>("total", [10.0, 7.0, 9.0]), new Series<int>("parts", [4, 0, 2])]);

        var portion = If(NotEqual(parts, Constant(0)), ToInt32(total / parts), Constant(-1)).Build();

        portion.Evaluate<int>(table).GetValues().ToArray().ShouldBe([2, -1, 4]);
        // The division by zero gives infinity, which is not an integer.
        Should.Throw<OverflowException>(
            () => Where(NotEqual(parts, Constant(0)), ToInt32(total / parts), Constant(-1)).Build().Evaluate(table));
    }

    // A comparison of an array gives one truth value for each element, and a reduction combines them again.
    [Fact]
    public void AFormulaReducesAnArray()
    {
        var spectrum = Variable("spectrum");
        var table = new DataFrame([Series.FromRows("spectrum", [[1.0, 3.0, 2.0], [0.5, 0.0, 0.5]])]);

        ArgMax(spectrum).Build().Evaluate<int>(table).GetValues().ToArray().ShouldBe([1, 0]);
        Any(spectrum > Constant(2.5)).Build().Evaluate<bool>(table).GetValues().ToArray().ShouldBe([true, false]);
        (spectrum / Sum(spectrum)).Build().Evaluate<double>(table).Data[1..].AsSpan().ToArray().ShouldBe([0.5, 0.0, 0.5]);
    }

    // A search treats every variable as one number. The refiner reads the types from the data, so it can also fit a
    // formula that reads arrays.
    [Fact]
    public void ParametersAreFittedThroughAnArray()
    {
        var expression = (Parameter("a", 1.0) * Mean(Variable("spectrum")) + Parameter("b", 0.0)).Build();
        var inputs = new DataFrame([Series.FromRows("spectrum", [[0.0, 2.0], [2.0, 4.0], [4.0, 8.0]])]);
        var data = new RegressionData(inputs, new Series<double>("y", [3.0, 7.0, 13.0]));

        var searchSpace = new ExpressionTreeSearchSpace(maximumLength: 10, maximumDepth: 5, Symbols.MinimalOperations, variables: []);
        var problem = new SymbolicRegressionProblem(data, searchSpace);

        var fitted = new NumericParameterFittingRefiner { MaximumIterations = 20 }
            .RefineCandidate(expression, RandomNumberGenerator.Create(42), searchSpace, problem, TestContext.Current.CancellationToken);

        // The means are 1, 3 and 6, and y = 2 * mean + 1.
        fitted.GetParameters<double>().GetValues().ShouldBe([2.0, 1.0], tolerance: 1e-6);
    }

    [Fact]
    public void ASearchUsesEveryFunctionOfNumbers()
    {
        double[] x = [.. Enumerable.Range(0, 40).Select(i => (i - 20) * 0.25)];
        var data = new RegressionData(new DataFrame([new Series<double>("x", x)]), new Series<double>("y", x.Select(value => Math.Max(value, 1.0))));
        var searchSpace = new ExpressionTreeSearchSpace(maximumLength: 15, maximumDepth: 5, Symbols.NumericOperations, variables: ["x"]);
        var problem = new SymbolicRegressionProblem(data, Metrics.MSE, searchSpace);
        var algorithm = GeneticAlgorithm.Create(
            new RampedHalfAndHalfTreeCreator(),
            new SubtreeCrossover(),
            new SubtreeMutator(),
            selector: TournamentSelector.For(problem, tournamentSize: 3),
            populationSize: 200,
            maximumGenerations: 20,
            mutationRate: 0.25);

        var result = algorithm.RunToCompletion(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);

        // The variance of y, which is the error of the best constant, is about 2.
        result.Population.EvaluatedCandidates.Min(candidate => candidate.ObjectiveVector[0]).ShouldBeLessThan(0.5);
    }
}
