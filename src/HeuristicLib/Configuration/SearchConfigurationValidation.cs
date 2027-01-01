using System.Text.Json.Serialization;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib;

/// <summary>
/// One finding from validating a configuration: what kind of problem it is, where it was found and what to change.
/// </summary>
/// <param name="Code">
/// A stable code that classifies the finding, such as <see cref="ValidationCodes.InvalidSetting"/> or a code of
/// <c>ConfigurationCodes</c> for configuration documents. A configuration of your own can report codes of its own.
/// </param>
/// <param name="Location">
/// Where the finding was made. A graph validation gives it relative to the validated configuration, such as
/// <c>Mutator.ChildOperators[1].Rate</c>, and the empty location is the validated configuration itself.
/// </param>
/// <param name="Message">What is wrong, written for the person editing the configuration.</param>
[JsonConverter(typeof(ValidationDiagnosticConverter))]
public sealed record ValidationDiagnostic(string Code, ValidationLocation Location, string Message)
{
    /// <summary>The location as text for display, such as <c>root.Mutator.ChildOperators[0]</c>. Empty for the validated configuration itself.</summary>
    public string Path => Location.ToString();

    public override string ToString() => Path.Length == 0 ? Message : $"{Path}: {Message}";
}

/// <summary>
/// Everything a validation found. An empty report means that nothing it checked stops the configuration from running.
/// </summary>
[JsonConverter(typeof(ValidationReportConverter))]
public sealed record ValidationReport(ValueArray<ValidationDiagnostic> Diagnostics)
{
    public static ValidationReport Valid { get; } = new([]);

    public bool IsValid => Diagnostics.Count == 0;

    /// <summary>
    /// Throws when the configuration is not usable, listing every problem rather than only the first.
    /// </summary>
    public void ThrowIfInvalid()
    {
        if (IsValid)
        {
            return;
        }

        throw Failure("The configuration cannot run", Diagnostics);
    }

    /// <summary>Lists the findings up to <see cref="ConfigurationLimits.Findings"/> and ends with the number of the others.</summary>
    internal static ValidationReport Of(IReadOnlyList<ValidationDiagnostic> findings)
    {
        var omitted = findings.Count - ConfigurationLimits.Findings;
        return new ValidationReport(omitted <= 0
            ? findings.ToValueArray()
            : [.. findings.Take(ConfigurationLimits.Findings), new ValidationDiagnostic(ValidationCodes.OmittedFindings, ValidationLocation.Empty,
                $"The report is too long. Findings left out: {omitted}.")]);
    }

    /// <summary>Lists the distinct findings up to <see cref="ConfigurationLimits.Findings"/> without looking for more.</summary>
    internal static ValidationReport OfDistinct(IEnumerable<ValidationDiagnostic> findings)
    {
        var listed = new List<ValidationDiagnostic>();
        foreach (var finding in findings.Distinct())
        {
            // A part of the findings can come from a report that is too long itself.
            if (listed.Count == ConfigurationLimits.Findings || finding.Code == ValidationCodes.OmittedFindings)
            {
                listed.Add(new(ValidationCodes.OmittedFindings, ValidationLocation.Empty,
                    $"The report is too long. It lists the first {listed.Count} findings."));
                break;
            }
            listed.Add(finding);
        }
        return new ValidationReport(listed.ToValueArray());
    }

    internal static InvalidOperationException Failure(string summary, IReadOnlyList<ValidationDiagnostic> diagnostics)
    {
        return new($"{summary}:{Environment.NewLine}{string.Join(Environment.NewLine, diagnostics.Select(diagnostic => $"  - {diagnostic}"))}");
    }

    public override string ToString() =>
        IsValid ? "valid" : string.Join(Environment.NewLine, Diagnostics.Select(diagnostic => diagnostic.ToString()));
}

