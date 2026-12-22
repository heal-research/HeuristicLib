using System.Globalization;
using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems.TestFunctions;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Tests.Docs.Execution;

public sealed class RandomnessDocumentationSpecs
{
    [Fact]
    public async Task ARunIsReplayedFromItsSeed()
    {
        var problem = new TestFunctionProblem(new RastriginFunction(dimension: 4));
        var algorithm = CreateAlgorithm();

#pragma warning disable xUnit1051 // The displayed code has no cancellation token.
        #region randomness-seeded-run
        var random = RandomNumberGenerator.Create(seed: 123);
        var finalState = await algorithm.RunToCompletionAsync(problem, random);
        #endregion randomness-seeded-run

        var replayed = await algorithm.RunToCompletionAsync(problem, RandomNumberGenerator.Create(seed: 123));
        finalState.Population.Candidates.ShouldBe(replayed.Population.Candidates);
        var repeated = await algorithm.RunToCompletionAsync(problem, random);
        finalState.Population.Candidates.ShouldBe(repeated.Population.Candidates);

        var saved = new Dictionary<ulong, PopulationState<RealVector>>();
        void Save(ulong runIndex, PopulationState<RealVector> state) => saved.Add(runIndex, state);

        #region randomness-repeated-runs
        var rootRandom = RandomNumberGenerator.Create(seed: 123);

        for (ulong runIndex = 0; runIndex < 20; runIndex++)
        {
            var runRandom = rootRandom.Fork(runIndex);
            var state = await algorithm.RunToCompletionAsync(problem, runRandom);
            Save(runIndex, state);
        }
        #endregion randomness-repeated-runs
#pragma warning restore xUnit1051

        saved.Count.ShouldBe(20);
        saved[0].Population.Candidates.ShouldNotBe(saved[1].Population.Candidates);
    }

    [Fact]
    public void ForksAreKeyedByIndexOrName()
    {
        var random = RandomNumberGenerator.Create(seed: 123);
        const int trialIndex = 1;
        const int candidateIndex = 17;

        #region randomness-nested-forks
        var trialRandom = random.Fork(trialIndex);
        var candidateRandom = trialRandom.Fork(candidateIndex);
        #endregion randomness-nested-forks

        candidateRandom.NextDouble().ShouldBe(RandomNumberGenerator.Create(seed: 123).Fork(1).Fork(17).NextDouble());
    }

    [Fact]
    public void EachOperatorCallGetsAForkOfItsOwn()
    {
        var random = RandomNumberGenerator.Create(seed: 123);
        var problem = new TestFunctionProblem(new RastriginFunction(dimension: 4));
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken).For<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem>(problem);
        var crossover = scope.Resolve(new UniformArithmeticCrossover());
        var mutator = scope.Resolve(new GaussianMutator(positions: 1.0, mutationStrength: 0.1));
        Parents<RealVector>[] parents = [new([0, 0, 0, 0], [1, 1, 1, 1])];

        #region randomness-operator-forks
        var children = crossover.Cross(parents, random.Fork("Crossover"));
        var mutated = mutator.Mutate(children, random.Fork("Mutator"));
        #endregion randomness-operator-forks

        children.Count.ShouldBe(1);
        mutated.ShouldNotBe(children);
    }

    [Fact]
    public void ForkingPerItemMakesParallelWorkReproducible()
    {
        var space = new BoundedRealVectorSearchSpace(length: 2, minimum: -1, maximum: 1);
        var candidates = Enumerable.Repeat(new RealVector(0.5, 0.5), 100).ToArray();
        RunInParallel().ShouldBe(RunInParallel());

        RealVector[] RunInParallel()
        {
            var random = RandomNumberGenerator.Create(seed: 123);

            #region randomness-parallel-forks
            var mutated = new RealVector[candidates.Length];

            Parallel.For(0, candidates.Length, index =>
            {
                var candidateRandom = random.Fork(index);
                mutated[index] = UniformMutator.Mutate(candidates[index], candidateRandom, space, positions: 1);
            });
            #endregion randomness-parallel-forks

            return mutated;
        }
    }

    [Fact]
    public void TheSamplingHelpersDrawTheQuotedValues()
    {
        var random = RandomNumberGenerator.Create(seed: 123);
        var searchSpace = new TestFunctionProblem(new RastriginFunction(dimension: 4)).SearchSpace;

        #region randomness-draw-values
        double unitValue = random.NextDouble();
        double boundedValue = random.NextDouble(-5.0, 5.0);
        double normalValue = random.NextNormal(mu: 0.0, sigma: 1.0);
        RealVector candidate = random.NextRealVectorUniform(searchSpace);
        #endregion randomness-draw-values

        // The page quotes these values rounded to four decimals and the candidate to three.
        Math.Round(unitValue, 4).ShouldBe(0.7379);
        Math.Round(boundedValue, 4).ShouldBe(-3.7356);
        Math.Round(normalValue, 4).ShouldBe(0.4263);
        candidate.Select(value => Math.Round(value, 3)).ShouldBe([-0.958, -2.989, -2.64, -2.737]);
    }

    [Fact]
    public void ForkingWithTheSameKeyPrintsTheSameFirstDraw()
    {
        // The page shows the output of an invariant-culture console.
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

        #region randomness-fork
        var root = RandomNumberGenerator.Create(seed: 123);

        Console.WriteLine($"root.Fork(0) first draw: {root.Fork(0).NextDouble():F4}");
        Console.WriteLine($"root.Fork(1) first draw: {root.Fork(1).NextDouble():F4}");
        Console.WriteLine($"root.Fork(0) again:      {root.Fork(0).NextDouble():F4}");
        #endregion randomness-fork

        // The page quotes this output.
        PrintedOutput.Lines().ShouldBe([
            "root.Fork(0) first draw: 0.7457",
            "root.Fork(1) first draw: 0.9445",
            "root.Fork(0) again:      0.7457"
        ]);
    }

    private static GeneticAlgorithm<RealVector> CreateAlgorithm() => GeneticAlgorithm.Create(
        new UniformDistributedCreator(),
        new UniformArithmeticCrossover(),
        new GaussianMutator(positions: 0.2, mutationStrength: 0.15),
        populationSize: 10,
        maximumGenerations: 5);
}
