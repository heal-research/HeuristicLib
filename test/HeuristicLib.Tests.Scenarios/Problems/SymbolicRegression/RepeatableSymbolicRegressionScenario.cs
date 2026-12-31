using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.SymbolicRegression;

namespace HEAL.HeuristicLib.Tests.Scenarios.SymbolicRegression;

public sealed class RepeatableSymbolicRegressionScenario
{
    // A score that differs in the last digit is enough to select another parent. Threads take their buffers from other
    // addresses, and later runs use code that the runtime has optimized in the meantime.
    [Fact]
    public void SameSeed_GivesTheSamePopulationOnAnyNumberOfThreads()
    {
        var expected = Run(maxDegreeOfParallelism: 1);

        for (var repetition = 0; repetition < 3; repetition++)
        {
            Run(maxDegreeOfParallelism: 1).ShouldBe(expected);
            Run(maxDegreeOfParallelism: 4).ShouldBe(expected);
        }
    }

    private static List<EvaluatedCandidate<ExpressionTree>> Run(int maxDegreeOfParallelism)
    {
        var space = new ExpressionTreeSearchSpace(
            maximumLength: 25,
            maximumDepth: 8,
            operations:
            [
                Symbols.Addition, Symbols.Multiplication, Symbols.Sine, Symbols.Cosine, Symbols.Tangent, Symbols.Exponential,
                Symbols.HyperbolicTangent, Symbols.Logarithm, Symbols.Power
            ],
            variables: ["x0", "x1"]);
        var problem = new SymbolicRegressionProblem(CreateData(), Metrics.RMSE, space, useLinearScaling: true)
        {
            MaxDegreeOfParallelism = maxDegreeOfParallelism
        };
        var algorithm = new GeneticAlgorithm<ExpressionTree>
        {
            PopulationSize = 100,
            MaximumGenerations = 15,
            Creator = new ProbabilisticTreeCreator(),
            Crossover = new SubtreeCrossover(),
            Mutator = new SubtreeMutator(),
            MutationRate = 0.25,
            Selector = new TournamentSelector<ExpressionTree>(tournamentSize: 3),
            Refiner = new NumericParameterFittingRefiner { MaxDegreeOfParallelism = maxDegreeOfParallelism }
        };

        return [.. algorithm.RunToCompletion(problem, RandomNumberGenerator.Create(42)).Population.EvaluatedCandidates];
    }

    private static RegressionData CreateData()
    {
        const int rowCount = 200;
        var random = RandomNumberGenerator.Create(1);
        var inputs = new double[rowCount, 2];
        var target = new double[rowCount];
        for (var row = 0; row < rowCount; row++)
        {
            inputs[row, 0] = (8.0 * random.NextDouble()) - 4.0;
            inputs[row, 1] = (8.0 * random.NextDouble()) - 4.0;
            target[row] = Math.Sin(2.0 * inputs[row, 0]) * Math.Exp(-0.3 * inputs[row, 1]);
        }

        return new RegressionData(DataFrame.FromMatrix(["x0", "x1"], inputs), new Series<double>("y", target));
    }
}