/// <summary>
/// Checks a configuration graph before a run starts, so a configuration that cannot run is reported up front rather than
/// when the algorithm first reaches it.
/// </summary>
/// <remarks>
/// The walk goes over declared parameters, so it reaches what a configuration declares, including configurations written
/// outside the library, and it runs once per validation, never during a run. It builds nothing, so it also reaches
/// children a run would only resolve later, such as the stages inside a cycling algorithm.
/// <para>
/// Three independent questions are asked of each configuration. Whether its own settings let it run, which is its
/// <see cref="IConfigurationNode.Validate"/>. Whether it declares an invariant contract the search space contradicts,
/// which is skipped when it declares none. And, when the run's types are supplied, whether it was written for them at
/// all, which is the <see cref="ExecutionSignature.Supports(IConfigurationNode)"/> resolution asks before it builds.
/// </para>
/// <para>
/// A child is checked against its owner's problem and search space, unless its parameter states a
/// <see cref="Parameter{TOwner, TValue}.ChildExecution"/> or <see cref="Parameter{TOwner, TValue}.ChildSearchSpace"/>. The
/// child then runs on another problem, which its owner only creates during the run, so the child and everything below it
/// are checked without a problem. Where the parameter derives a search space, their settings and invariant contracts are
/// checked against it. Where it derives none, only the settings are checked, without a search space. The checks that need
/// the problem run when the child is built.
/// </para>
/// <para>
/// The operators of an <see cref="ISequentialOperator"/> are checked at their place in the sequence. One of them may break
/// an invariant that a later one restores, according to <see cref="IOperatorContract{TCandidate}.Restores"/>.
/// </para>
/// <para>
/// A configuration several owners share is checked once against each search space it is reached under, and a failed check
/// of its settings that reads the same for several of them is reported once. Invariants are not checked for an operator
/// over another candidate type than the search space.
/// </para>
/// </remarks>
public static class SearchConfigurationValidation
{
    /// <summary>
    /// Validates every configuration reachable from <paramref name="configuration"/> against
    /// <paramref name="searchSpace"/>: its settings and, for an operator, its declared invariants.
    /// </summary>
    /// <remarks>
    /// The form to use for one operator or composition on its own, where there is no problem and no search state to
    /// name. The overload taking a problem and an <see cref="ExecutionSignature"/> also checks what depends on the
    /// objective, and that each configuration was written for that execution.
    /// </remarks>
    public static ValidationReport Validate<TCandidate>(IConfigurationNode configuration, ISearchSpace<TCandidate> searchSpace)
    {
        var diagnostics = new List<ValidationDiagnostic>();
        new GraphWalk(diagnostics).Run(configuration, TypedSearchSpace.Of(searchSpace), problem: null);
        return ValidationReport.Of(diagnostics);
    }

    /// <summary>
    /// Validates every configuration reachable from <paramref name="configuration"/> against
    /// <paramref name="problem"/> and its search space, and against the types of <paramref name="execution"/>.
    /// </summary>
    public static ValidationReport Validate<TCandidate>(IConfigurationNode configuration, IProblem<TCandidate, ISearchSpace<TCandidate>> problem, ExecutionSignature execution)
    {
        var diagnostics = new List<ValidationDiagnostic>();
        ReportMismatch(configuration, ValidationLocation.Empty, execution, diagnostics);
        new GraphWalk(diagnostics).Run(configuration, TypedSearchSpace.Of(problem.SearchSpace), problem);
        return ValidationReport.Of(diagnostics);
    }

    /// <summary>Reports execution signature mismatches in the graph without checking settings or requiring a problem instance.</summary>
    public static ValidationReport Validate(IConfigurationNode configuration, ExecutionSignature execution)
    {
        var diagnostics = new List<ValidationDiagnostic>();
        ReportMismatch(configuration, ValidationLocation.Empty, execution, diagnostics);
        return ValidationReport.Of(diagnostics);
    }

    /// <summary>Throws when <paramref name="configuration"/> cannot run with its own settings, leaving its children to their own construction.</summary>
    internal static void RequireValid(IConfigurationNode configuration, IProblem? problem, ISearchSpace? searchSpace)
    {
        var diagnostics = new List<ValidationDiagnostic>();
        configuration.Validate(new ValidationContext(configuration, problem, searchSpace, diagnostics));
        if (diagnostics.Count > 0)
            throw ValidationReport.Failure($"{ExecutionSignature.Name(configuration.GetType())} cannot run", ValidationReport.Of(diagnostics).Diagnostics);
    }

    /// <summary>
    /// The failure resolution reports when <paramref name="configuration"/> does not support <paramref name="execution"/>,
    /// listing the configurations responsible rather than only the one being resolved.
    /// </summary>
    internal static InvalidOperationException Mismatch(IConfigurationNode configuration, ExecutionSignature execution)
    {
        var diagnostics = new List<ValidationDiagnostic>();
        ReportMismatch(configuration, ValidationLocation.Empty, execution, diagnostics);
        return ValidationReport.Failure($"{ExecutionSignature.Name(configuration.GetType())} cannot run over {execution}", ValidationReport.Of(diagnostics).Diagnostics);
    }

