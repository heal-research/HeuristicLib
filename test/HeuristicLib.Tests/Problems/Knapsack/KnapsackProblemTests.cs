using HEAL.HeuristicLib.BoolVectors;
using HEAL.HeuristicLib.Knapsack;
using HEAL.HeuristicLib.RealVectors;

namespace HEAL.HeuristicLib.Tests.Knapsack;

public class KnapsackProblemTests
{
    // Weights 1, 2 and 4 make every selection weigh something else. Their values are not in the same order.
    private static KnapsackProblem CreateProblem(double capacity) => new([1, 2, 4], [30, 10, 20], capacity);

    // Partitions of the total weight for a capacity of 5: nothing packed, below, exactly at and above the capacity.
    [Theory]
    [InlineData(new[] { false, false, false }, 0)]
    [InlineData(new[] { true, false, false }, 30)]
    [InlineData(new[] { true, true, false }, 30 + 10)]
    [InlineData(new[] { true, false, true }, 30 + 20)]
    [InlineData(new[] { false, true, true }, 5 - (2 + 4))]
    [InlineData(new[] { true, true, true }, 5 - (1 + 2 + 4))]
    public void Evaluate_IsTheValueOrTheNegativeExcessWeight(bool[] selection, double expected)
    {
        Evaluate(CreateProblem(capacity: 5), selection).ShouldBe(expected);
    }

    [Fact]
    public void Evaluate_JustAboveTheCapacity_IsNegative()
    {
        Evaluate(CreateProblem(Math.BitDecrement(5.0)), [true, false, true]).ShouldBe(Math.BitDecrement(5.0) - 5);
    }

    [Fact]
    public void Evaluate_WithoutItems_IsZero()
    {
        Evaluate(new KnapsackProblem([], [], capacity: 5), []).ShouldBe(0);
    }

    // A capacity of zero holds only items without weight.
    [Theory]
    [InlineData(new[] { true, false }, 3)]
    [InlineData(new[] { false, true }, 0 - 2)]
    public void Evaluate_WithoutCapacity_PacksOnlyItemsWithoutWeight(bool[] selection, double expected)
    {
        Evaluate(new KnapsackProblem([0, 2], [3, 5], capacity: 0), selection).ShouldBe(expected);
    }

    // Unusual numbers follow IEEE arithmetic. An undefined weight counts only when its item is packed.
    [Theory]
    [InlineData(double.NaN, 5, new[] { true, true }, double.NaN)]
    [InlineData(double.NaN, 5, new[] { false, true }, 20)]
    [InlineData(double.PositiveInfinity, 5, new[] { true, true }, double.NegativeInfinity)]
    [InlineData(double.PositiveInfinity, double.PositiveInfinity, new[] { true, true }, 10 + 20)]
    [InlineData(1, -1, new[] { false, false }, -1)]
    [InlineData(1, -1, new[] { true, false }, -1 - 1)]
    public void Evaluate_WithUnusualNumbers_FollowsTheFormula(double firstWeight, double capacity, bool[] selection, double expected)
    {
        Evaluate(new KnapsackProblem([firstWeight, 2], [10, 20], capacity), selection).ShouldBe(expected);
    }

    [Fact]
    public void Problem_MaximizesOverOneBitPerItem()
    {
        var problem = CreateProblem(capacity: 5);

        problem.Objective.ShouldBe(SingleObjective.Maximize);
        problem.SearchSpace.ShouldBe(new BoolVectorSearchSpace(3));
        problem.Weights.ShouldBe([1, 2, 4]);
        problem.Values.ShouldBe([30, 10, 20]);
        problem.Capacity.ShouldBe(5);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void Constructor_RejectsAnotherNumberOfValuesThanWeights(int values)
    {
        Should.Throw<ArgumentException>(() => new KnapsackProblem([1, 2, 4], new RealVector(new double[values]), capacity: 5))
            .ParamName.ShouldBe("values");
    }

    // The optimum comes from trying all 2^12 selections with integer arithmetic.
    [Fact]
    public void GeneticAlgorithm_FindsTheBestSelection()
    {
        int[] weights = [23, 31, 29, 44, 53, 38, 63, 85, 89, 82, 17, 26];
        int[] values = [92, 57, 49, 68, 60, 43, 67, 84, 87, 72, 31, 35];
        const int capacity = 165;
        var optimum = Enumerable.Range(0, 1 << weights.Length)
            .Select(selection => Enumerable.Range(0, weights.Length).Where(item => (selection >> item & 1) == 1).ToArray())
            .Where(packed => packed.Sum(item => weights[item]) <= capacity)
            .Max(packed => packed.Sum(item => values[item]));
        var problem = new KnapsackProblem(
            new(weights.Select(weight => (double)weight)), new(values.Select(value => (double)value)), capacity);
        var algorithm = GeneticAlgorithm.Create(new RandomBoolVectorCreator(), new BitUniformCrossover(), new BitFlipMutator(),
            populationSize: 50, maximumGenerations: 200, mutationRate: 1);

        var state = algorithm.RunToCompletion(
            problem, RandomNumberGenerator.Create(1), cancellationToken: TestContext.Current.CancellationToken);

        state.Population.EvaluatedCandidates.Max(candidate => candidate.ObjectiveVector[0]).ShouldBe(optimum);
    }

    private static double Evaluate(KnapsackProblem problem, bool[] selection) =>
        problem.Evaluate(BoolVector.Create(selection), RandomNumberGenerator.Create(0), TestContext.Current.CancellationToken)[0];
}
