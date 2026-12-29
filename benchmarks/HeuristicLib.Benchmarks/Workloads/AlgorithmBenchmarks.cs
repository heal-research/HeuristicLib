using BenchmarkDotNet.Attributes;
using HEAL.HeuristicLib.Analysis;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.SymbolicRegression;
using HEAL.HeuristicLib.TestFunctions;
using HEAL.HeuristicLib.TravelingSalesman;

namespace HEAL.HeuristicLib.Benchmarks.Workloads;

/// <summary>
/// Short runs with a fixed seed. Results are per generation. Cheap evaluations keep the library's own cost visible.
/// </summary>
public class AlgorithmBenchmarks
{
    private const int Generations = 50;

    private readonly TestFunctionProblem sphere = new(new SphereFunction(10));
    private readonly MultiObjectiveTestFunctionProblem zdt = new(new Zdt1(10));
    private readonly TravelingSalesmanProblem tour = new();
    private readonly SymbolicRegressionProblem regression = Fixtures.RegressionProblem(rows: 100);

    private GeneticAlgorithm<RealVector> geneticAlgorithm = null!;
    private NSGA2<RealVector> nsga2 = null!;
    private CMAEvolutionStrategy cmaEs = null!;

    [GlobalSetup]
    public void Setup()
    {
        geneticAlgorithm = GeneticAlgorithm.For(
            sphere, new UniformDistributedCreator(), new SinglePointCrossover(), new GaussianMutator(0.2, 0.1),
            populationSize: 50, maximumGenerations: Generations);
        nsga2 = NSGA2.For(
            zdt, new UniformDistributedCreator(), new SinglePointCrossover(), new GaussianMutator(0.2, 0.1),
            populationSize: 50, maximumGenerations: Generations);
        cmaEs = new CMAEvolutionStrategy { MaximumGenerations = Generations };
    }

    [Benchmark(OperationsPerInvoke = Generations)]
    public object GeneticAlgorithmOnSphere() => geneticAlgorithm.RunToCompletion(sphere, RandomNumberGenerator.Create(42));

    /// <summary>The same run with a quality trace, a best-so-far curve and an evaluation counter: the cost of observation.</summary>
    [Benchmark(OperationsPerInvoke = Generations)]
    public object GeneticAlgorithmOnSphereObserved()
    {
        var quality = geneticAlgorithm.Iterations.TracePopulationQuality();
        var best = Analyzer.BestSoFar(geneticAlgorithm.Evaluator);
        var evaluations = new Counter();
        var counting = geneticAlgorithm.Evaluator.Invocations.CountingCandidates(evaluations);
        var run = geneticAlgorithm.CreateRun(sphere, RandomNumberGenerator.Create(42), [quality, best, counting]);
        return (run.Complete(), run.Result(quality), run.Result(best), run.Result(evaluations));
    }

    [Benchmark(OperationsPerInvoke = Generations)]
    public object Nsga2OnZdt1() => nsga2.RunToCompletion(zdt, RandomNumberGenerator.Create(42));

    [Benchmark(OperationsPerInvoke = Generations)]
    public object CmaEsOnSphere() => cmaEs.RunToCompletion(sphere, RandomNumberGenerator.Create(42));

    [Benchmark(OperationsPerInvoke = Generations)]
    public object GeneticAlgorithmOnTour()
    {
        return GeneticAlgorithm.For(tour, populationSize: 50, maximumGenerations: Generations)
            .RunToCompletion(tour, RandomNumberGenerator.Create(42));
    }

    [Benchmark(OperationsPerInvoke = Generations)]
    public object GeneticProgramming()
    {
        var algorithm = GeneticAlgorithm.For(
            regression, new ProbabilisticTreeCreator(), new SubtreeCrossover(), new SubtreeMutator(),
            populationSize: 50, maximumGenerations: Generations);
        return algorithm.RunToCompletion(regression, RandomNumberGenerator.Create(42));
    }
}
