using BenchmarkDotNet.Attributes;
using HEAL.HeuristicLib.Permutations;
using HEAL.HeuristicLib.RealVectors;

namespace HEAL.HeuristicLib.Benchmarks.Workloads;

/// <summary>
/// Vector arithmetic and variation. Each invocation covers the same 64 random streams, so no result depends on one lucky
/// crossover point and every invocation does the same work.
/// </summary>
public class VectorBenchmarks
{
    private const int Streams = 64;
    private const int Length = 100;

    private readonly BoundedRealVectorSearchSpace searchSpace = new(Length, -5.0, 5.0);
    private RealVector a = null!, b = null!;
    private Permutation first = null!, second = null!;

    [GlobalSetup]
    public void Setup()
    {
        var random = RandomNumberGenerator.Create(42);
        a = RealVector.CreateUniform(Length, -5.0, 5.0, random.Fork(1));
        b = RealVector.CreateUniform(Length, -5.0, 5.0, random.Fork(2));
        first = Permutation.CreateRandom(Length, random.Fork(3));
        second = Permutation.CreateRandom(Length, random.Fork(4));
    }

    [Benchmark] public RealVector Add() => a + b;

    [Benchmark(OperationsPerInvoke = Streams)]
    public RealVector[] SimulatedBinaryCross() => ForEachStream(rng => SimulatedBinaryCrossover.Cross(a, b, rng, 2.0));

    [Benchmark(OperationsPerInvoke = Streams)]
    public RealVector[] GaussianMutate() => ForEachStream(rng => GaussianMutator.Mutate(a, rng, searchSpace, 0.2, 0.1));

    [Benchmark(OperationsPerInvoke = Streams)]
    public Permutation[] OrderCross() => ForEachStream(rng => OrderCrossover.Cross(first, second, rng));

    [Benchmark(OperationsPerInvoke = Streams)]
    public Permutation[] EdgeRecombinationCross() => ForEachStream(rng => EdgeRecombinationCrossover.Cross(first, second, rng));

    // The generators are forked per invocation: a stored generator advances, and later invocations would do other work.
    private static T[] ForEachStream<T>(Func<IRandomNumberGenerator, T> operation)
    {
        var random = RandomNumberGenerator.Create(42);
        var children = new T[Streams];
        for (var stream = 0; stream < Streams; stream++)
            children[stream] = operation(random.Fork(stream));
        return children;
    }
}
