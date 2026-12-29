using BenchmarkDotNet.Attributes;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.SymbolicRegression;

namespace HEAL.HeuristicLib.Benchmarks.Workloads;

/// <summary>Construction, variation, compilation, evaluation and constant fitting of expression trees.</summary>
public class ExpressionBenchmarks
{
    private const int Trees = 32;

    private readonly SymbolicRegressionProblem problem = Fixtures.RegressionProblem(rows: 500);
    private ExpressionTree[] trees = null!;
    private IRefinementExecutor<ExpressionTree> fitting = null!;

    [GlobalSetup]
    public void Setup()
    {
        trees = Fixtures.Trees(Trees);
        fitting = ResolutionScope.Create().Resolve<ExpressionTree, ExpressionTreeSearchSpace, SymbolicRegressionProblem>(
            new NumericParameterFittingRefiner { MaximumIterations = 5 }, problem);
    }

    [Benchmark(OperationsPerInvoke = Trees)]
    public ExpressionTree[] Create()
    {
        var random = RandomNumberGenerator.Create(42);
        var created = new ExpressionTree[Trees];
        for (var i = 0; i < Trees; i++)
            created[i] = ProbabilisticTreeCreator.Create(random.Fork(i), Fixtures.TreeSpace);
        return created;
    }

    [Benchmark(OperationsPerInvoke = Trees)]
    public ExpressionTree[] Cross()
    {
        var random = RandomNumberGenerator.Create(42);
        var children = new ExpressionTree[Trees];
        for (var i = 0; i < Trees; i++)
            children[i] = SubtreeCrossover.Cross(trees[i], trees[(i + 1) % Trees], random.Fork(i), Fixtures.TreeSpace);
        return children;
    }

    [Benchmark(OperationsPerInvoke = Trees)]
    public CompiledExpression[] Compile()
    {
        var compiled = new CompiledExpression[Trees];
        for (var i = 0; i < Trees; i++)
            compiled[i] = trees[i].Compile();
        return compiled;
    }

    [Benchmark(OperationsPerInvoke = Trees)]
    public ObjectiveVector[] Evaluate()
    {
        var qualities = new ObjectiveVector[Trees];
        for (var i = 0; i < Trees; i++)
            qualities[i] = problem.Evaluate(trees[i]);
        return qualities;
    }

    /// <summary>Covers automatic differentiation too, whose types are internal: every solver step evaluates the Jacobian.</summary>
    [Benchmark(OperationsPerInvoke = Trees)]
    public object FitParameters() => fitting.Refine(trees, RandomNumberGenerator.Create(42));
}
