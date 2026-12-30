using BenchmarkDotNet.Attributes;
using HEAL.HeuristicLib.Composition;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;

namespace HEAL.HeuristicLib.Benchmarks.Workloads;

/// <summary>Random forks, batches, resolution and wrappers: the cost the library adds around an operator.</summary>
public class InfrastructureBenchmarks
{
    private const int Items = 100;
    private const int Calls = 64;

    private readonly TestFunctionProblem problem = new(new SphereFunction(10));
    private readonly IRandomNumberGenerator random = RandomNumberGenerator.Create(42);
    private readonly double[] items = [.. Enumerable.Range(0, Items).Select(i => (double)i)];
    private readonly RealVector[] parents = [.. Enumerable.Range(0, Items).Select(i => RealVector.Repeat(i, 10))];
    private GeneticAlgorithm<RealVector> algorithm = null!;
    private IMutationExecutor<RealVector> wrapped = null!;
    private CountAccumulator wrappedCalls = null!;

    [GlobalSetup]
    public void Setup()
    {
        algorithm = GeneticAlgorithm.For(
            problem, new UniformDistributedCreator(), new SinglePointCrossover(), new GaussianMutator(0.2, 0.1), maximumGenerations: 1);
        var calls = new Counter();
        var mutator = new ReturnParentsMutator().Timed(new Duration()).Counted(calls);
        var scope = ResolutionScope.Create();
        wrapped = scope.Resolve<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem>(mutator, problem);
        wrappedCalls = scope.Results.Result(calls);
    }

    [Benchmark(OperationsPerInvoke = Calls)]
    public double[] ForkAndDraw()
    {
        var draws = new double[Calls];
        for (var key = 0; key < Calls; key++)
            draws[key] = random.Fork(key).NextDouble();
        return draws;
    }

    [Benchmark]
    public IReadOnlyList<double> BatchSequential()
    {
        return BatchExecution.Execute(items, static (x, rng) => x + rng.NextDouble(), random, 1);
    }

    /// <summary>Items of uneven cost, as evaluation and refinement have. It uses every core, so it is the noisiest workload.</summary>
    [Benchmark]
    public IReadOnlyList<double> BatchParallel()
    {
        return BatchExecution.Execute(items, static (x, rng) => Enumerable.Range(0, 20 * (int)x).Sum(_ => rng.NextDouble()), random, -1);
    }

    [Benchmark]
    public object ResolveGeneticAlgorithm()
    {
        return ResolutionScope.Create()
            .Resolve<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem, PopulationState<RealVector>>(algorithm, problem);
    }

    /// <summary>The mutator does nothing, so this is the cost of the two wrappers, which measure the time and count the calls.</summary>
    [Benchmark(OperationsPerInvoke = Calls)]
    public object MutateThroughWrappers()
    {
        var before = wrappedCalls.CurrentCount;
        var children = new IReadOnlyList<RealVector>[Calls];
        for (var i = 0; i < Calls; i++)
            children[i] = wrapped.Mutate(parents, random);
        return (children, wrappedCalls.CurrentCount - before);
    }

    private sealed record ReturnParentsMutator : StatelessMutator<RealVector>
    {
        public override IReadOnlyList<RealVector> Mutate(IReadOnlyList<RealVector> parents, IRandomNumberGenerator random)
        {
            return parents;
        }
    }
}
