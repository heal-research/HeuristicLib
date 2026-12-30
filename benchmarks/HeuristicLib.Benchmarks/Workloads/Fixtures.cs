using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.SymbolicRegression;

namespace HEAL.HeuristicLib.Benchmarks.Workloads;

/// <summary>Deterministic inputs, built in global setup and never changed by a measured operation.</summary>
internal static class Fixtures
{
    public static EvaluatedCandidate<RealVector>[] Population(int count, int objectives, int seed)
    {
        var random = RandomNumberGenerator.Create(seed);
        return [.. Enumerable.Range(0, count).Select(i =>
        {
            var candidateRandom = random.Fork(i);
            return new EvaluatedCandidate<RealVector>(
                RealVector.CreateUniform(10, -5.0, 5.0, candidateRandom),
                new ObjectiveVector(Enumerable.Range(0, objectives).Select(_ => candidateRandom.NextDouble()).ToArray()));
        })];
    }

    public static ExpressionTreeSearchSpace TreeSpace { get; } = new(maximumLength: 40, maximumDepth: 8,
        operations: Symbols.MinimalOperations, variables: ["x", "z"], constants: [new EvolvableConstantSymbol()]);

    public static SymbolicRegressionProblem RegressionProblem(int rows)
    {
        var random = RandomNumberGenerator.Create(7);
        double[] x = [.. Enumerable.Range(0, rows).Select(_ => (random.NextDouble() * 4) - 2)];
        double[] z = [.. Enumerable.Range(0, rows).Select(_ => (random.NextDouble() * 4) - 2)];
        double[] y = [.. x.Zip(z, (first, second) => (1.7 * first * second) + (0.4 * first) - 2.3)];
        var data = new RegressionData(
            new DataFrame([new Series<double>("x", x), new Series<double>("z", z)]),
            new Series<double>("y", y));
        return new SymbolicRegressionProblem(data, TreeSpace);
    }

    public static ExpressionTree[] Trees(int count)
    {
        var random = RandomNumberGenerator.Create(11);
        return [.. Enumerable.Range(0, count).Select(i => BalancedTreeCreator.Create(random.Fork(i), TreeSpace, requestedLength: 25))];
    }
}
