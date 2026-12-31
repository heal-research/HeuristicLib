using BenchmarkDotNet.Attributes;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.RealVectors;

namespace HEAL.HeuristicLib.Benchmarks.Workloads;

public class SelectionBenchmarks
{
    private const int Count = 200;

    private readonly ObjectiveDirections objective = SingleObjective.Minimize;
    private EvaluatedCandidate<RealVector>[] population = null!, offspring = null!;

    [GlobalSetup]
    public void Setup()
    {
        population = Fixtures.Population(Count, objectives: 1, seed: 1);
        offspring = Fixtures.Population(Count, objectives: 1, seed: 2);
    }

    [Benchmark]
    public object Tournament()
    {
        return TournamentSelector.Select(population, objective, Count, RandomNumberGenerator.Create(42), 3);
    }

    [Benchmark]
    public object Proportional()
    {
        return ProportionalSelector.Select(population, objective, Count, RandomNumberGenerator.Create(42));
    }

    [Benchmark]
    public object ReplaceWithElites()
    {
        return ElitismReplacer.Replace(population, offspring, objective, Count, 5);
    }

    [Benchmark]
    public object ReplaceByPlusSelection()
    {
        return PlusSelectionReplacer.Replace(population, offspring, objective, Count);
    }
}

public class MultiObjectiveBenchmarks
{
    private const int Count = 100;
    private EvaluatedCandidate<RealVector>[] population = null!, offspring = null!;
    private ObjectiveVector[] objectives = null!;
    private ObjectiveDirections directions = null!;

    [Params(2, 3)]
    public int Objectives { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        population = Fixtures.Population(Count, Objectives, seed: 1);
        // With these offspring, crowding distance decides which candidates of the last front are kept.
        offspring = Fixtures.Population(Count, Objectives, seed: 3);
        objectives = [.. population.Select(candidate => candidate.ObjectiveVector)];
        directions = MultiObjective.Minimize(Objectives);
    }

    [Benchmark]
    public object ReplaceByParetoCrowding()
    {
        return ParetoCrowdingReplacer.Replace(population, offspring, directions, Count, dominateOnEqualities: false);
    }

    [Benchmark]
    public double[] CrowdingDistances()
    {
        return CrowdingDistance.CalculateCrowdingDistances(objectives);
    }
}