    /// <summary>
    /// Returns <paramref name="source"/> as an algorithm producing <typeparamref name="TSearchState"/>, or throws when it
    /// does not produce that state or when it or a declared child does not support <paramref name="execution"/>.
    /// </summary>
    internal static IAlgorithm<TCandidate, TSearchState> RequireSupport<TCandidate, TSearchState>(IAlgorithm<TCandidate> source, ExecutionSignature execution)
        where TSearchState : class, ISearchState
    {
        if (source is not IAlgorithm<TCandidate, TSearchState> algorithm)
            throw new InvalidOperationException($"{ExecutionSignature.Name(source.GetType())} produces {ProducedSearchStates(source)}, " +
                $"and cannot run producing {ExecutionSignature.Name(typeof(TSearchState))}.");
        if (!execution.Supports(algorithm))
            throw Mismatch(algorithm, execution);
        return algorithm;
    }

    /// <summary>Throws when <paramref name="source"/> or a declared child does not support <paramref name="execution"/>.</summary>
    /// <remarks>When the operator itself is written for the execution, a child is responsible, so the failure names the child.</remarks>
    internal static void RequireSupport<TOperation, TCandidate>(IOperator<TOperation, TCandidate> source, ExecutionSignature execution)
        where TOperation : IOperation<TOperation>
    {
        if (execution.Supports(source))
            return;
        if (source.Supports(execution))
            throw Mismatch(source, execution);
        throw ExecutionSignature.Mismatch(source,
            source is Operator<TOperation, TCandidate> authored ? authored.SupportedExecutionDescription : "its declared signature",
            execution.ToString());
    }

    // Reflection only to word the exception.
    private static string ProducedSearchStates(IConfigurationNode source) =>
        string.Join(" or ", source.GetType().GetInterfaces()
            .Where(contract => contract.IsGenericType && contract.GetGenericTypeDefinition() == typeof(IAlgorithm<,>))
            .Select(contract => ExecutionSignature.Name(contract.GetGenericArguments()[1]))
            .DefaultIfEmpty("no search state"));

    /// <summary>
    /// Reports the node or nodes responsible when <paramref name="node"/> was not written for
    /// <paramref name="execution"/>, and returns whether it was responsible at all.
    /// </summary>
    /// <remarks>
    /// A subtree that answers yes is not descended into at all. Each child is asked about the execution its configuration
    /// and then its parameter hand it, so a child is reported against the same types it receives during construction.
    /// </remarks>
    private static bool ReportMismatch(IConfigurationNode node, ValidationLocation location, ExecutionSignature execution, List<ValidationDiagnostic> diagnostics)
    {
        if (execution.Supports(node))
        {
            return false;
        }

        var blamedAChild = false;
        foreach (var (child, childLocation, parameter) in Children(node, location))
        {
            blamedAChild |= ReportMismatch(child, childLocation, parameter.ChildExecution(node.ChildExecution(execution)), diagnostics);
        }

        if (!blamedAChild)
        {
            diagnostics.Add(new ValidationDiagnostic(ValidationCodes.UnsupportedExecution, location,
                $"{ExecutionSignature.Name(node.GetType())} was not written for an execution over {execution}."));
        }

        return true;
    }

    /// <summary>
    /// The configurations a node's parameters hold, each with its location and the parameter that declares it.
    /// </summary>
    /// <remarks>A reference entry runs nothing. The slot that holds the configuration says which problem it runs on.</remarks>
    private static IEnumerable<(IConfigurationNode Child, ValidationLocation Location, IParameter Parameter)> Children(IConfigurationNode node, ValidationLocation location)
    {
        return node.GetParameters().SelectMany(parameter =>
        {
            var parameterLocation = location.Then(parameter.Name);
            return parameter.GetChildren(node).Select((child, index) =>
                (child, parameter.HoldsList ? parameterLocation.At(index) : parameterLocation, parameter));
        });
    }

    // Asks every configuration of one graph about its settings and invariants, and collects what they report.
    private sealed class GraphWalk(List<ValidationDiagnostic> diagnostics)
    {
        private readonly Dictionary<IConfigurationNode, Visits> visited = new(ReferenceEqualityComparer.Instance);
        // A repeated operator is checked at one location for each of its places in the sequence.
        private readonly HashSet<ValidationDiagnostic> incompatible = [];
        private readonly Queue<(IConfigurationNode Node, ValidationLocation Location, TypedSearchSpace SearchSpace)> onDerivedSearchSpaces = new();
        private readonly Queue<(IConfigurationNode Node, ValidationLocation Location)> onUnknownSearchSpaces = new();

