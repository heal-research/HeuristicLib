using HEAL.HeuristicLib.Encodings.SymbolicExpressions;
using HEAL.HeuristicLib.PythonInterop;

namespace HEAL.HeuristicLib.Tests.Scenarios.PythonInterop;

public sealed class InteractiveSymbolicRegressionTests
{
    [Fact]
    public void Run_SupportsLinearScaling()
    {
        var callbackCount = 0;
        var algorithm = CreateAlgorithm();

        var population = InteractiveSymbolicRegression.Run(
            [-1.0, 0.0, 1.0, 2.0],
            [-1.0, 0.0, 1.0, 2.0],
            (trees, objectives) =>
            {
                callbackCount++;
                return objectives.Select(objective => objective.ToArray()).ToArray();
            },
            algorithm,
            Symbols,
            TreeLength,
            TreeDepth,
            useLinearScaling: true,
            Seed,
            TestContext.Current.CancellationToken);

        population.EvaluatedCandidates.Count.ShouldBe(algorithm.PopulationSize);
        callbackCount.ShouldBe(1);
    }

    [Fact]
    public void Run_FitsNumericParametersWhenEnabled()
    {
        var callbackCount = 0;
        var algorithm = CreateAlgorithm().WithParameterValue("Refiner.MaximumIterations", 5);

        var population = InteractiveSymbolicRegression.Run(
            [-1.0, 0.0, 1.0, 2.0],
            [-1.0, 0.0, 1.0, 2.0],
            (trees, objectives) =>
            {
                callbackCount++;
                return objectives.Select(objective => objective.ToArray()).ToArray();
            },
            algorithm,
            Symbols,
            TreeLength,
            TreeDepth,
            useLinearScaling: false,
            Seed,
            TestContext.Current.CancellationToken);

        population.EvaluatedCandidates.Count.ShouldBe(algorithm.PopulationSize);
        callbackCount.ShouldBe(1);
    }

    [Fact]
    public void Run_ReturnsModernExpressionPopulation()
    {
        var callbackCount = 0;
        var algorithm = CreateAlgorithm();

        var population = InteractiveSymbolicRegression.Run(
            [-1.0, 0.0, 1.0, 2.0],
            [-1.0, 0.0, 1.0, 2.0],
            (trees, objectives) =>
            {
                trees.Length.ShouldBe(algorithm.PopulationSize);
                callbackCount++;
                return objectives.Select(objective => objective.ToArray()).ToArray();
            },
            algorithm,
            Symbols,
            TreeLength,
            TreeDepth,
            useLinearScaling: false,
            Seed,
            TestContext.Current.CancellationToken);

        population.EvaluatedCandidates.Count.ShouldBe(algorithm.PopulationSize);
        callbackCount.ShouldBe(1);
    }

    private const int TreeLength = 7;
    private const int TreeDepth = 3;
    private const int Seed = 42;
    private static readonly string[] Symbols = ["add", "mul", "constant", "variable"];

    // Sets the settings by path, as Python does.
    private static GeneticAlgorithm<ExpressionTree> CreateAlgorithm()
    {
        return InteractiveSymbolicRegression.CreateAlgorithm()
            .WithParameterValue("PopulationSize", 1)
            .WithParameterValue("MaximumGenerations", 1)
            .WithParameterValue("Selector.TournamentSize", 2)
            .WithParameterValue("Refiner.MaximumIterations", 0);
    }
}
