#region problem-function-imports
using HEAL.HeuristicLib;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.RealVectors;
#endregion problem-function-imports
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.Knapsack;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Permutations;
using HEAL.HeuristicLib.QuadraticAssignment;
using HEAL.HeuristicLib.TestFunctions;
using HEAL.HeuristicLib.TravelingSalesman;
using UniformDistributedCreator = HEAL.HeuristicLib.RealVectors.UniformDistributedCreator;

namespace HEAL.HeuristicLib.Tests.Docs.Fundamentals;

public sealed class ProblemDocumentationSpecs
{
    [Fact]
    public void AFunctionProblemEvaluatesItsFunction()
    {
        #region problem-function
        var searchSpace = new BoundedRealVectorSearchSpace(
            length: 3,
            minimum: [-10.0],
            maximum: [10.0]);

        var problem = FuncProblem.Create(
            evaluateFunc: (RealVector candidate) => candidate.Sum(x => x * x),
            encoding: searchSpace,
            objective: SingleObjective.Minimize);
        #endregion problem-function

        Evaluate(problem, new RealVector(0, 0, 0)).ShouldBe(0);
        Evaluate(problem, new RealVector(1, 2, 3)).ShouldBe(14);
    }

    [Fact]
    public void ACreatorTakesItsBoundsFromTheRunUnlessTheyArePinned()
    {
        var problem = new TestFunctionProblem(new RastriginFunction(dimension: 4));

        #region problem-creator
        var creator = new UniformDistributedCreator();
        var pinnedCreator = new UniformDistributedCreator(problem.SearchSpace);
        #endregion problem-creator

        creator.Minimum.ShouldBeNull();
        pinnedCreator.Minimum.ShouldBe(problem.SearchSpace.Minimum);
        pinnedCreator.Maximum.ShouldBe(problem.SearchSpace.Maximum);
    }

    [Fact]
    public void BuiltInProblemsAreCreatedFromTheirData()
    {
        double[,] flowValues = { { 0, 3 }, { 1, 0 } };
        double[,] distanceValues = { { 0, 5 }, { 5, 0 } };

        #region built-in-problems
        var ackley = new TestFunctionProblem(new AckleyFunction(dimension: 10));
        var shifted = new TestFunctionProblem(
            new ShiftedTestFunction(new RealVector(1.0, -2.0), new SphereFunction(dimension: 2)));
        var twoObjectives = new Zdt1(dimension: 30).AsProblem();

        var tour = new TravelingSalesmanProblem(
            new TravelingSalesmanCoordinatesData([(0, 0), (0, 3), (4, 3), (4, 0)]));
        var layout = new QuadraticAssignmentProblem(
            new QuadraticAssignmentProblemData(new RealMatrix(flowValues), new RealMatrix(distanceValues)));
        var knapsack = new KnapsackProblem(weights: [12, 2, 1, 4, 1], values: [4, 2, 1, 10, 2], capacity: 15);
        #endregion built-in-problems

        ackley.SearchSpace.Length.ShouldBe(10);
        ackley.SearchSpace.GetMaximum(0).ShouldBe(32.768);
        Evaluate(ackley, new RealVector(new double[10])).ShouldBe(0, tolerance: 1e-12);
        twoObjectives.Objective.Directions.Length.ShouldBe(2);
        Evaluate(tour, Permutation.Range(4)).ShouldBe(14);
        // Facility pairs in both directions: 3 * 5 + 1 * 5.
        Evaluate(layout, Permutation.Range(2)).ShouldBe(20);
        // All items except the heaviest fit. All five weigh 5 more than the capacity.
        Evaluate(knapsack, [false, true, true, true, true]).ShouldBe(15);
        Evaluate(knapsack, [true, true, true, true, true]).ShouldBe(-5);
        // Shifting by s moves the optimum of the sphere to -s.
        Evaluate(shifted, new RealVector(-1.0, 2.0)).ShouldBe(0);
        // The optimum of the Rosenbrock function lies at one, so a shift by 0.5 moves it to 0.5.
        var shiftedRosenbrock = new TestFunctionProblem(
            new ShiftedTestFunction(new RealVector(0.5, 0.5), new RosenbrockFunction(dimension: 2)));
        Evaluate(shiftedRosenbrock, new RealVector(0.5, 0.5)).ShouldBe(0);
        Should.Throw<ArgumentOutOfRangeException>(() => new Zdt5(30));
        Should.Throw<ArgumentOutOfRangeException>(() => new Zdt5(36));
        new Zdt5(35).SearchSpace.Length.ShouldBe(35);
    }

    [Fact]
    public void TheDefaultDomainsOfTheTestFunctionsAreTheDocumentedOnes()
    {
        Bounds(new SphereFunction(2)).ShouldBe((-5.12, 5.12));
        Bounds(new RastriginFunction(2)).ShouldBe((-5.12, 5.12));
        Bounds(new RosenbrockFunction(2)).ShouldBe((-2.048, 2.048));
        Bounds(new AckleyFunction(2)).ShouldBe((-32.768, 32.768));
        Bounds(new GriewankFunction(2)).ShouldBe((-600, 600));
    }

    [Fact]
    public async Task AQuadraticAssignmentProblemRunsWithRecommendedOperators()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var random = RandomNumberGenerator.Create(seed: 1);
        var layout = new QuadraticAssignmentProblem(new QuadraticAssignmentProblemData(
            new RealMatrix(new double[,] { { 0, 3, 1 }, { 1, 0, 2 }, { 2, 2, 0 } }),
            new RealMatrix(new double[,] { { 0, 5, 1 }, { 5, 0, 2 }, { 1, 2, 0 } })));

        var state = await GeneticAlgorithm.For(layout, populationSize: 10, maximumGenerations: 3)
            .RunToCompletionAsync(layout, random, cancellationToken: cancellationToken);

        state.Population.EvaluatedCandidates.Count.ShouldBe(10);
    }

    private static (double Minimum, double Maximum) Bounds(ITestFunction function)
    {
        var searchSpace = new TestFunctionProblem(function).SearchSpace;
        return (searchSpace.GetMinimum(0), searchSpace.GetMaximum(0));
    }

    private static double Evaluate<TSelf, TCandidate, TSearchSpace>(SingleSolutionProblem<TSelf, TCandidate, TSearchSpace> problem, TCandidate candidate)
        where TSelf : Problem<TSelf, TCandidate, TSearchSpace>
        where TSearchSpace : class, HEAL.HeuristicLib.ISearchSpace<TCandidate>
    {
        return problem.Evaluate(candidate, RandomNumberGenerator.Create(seed: 0), TestContext.Current.CancellationToken)[0];
    }
}
