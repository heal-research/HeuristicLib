using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Problems;

namespace HEAL.HeuristicLib.Configuration;

/// <summary>One configuration of a grid document, with the settings that distinguish it from the others.</summary>
public sealed class ParameterCandidate<T> where T : class, IConfigurationNode
{
    private readonly GridCandidate source;

    internal ParameterCandidate(T configuration, GridCandidate source)
    {
        this.source = source;
        Configuration = configuration;
        Settings = source.Settings;
    }

    public T Configuration { get; }

    /// <summary>The document that builds this configuration without the grid, for a record of the run or for another process.</summary>
    /// <remarks>
    /// An omitted setting takes the default of the library. <see cref="ConfigurationCatalog.Export(IConfigurationNode)"/>
    /// states those as well.
    /// </remarks>
    public ConfigurationDocument Document => source.Document;

    /// <summary>The varied settings with their paths from the root, in the order in which they apply.</summary>
    /// <remarks>
    /// A setting that this candidate does not vary is absent. A varied configuration is listed as stated, and the settings
    /// varied inside it follow with their values.
    /// </remarks>
    public ValueArray<(string Path, ConfigurationValue Value)> Settings { get; }

    /// <summary>Moves a finding about <see cref="Configuration"/> to the place in the grid document that caused it.</summary>
    /// <remarks>
    /// A finding with a code of the component's own stays at the setting when that refers to a shared definition, because
    /// the code does not tell which of the two is at fault.
    /// </remarks>
    /// <param name="finding">A finding of a graph validation, such as those of <see cref="SearchConfigurationValidation"/>.</param>
    public ValidationDiagnostic Locate(ValidationDiagnostic finding) => source.LocateInGraph(finding);
}

public static class ParameterCandidateExtensions
{
    extension<TCandidate, TSearchState>(IReadOnlyList<ParameterCandidate<IAlgorithm<TCandidate, TSearchState>>> candidates)
        where TSearchState : class, ISearchState
    {
        /// <summary>Checks all candidates for a problem and reports findings at their place in the grid document.</summary>
        /// <remarks>
        /// Creating a run of an experiment validates the candidates by the same rules, but stops at the first one that cannot run.
        /// </remarks>
        public ValidationReport CheckRun<TProblem, TSearchSpace>(Problem<TProblem, TCandidate, TSearchSpace> problem)
            where TProblem : Problem<TProblem, TCandidate, TSearchSpace>
            where TSearchSpace : class, ISearchSpace<TCandidate>
        {
            return Validate(candidates, problem, ExecutionSignature.For<TSearchSpace, TProblem, TSearchState>());
        }

        /// <summary>Checks all candidates for a problem held behind its interface, like the overload for a concrete problem.</summary>
        public ValidationReport CheckRun<TSearchSpace>(IProblem<TCandidate, TSearchSpace> problem)
            where TSearchSpace : class, ISearchSpace<TCandidate>
        {
            return Validate(candidates, problem, ExecutionSignature.For<TSearchSpace, IProblem<TCandidate, TSearchSpace>, TSearchState>());
        }
    }

    private static ValidationReport Validate<TCandidate, TSearchState>(
        IReadOnlyList<ParameterCandidate<IAlgorithm<TCandidate, TSearchState>>> candidates,
        IProblem<TCandidate, ISearchSpace<TCandidate>> problem, ExecutionSignature execution)
        where TSearchState : class, ISearchState
    {
        return ValidationReport.OfDistinct(candidates.SelectMany(candidate =>
            SearchConfigurationValidation.Validate(candidate.Configuration, problem, execution).Diagnostics.Select(candidate.Locate)));
    }
}
