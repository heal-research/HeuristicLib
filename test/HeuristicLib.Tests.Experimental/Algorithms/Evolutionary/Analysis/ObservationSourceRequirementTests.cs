using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;

namespace HEAL.HeuristicLib.Tests.Evolutionary.Analysis;

/// <summary>
/// Covers the rule that an analyzer cannot be built without something to observe.
/// </summary>
public class ObservationSourceRequirementTests
{
    [Fact]
    public void RequiredSources_RejectAnEmptyCollection()
    {
        var exception = Should.Throw<InvalidOperationException>(() =>
            new ParetoFrontAnalyzer<RealVector>(
                SingleObjective.Minimize,
                new ObjectiveVector(1.0),
#pragma warning disable S3878 // the explicit empty collection is what this checks
                []));
#pragma warning restore S3878

        exception.Message.ShouldContain("at least one observation source");
    }

    [Fact]
    public void SingleSource_NeedsNoCollectionCeremony()
    {
        var problem = new TestFunctionProblem(new RastriginFunction(dimension: 2));
        var algorithm = new GeneticAlgorithm<RealVector>
        {
            PopulationSize = 4,
            Creator = new UniformDistributedCreator(problem.SearchSpace),
            Crossover = new SinglePointCrossover(),
            Mutator = new GaussianMutator(0.1, 0.1),
            Selector = RandomSelector.For(problem)
        };

        var analysis = algorithm.Iterations.TraceAverageSimilarity(new NoSimilarity());

        ResolutionScope.Create(TestContext.Current.CancellationToken).Results.Result(analysis).SampleCount.ShouldBe(0);
    }

    /// <summary>
    /// Genealogy observes four kinds of source and each kind on its own is optional, so the requirement is that the
    /// analyzer has some source rather than one of a particular kind.
    /// </summary>
    [Fact]
    public void GenealogyAnalyzer_NeedsAtLeastOneSourceOfAnyKind()
    {
        var exception = Should.Throw<ArgumentException>(() =>
            new GenealogyAnalyzer<RealVector, PopulationState<RealVector>>());

        exception.Message.ShouldContain("at least one crossover, mutator, refiner or algorithm");
    }

    [Fact]
    public void GenealogyAnalyzer_AcceptsAnyOneKindOnItsOwn()
    {
        // Without an interceptor the graph still records descent, it just gains no generational structure.
        var withCrossoverOnly = new GenealogyAnalyzer<RealVector, PopulationState<RealVector>>(
            crossovers: [new SinglePointCrossover()]);
        var withMutatorOnly = new GenealogyAnalyzer<RealVector, PopulationState<RealVector>>(
            mutators: [new GaussianMutator(0.1, 0.1)]);
        var withRefinerOnly = new GenealogyAnalyzer<RealVector, PopulationState<RealVector>>(
            refiners: [new GaussianMutator(0.1, 0.1).AsRefiner()]);
        var problem = new TestFunctionProblem(new RastriginFunction(dimension: 2));
        var withAlgorithmOnly = new GenealogyAnalyzer<RealVector, PopulationState<RealVector>>(
            algorithms:
            [
                new GeneticAlgorithm<RealVector>
                {
                    Creator = new UniformDistributedCreator(problem.SearchSpace),
                    Crossover = new SinglePointCrossover(),
                    Mutator = new GaussianMutator(0.1, 0.1)
                }
            ]);

        // Each analyzer places exactly one recording substitution, on the source it was given.
        withCrossoverOnly.Expand().Count.ShouldBe(1);
        withMutatorOnly.Expand().Count.ShouldBe(1);
        withRefinerOnly.Expand().Count.ShouldBe(1);
        withAlgorithmOnly.Expand().Count.ShouldBe(1);
    }

    private sealed class NoSimilarity : ICandidateSimilarityCalculator<RealVector>
    {
        public RealMatrix CalculateSimilarity(IReadOnlyList<EvaluatedCandidate<RealVector>> candidate) =>
            new(new double[candidate.Count, candidate.Count]);
    }
}
