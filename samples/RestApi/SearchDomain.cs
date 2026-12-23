using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;

namespace HEAL.HeuristicLib.Samples.RestApi;

/// <summary>What this host offers: the catalog, the kind of search it runs and the problems to run it on.</summary>
public static class SearchDomain
{
    private const int Dimension = 10;

    /// <summary>Every document has to build this type.</summary>
    public static Type SearchType { get; } = typeof(IAlgorithm<RealVector, PopulationState<RealVector>>);

    public static ExecutionSignature Execution { get; } =
        ExecutionSignature.For<BoundedRealVectorSearchSpace, TestFunctionProblem, PopulationState<RealVector>>();

    /// <summary>A document can only select entries of this catalog, so it also decides what a client can construct.</summary>
    public static ConfigurationCatalog Catalog { get; } = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);

    public static IReadOnlyDictionary<string, TestFunctionProblem> Problems { get; } = new Dictionary<string, TestFunctionProblem>
    {
        ["sphere"] = new(new SphereFunction(Dimension)),
        ["rastrigin"] = new(new RastriginFunction(Dimension))
    };
}
