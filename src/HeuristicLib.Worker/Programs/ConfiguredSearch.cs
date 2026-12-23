using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Problems;

namespace HEAL.HeuristicLib.Worker;

internal static class ConfiguredSearch
{
    /// <summary>Builds the algorithm of a document for a problem.</summary>
    /// <returns>The algorithm, or null with a report that says why it cannot run.</returns>
    public static (IAlgorithm<TCandidate, PopulationState<TCandidate>>? Algorithm, ValidationReport Report) Build<TProblem, TCandidate, TSearchSpace>(
        ConfigurationCatalog catalog, ConfigurationDocument configuration, Problem<TProblem, TCandidate, TSearchSpace> problem)
        where TProblem : Problem<TProblem, TCandidate, TSearchSpace>
        where TSearchSpace : class, ISearchSpace<TCandidate>
    {
        // The document check constructs nothing. Construction and the check against the problem can still reject the configuration.
        var searchType = typeof(IAlgorithm<TCandidate, PopulationState<TCandidate>>);
        var report = catalog.CheckBuild(configuration, searchType);
        if (!report.IsValid)
            return (null, report);

        try
        {
            var algorithm = (IAlgorithm<TCandidate, PopulationState<TCandidate>>)catalog.Build(configuration, searchType);
            report = algorithm.Validate(problem);
            return (report.IsValid ? algorithm : null, report);
        }
        catch (InvalidOperationException exception)
        {
            return (null, new ValidationReport([new ValidationDiagnostic(ValidationCodes.InvalidConfiguration, new ValidationLocation([]), exception.Message)]));
        }
    }
}
