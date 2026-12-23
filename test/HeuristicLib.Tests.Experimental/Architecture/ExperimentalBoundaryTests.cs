using HEAL.HeuristicLib.EmptyGenotypes;
using HEAL.HeuristicLib.QuadraticAssignment;

namespace HEAL.HeuristicLib.Tests.Architecture;

public sealed class ExperimentalBoundaryTests
{
    [Fact]
    public void ResearchFeatures_AreOwnedByExperimentalAssembly()
    {
        var experimental = typeof(AlpsGeneticAlgorithm<>).Assembly;

        typeof(OpenEndedRelevantAllelesPreservingGeneticAlgorithm<>).Assembly.ShouldBe(experimental);
        typeof(IslandPopulation<>).Assembly.ShouldBe(experimental);
        experimental.GetType("HEAL.HeuristicLib.Evolutionary.PopulationSimilarityExtensions").ShouldNotBeNull();
        experimental.GetType("HEAL.HeuristicLib.HyperVolumeSoFar`1").ShouldNotBeNull();
    }

    [Fact]
    public void StaticQuadraticAssignment_IsOwnedByTheMainAssembly()
    {
        typeof(QuadraticAssignmentProblem).Assembly.ShouldBe(typeof(GeneticAlgorithm<>).Assembly);
    }

    [Fact]
    public void ReorganizedExperimentalTypes_UseCurrentConceptNamespaces()
    {
        var experimental = typeof(AlpsGeneticAlgorithm<>).Assembly;

        typeof(ZeroObjective).Namespace.ShouldBe("HEAL.HeuristicLib");
        typeof(CompositeCandidate<,>).Namespace.ShouldBe("HEAL.HeuristicLib.CompositeCandidates");
        typeof(CompositeSearchSpace<,,,>).Namespace.ShouldBe("HEAL.HeuristicLib.CompositeCandidates");
        typeof(EmptyGenotype).Namespace.ShouldBe("HEAL.HeuristicLib.EmptyGenotypes");
        typeof(EmptySearchSpace).Namespace.ShouldBe("HEAL.HeuristicLib.EmptyGenotypes");
        experimental.GetType("HEAL.HeuristicLib.BoolVectors.BoolVectorNeighborhood`1").ShouldNotBeNull();
        experimental.GetType("HEAL.HeuristicLib.IntegerVectors.IntegerVectorNeighborhood`1").ShouldNotBeNull();
        experimental.GetType("HEAL.HeuristicLib.Permutations.PermutationNeighborhood`1").ShouldNotBeNull();
        experimental.GetType("HEAL.HeuristicLib.RealVectors.RealVectorNeighborhood`1").ShouldNotBeNull();
        experimental.GetType("HEAL.HeuristicLib.SymbolicRegression.Legacy.SymbolicExpressionTree").ShouldNotBeNull();
        experimental.GetType("HEAL.HeuristicLib.MachineLearning.Legacy.Dataset").ShouldNotBeNull();
        experimental.GetType("HEAL.HeuristicLib.TravelingSalesman.TravelingSalesmanMoveProblem").ShouldNotBeNull();
    }

    [Fact]
    public void ExperimentalAssembly_DoesNotExposeObsoleteNamespaces()
    {
        string[] obsoletePrefixes =
        [
            "HEAL.HeuristicLib.Genotypes",
            "HEAL.HeuristicLib.Optimization",
            "HEAL.HeuristicLib.Problems.DataAnalysis",
            "HEAL.HeuristicLib.SearchSpaces.Trees"
        ];

        // Inspect the compiled exports so this also catches new types under the retired namespaces.
        var obsoleteTypes = typeof(AlpsGeneticAlgorithm<>).Assembly
            .GetExportedTypes()
            .Where(type => obsoletePrefixes.Any(prefix => type.Namespace?.StartsWith(prefix, StringComparison.Ordinal) == true))
            .Select(type => type.FullName)
            .ToArray();

        obsoleteTypes.ShouldBeEmpty();
    }
}
