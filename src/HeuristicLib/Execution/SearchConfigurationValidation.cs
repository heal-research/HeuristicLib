using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Execution;

/// <summary>
/// One finding from validating a configuration, naming where in the configuration it was found.
/// </summary>
/// <remarks>
/// <paramref name="Path"/> is relative to the validated configuration, in the notation of parameter paths, such as
/// <c>Mutator.ChildOperators[1].Rate</c>. It is empty for the validated configuration itself.
/// </remarks>
public sealed record ValidationDiagnostic(string Path, string Message)
{
    public override string ToString() => Path.Length == 0 ? Message : $"{Path}: {Message}";
}

/// <summary>
/// Everything a validation found. An empty report means that nothing it checked stops the configuration from running.
/// </summary>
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

    internal static InvalidOperationException Failure(string summary, IReadOnlyList<ValidationDiagnostic> diagnostics) =>
        new($"{summary}:{Environment.NewLine}{string.Join(Environment.NewLine, diagnostics.Select(diagnostic => $"  - {diagnostic}"))}");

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
/// A child whose parameter states a <see cref="Parameter{TOwner, TValue}.ChildExecution"/> runs on another problem, which
/// its owner only creates during the run. Its settings are checked without a problem and search space, and invariant
/// contracts are not checked there. The checks that need the problem run when the child is built.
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
        WalkAll(configuration, searchSpace, problem: null, diagnostics);
        return new ValidationReport(diagnostics.ToValueArray());
    }

    /// <summary>
    /// Validates every configuration reachable from <paramref name="configuration"/> against
    /// <paramref name="problem"/> and its search space, and against the types of <paramref name="execution"/>.
    /// </summary>
    public static ValidationReport Validate<TCandidate>(IConfigurationNode configuration, IProblem<TCandidate, ISearchSpace<TCandidate>> problem, ExecutionSignature execution)
    {
        var diagnostics = new List<ValidationDiagnostic>();
        ReportMismatch(configuration, "", execution, diagnostics);
        WalkAll(configuration, problem.SearchSpace, problem, diagnostics);
        return new ValidationReport(diagnostics.ToValueArray());
    }

    /// <summary>Throws when <paramref name="configuration"/> cannot run with its own settings, leaving its children to their own construction.</summary>
    internal static void RequireValid(IConfigurationNode configuration, IProblem? problem, ISearchSpace? searchSpace)
    {
        var diagnostics = new List<ValidationDiagnostic>();
        configuration.Validate(new ValidationContext(configuration, "", problem, searchSpace, diagnostics));
        if (diagnostics.Count > 0)
            throw ValidationReport.Failure($"{ExecutionSignature.Name(configuration.GetType())} cannot run", diagnostics);
    }

    /// <summary>Appends a parameter name to the path of the configuration declaring it.</summary>
    internal static string Combine(string path, string name) => path.Length == 0 ? name : $"{path}.{name}";

    /// <summary>
    /// The failure resolution reports when <paramref name="configuration"/> does not support <paramref name="execution"/>,
    /// listing the configurations responsible rather than only the one being resolved.
    /// </summary>
    internal static InvalidOperationException Mismatch(IConfigurationNode configuration, ExecutionSignature execution)
    {
        var diagnostics = new List<ValidationDiagnostic>();
        ReportMismatch(configuration, "", execution, diagnostics);
        return ValidationReport.Failure($"{ExecutionSignature.Name(configuration.GetType())} cannot run over {execution}", diagnostics);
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

    // Children on another problem are walked last, without a problem and search space. A configuration placed on both
    // sides is thereby checked once, where more is known about it.
    private static void WalkAll<TCandidate>(IConfigurationNode configuration, ISearchSpace<TCandidate> searchSpace, IProblem? problem, List<ValidationDiagnostic> diagnostics)
    {
        var visited = new HashSet<IConfigurationNode>(ReferenceEqualityComparer.Instance);
        var onOtherProblems = new Queue<(IConfigurationNode Node, string Path)>();
        Walk(configuration, "", searchSpace, problem, visited, onOtherProblems, diagnostics);
        while (onOtherProblems.TryDequeue(out var next))
            Walk<TCandidate>(next.Node, next.Path, searchSpace: null, problem: null, visited, onOtherProblems, diagnostics);
    }

    /// <summary>
    /// Reports the node and everything below it, returning the invariants already reported in this subtree.
    /// </summary>
    /// <remarks>
    /// For invariants, children come first, and a composition's own failure is suppressed when a descendant already
    /// reported the same invariant. A composed operator inherits its children's limits, so repeating them would bury the
    /// one diagnostic that names the operator a user has to change.
    /// </remarks>
    private static HashSet<string> Walk<TCandidate>(IConfigurationNode node, string path, ISearchSpace<TCandidate>? searchSpace, IProblem? problem,
        HashSet<IConfigurationNode> visited, Queue<(IConfigurationNode Node, string Path)> onOtherProblems, List<ValidationDiagnostic> diagnostics)
    {
        var reported = new HashSet<string>(StringComparer.Ordinal);
        if (!visited.Add(node))
        {
            return reported;
        }

        node.Validate(new ValidationContext(node, path, problem, searchSpace, diagnostics));
        foreach (var (child, childPath, parameter) in Children(node, path))
        {
            if (parameter.HasOtherProblem)
                onOtherProblems.Enqueue((child, childPath));
            else
                reported.UnionWith(Walk(child, childPath, searchSpace, problem, visited, onOtherProblems, diagnostics));
        }

        if (searchSpace is null || node is not IOperator candidateOperator)
        {
            return reported;
        }

        var incompatibilities = SearchSpaceCompatibility.Check(candidateOperator, searchSpace);
        foreach (var incompatibility in incompatibilities)
        {
            if (!reported.Contains(incompatibility.InvariantName))
            {
                diagnostics.Add(new ValidationDiagnostic(path, incompatibility.Explanation));
            }
        }

        foreach (var incompatibility in incompatibilities)
        {
            reported.Add(incompatibility.InvariantName);
        }

        return reported;
    }

    /// <summary>
    /// Reports the node or nodes responsible when <paramref name="node"/> was not written for
    /// <paramref name="execution"/>, and returns whether it was responsible at all.
    /// </summary>
    /// <remarks>
    /// A subtree that answers yes is not descended into at all. Each child is asked about the execution its configuration
    /// and then its parameter hand it, so a child is reported against the same types it receives during construction.
    /// </remarks>
    private static bool ReportMismatch(IConfigurationNode node, string path, ExecutionSignature execution, List<ValidationDiagnostic> diagnostics)
    {
        if (execution.Supports(node))
        {
            return false;
        }

        var blamedAChild = false;
        foreach (var (child, childPath, parameter) in Children(node, path))
        {
            blamedAChild |= ReportMismatch(child, childPath, parameter.ChildExecution(node.ChildExecution(execution)), diagnostics);
        }

        if (!blamedAChild)
        {
            diagnostics.Add(new ValidationDiagnostic(path, $"{node.GetType().Name} was not written for an execution over {execution}."));
        }

        return true;
    }

    /// <summary>
    /// The configurations a node's parameters hold or name, each with its path and the parameter that declares it.
    /// </summary>
    private static List<(IConfigurationNode Child, string Path, IParameter Parameter)> Children(IConfigurationNode node, string path)
    {
        var found = new List<(IConfigurationNode, string, IParameter)>();
        foreach (var parameter in node.GetParameters())
            parameter.Rewrite(node, new ChildCollector(found, path, parameter));
        return found;
    }

    // Visits each slot of one parameter and leaves it as it is, so the walk reuses what a substitution sees.
    private sealed class ChildCollector(List<(IConfigurationNode, string, IParameter)> found, string path, IParameter parameter) : ISlotRewriter
    {
        public IConfigurationNode Slot(IConfigurationNode owner, string name, Type slotType, IConfigurationNode child)
        {
            found.Add((child, Combine(path, name), parameter));
            return child;
        }

        public IConfigurationNode Reference(string name, IConfigurationNode entry)
        {
            found.Add((entry, Combine(path, name), parameter));
            return entry;
        }

        public void Boundary(IConfigurationNode owner, string name)
        {
        }
    }
}