        // A configuration placed on several problems is checked first where most is known about it: on the run's problem,
        // then over derived search spaces, then without a search space. A later visit that knows nothing new is skipped.
        public void Run(IConfigurationNode configuration, TypedSearchSpace searchSpace, IProblem? problem)
        {
            Visit(configuration, ValidationLocation.Empty, searchSpace, problem);
            while (onDerivedSearchSpaces.TryDequeue(out var next))
                Visit(next.Node, next.Location, next.SearchSpace, problem: null);
            while (onUnknownSearchSpaces.TryDequeue(out var next))
                Visit(next.Node, next.Location, searchSpace: null, problem: null);
        }

        // Reports the node and everything below it on the same problem, returning the invariants reported there. For
        // invariants, children come first, and a composition's own failure is suppressed when a descendant already reported
        // the same invariant. A composed operator inherits its children's limits, so repeating them would bury the one
        // diagnostic that names the operator a user has to change. A child on another problem suppresses nothing, because
        // its invariants belong to another search space.
        private HashSet<string> Visit(IConfigurationNode node, ValidationLocation location, TypedSearchSpace? searchSpace, IProblem? problem)
        {
            var reported = new HashSet<string>(StringComparer.Ordinal);
            var isFirstVisit = visited.TryAdd(node, new Visits());
            var visits = visited[node];
            if (searchSpace is null ? !isFirstVisit : !visits.SearchSpaces.Add(searchSpace.Key))
                return reported;

            CheckSettings(node, location, searchSpace, problem, visits);
            var stages = (node as ISequentialOperator)?.Stages ?? [];
            var nextStage = 0;
            var children = Children(node, location).ToList();
            foreach (var (index, (child, childLocation, parameter)) in children.Index())
            {
                if (!parameter.HasOtherProblem)
                {
                    // An operator that repeats a child has more stages than children, and the child is checked at each of them.
                    var places = stages.Skip(nextStage).TakeWhile(stage => ReferenceEquals(stage, child)).Count();
                    if (places > 1)
                        places = Math.Max(1, places - children.Skip(index + 1).TakeWhile(next => ReferenceEquals(next.Child, child)).Count());
                    if (places == 0)
                        reported.UnionWith(Visit(child, childLocation, searchSpace, problem));
                    for (var place = 0; place < places; place++)
                        reported.UnionWith(Visit(child, childLocation, searchSpace?.AtStage(stages, nextStage++), problem));
                }
                else if (searchSpace is not null && parameter.ChildSearchSpace(node, searchSpace) is TypedSearchSpace childSearchSpace)
                    onDerivedSearchSpaces.Enqueue((child, childLocation, childSearchSpace));
                else
                    onUnknownSearchSpaces.Enqueue((child, childLocation));
            }

            if (searchSpace is null || node is not IOperator candidateOperator)
                return reported;

            var incompatibilities = searchSpace.Check(candidateOperator);
            diagnostics.AddRange(incompatibilities
                .Where(incompatibility => !reported.Contains(incompatibility.InvariantName))
                .Select(incompatibility => new ValidationDiagnostic(ValidationCodes.IncompatibleInvariant, location, incompatibility.Explanation))
                .Where(incompatible.Add));
            reported.UnionWith(incompatibilities.Select(incompatibility => incompatibility.InvariantName));
            return reported;
        }

        // Findings are compared by their location within the node, because each place that holds the node has another location.
        private void CheckSettings(IConfigurationNode node, ValidationLocation location, TypedSearchSpace? searchSpace, IProblem? problem, Visits visits)
        {
            var findings = new List<ValidationDiagnostic>();
            node.Validate(new ValidationContext(node, problem, searchSpace?.SearchSpace, findings));
            foreach (var finding in findings.Where(visits.Findings.Add))
                diagnostics.Add(finding with { Location = location.Then(finding.Location) });
        }

        // The search spaces one node was checked against, and what its settings reported. A search space counts by value,
        // because a derivation creates a new but equal one for every owner it is asked for. It counts again for a node that
        // is a stage of a sequence, where other invariants may be broken before it or restored after it.
        private sealed class Visits
        {
            public HashSet<object> SearchSpaces { get; } = [];

            public HashSet<ValidationDiagnostic> Findings { get; } = [];
        }
    }
}
