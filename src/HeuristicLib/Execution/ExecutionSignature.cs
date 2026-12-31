using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;

namespace HEAL.HeuristicLib.Execution;

/// <summary>
/// The types an execution is built for: the search space and problem it operates over, and the search state it
/// produces.
/// </summary>
/// <remarks>
/// Built where an execution graph is created — by a run, or by validation asking what a run would do — and passed down
/// through the configuration and parameter mappings for declared children. A configuration reads the parts it is written
/// about and ignores the rest.
/// <para>
/// A meta algorithm or an adapting operator that starts an <em>inner</em> execution over different types states that
/// execution on the slot of its child, through <see cref="Parameter{TOwner, TValue}.ChildExecution"/>. Every signature
/// belongs to exactly one execution, so the outer one never reaches children that belong to the inner.
/// </para>
/// </remarks>
public readonly record struct ExecutionSignature(Type SearchSpace, Type Problem, Type SearchState)
{
    // Equal configurations count separately, and comparing them by value would walk everything below them.
    private static readonly IEqualityComparer<(IConfigurationNode Node, ExecutionSignature Execution)> ByReference =
        EqualityComparer<(IConfigurationNode Node, ExecutionSignature Execution)>.Create(
            static (left, right) => ReferenceEquals(left.Node, right.Node) && left.Execution == right.Execution,
            static key => HashCode.Combine(RuntimeHelpers.GetHashCode(key.Node), key.Execution));

    public static ExecutionSignature For<TSearchSpace, TProblem, TSearchState>() =>
        new(typeof(TSearchSpace), typeof(TProblem), typeof(TSearchState));

    /// <summary>
    /// Whether <paramref name="configuration"/> and the children it declares support this execution. An unset optional slot
    /// resolves to nothing, so a <see langword="null"/> configuration is supported.
    /// </summary>
    /// <remarks>
    /// A child is asked about the execution from <see cref="IConfigurationNode.ChildExecution"/> followed by its
    /// parameter's <see cref="Parameter{TOwner, TValue}.ChildExecution"/> mapping. Fixed-signature parents hand their
    /// declared types to children, matching construction. A parameter may state another execution instead. A reference
    /// list entry is not asked, because it is not a place in the graph.
    /// </remarks>
    public bool Supports(IConfigurationNode? configuration)
    {
        HashSet<(IConfigurationNode, ExecutionSignature)>? supported = null;
        return Supports(configuration, ref supported);
    }

    // Remembers which configurations with children support which execution, so that one shared over many levels is walked
    // once instead of once per path. Configurations without children stay out of it, so checking one allocates no set.
    private bool Supports(IConfigurationNode? configuration, ref HashSet<(IConfigurationNode, ExecutionSignature)>? supported)
    {
        if (configuration is null || (supported is not null && supported.Contains((configuration, this))))
            return true;
        if (!configuration.Supports(this))
            return false;
        var hasChildren = false;
        foreach (var parameter in configuration.GetParameters())
        {
            var children = parameter.GetChildren(configuration);
            if (children.Count == 0)
                continue;
            hasChildren = true;
            var childExecution = parameter.ChildExecution(configuration.ChildExecution(this));
            foreach (var child in children)
                if (!childExecution.Supports(child, ref supported))
                    return false;
        }

        if (hasChildren)
            (supported ??= new(ByReference)).Add((configuration, this));
        return true;
    }

    public override string ToString() => Describe(SearchSpace, Problem, SearchState);

    /// <summary>
    /// Names a search space and problem, and a search state where the caller is written about one, in the wording the
    /// mismatch message below uses.
    /// </summary>
    public static string Describe(Type searchSpace, Type problem, Type? searchState = null) =>
        searchState is null
            ? $"{Name(searchSpace)} with {Name(problem)}"
            : $"{Name(searchSpace)} with {Name(problem)} producing {Name(searchState)}";

    /// <summary>
    /// The exception an authoring base throws when it is asked for an execution it was not written for. One message
    /// for every role, so a mismatch reads the same wherever it is reported.
    /// </summary>
    public static InvalidOperationException Mismatch(object configuration, string writtenFor, string execution) =>
        new($"{Name(configuration.GetType())} is written for {writtenFor}, and cannot run over {execution}.");

    /// <summary>
    /// Names a type with its type arguments, so a generic wrapper reads <c>ObservingMutator&lt;RealVector, …&gt;</c>
    /// rather than by its metadata name.
    /// </summary>
    internal static string Name(Type type)
    {
        if (type.IsArray)
        {
            // Ranks read outermost first, as C# writes them: a vector of matrices is Double[][,], which the runtime
            // names Double[,][]. Each rank keeps the runtime's notation, such as [,] for a matrix.
            var ranks = new StringBuilder();
            var element = type;
            while (element.IsArray)
            {
                ranks.Append(element.Name.AsSpan(element.Name.LastIndexOf('[')));
                element = element.GetElementType()!;
            }

            return $"{Name(element)}{ranks}";
        }

        var tick = type.Name.IndexOf('`');
        if (tick < 0)
            return type.Name;

        // A nested type also carries its declaring type's arguments; its own are the last ones.
        var count = int.Parse(type.Name.AsSpan(tick + 1), CultureInfo.InvariantCulture);
        var arguments = type.GetGenericArguments()[^count..];
        return $"{type.Name[..tick]}<{string.Join(", ", arguments.Select(Name))}>";
    }
}
