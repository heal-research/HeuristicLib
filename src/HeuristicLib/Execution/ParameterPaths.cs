using System.Globalization;

namespace HEAL.HeuristicLib.Execution;

/// <summary>A parameter reached from a root configuration, with the path that names it and its current value.</summary>
/// <param name="Path">The parameter names from the root, such as <c>Mutator.MutationStrength</c>.</param>
/// <param name="Parameter">The descriptor declared by the configuration that holds the value.</param>
/// <param name="Value">The value the configuration stores, which for a list is the stored list.</param>
public readonly record struct ParameterValue(string Path, IParameter Parameter, object? Value);

/// <summary>Reads and sets parameters by path, for callers that address settings by name rather than by typed property.</summary>
/// <remarks>
/// <para>
/// Typed code reads properties and copies configurations with <c>with</c>. A path serves experiments, interop and user
/// interfaces, which receive parameter names as data. It names parameters from the root, separated by dots, such as
/// <c>Mutator.MutationStrength</c>, and a zero-based index selects one configuration of a list parameter, such as
/// <c>Algorithms[1].PopulationSize</c>. A path reaches what the configurations declare, so a reference list entry or what
/// a delegate creates is not part of one.
/// </para>
/// <para>
/// A path locates a configuration node, and setting a value changes that node wherever the graph holds it, as a
/// <see cref="Substitution"/> would. The receiver is not changed.
/// </para>
/// </remarks>
public static class ParameterPathExtensions
{
    extension(IConfigurationNode root)
    {
        /// <summary>Lists every parameter reachable from this configuration with its path and value, depth first in declaration order.</summary>
        /// <remarks>
        /// A configuration's parameters follow the parameter that holds it. A configuration the graph holds in several places
        /// lists its parameters once, under the first path that reaches it.
        /// </remarks>
        public IReadOnlyList<ParameterValue> GetParameterValues()
        {
            var values = new List<ParameterValue>();
            ParameterPath.Collect(root, "", values, new HashSet<IConfigurationNode>(ReferenceEqualityComparer.Instance));
            return values;
        }

        /// <summary>Returns the descriptor of the parameter the path names, which states its type and intended range.</summary>
        /// <remarks>For a list entry, such as <c>Algorithms[1]</c>, this is the list parameter.</remarks>
        /// <exception cref="ArgumentException">The path does not name a parameter of this configuration graph.</exception>
        public IParameter GetParameter(string path) => ParameterPath.Resolve(root, path).Parameter;

        /// <summary>Reads the value the path names.</summary>
        /// <exception cref="ArgumentException">The path does not name a parameter of this configuration graph.</exception>
        public object? GetParameterValue(string path)
        {
            var target = ParameterPath.Resolve(root, path);
            return target.Index is int index ? target.Parameter.GetChildren(target.Owner)[index] : target.Parameter.GetValue(target.Owner);
        }

        /// <inheritdoc cref="WithParameterValue{TRoot}(TRoot, string, object?)"/>
        /// <remarks>
        /// For callers that hold a configuration without its static type, such as a user interface or interop, which cannot
        /// infer a type argument.
        /// </remarks>
        public IConfigurationNode WithParameterValue(string path, object? value) => ParameterPath.With(root, path, value);
    }

    extension<TRoot>(TRoot root) where TRoot : class, IConfigurationNode
    {
        /// <summary>Returns this configuration graph with the parameter the path names set to the value.</summary>
        /// <remarks>
        /// A value of another numeric type is converted when the conversion loses nothing, so that values from interop or
        /// serialized data fit. The configuration that declares the parameter changes wherever the graph holds it.
        /// </remarks>
        /// <exception cref="ArgumentException">The path does not name a parameter, or the value does not fit its declared type.</exception>
        public TRoot WithParameterValue(string path, object? value) => ParameterPath.With(root, path, value);
    }
}

// Resolves paths against a configuration graph.
internal static class ParameterPath
{
    // What a path names: the parameter, the configuration that declares it and, for a list entry, its index.
    internal readonly record struct Target(IConfigurationNode Owner, IParameter Parameter, int? Index);

    internal static Target Resolve(IConfigurationNode root, string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var segments = path.Split('.');
        var owner = root;
        for (var position = 0; position < segments.Length - 1; position++)
        {
            var (parameter, index) = Step(owner, segments, position, path);
            owner = Child(owner, parameter, index, path, string.Join('.', segments[..(position + 1)]));
        }
        var (last, lastIndex) = Step(owner, segments, segments.Length - 1, path);
        return new Target(owner, last, lastIndex);
    }

    internal static TRoot With<TRoot>(TRoot root, string path, object? value)
        where TRoot : class, IConfigurationNode
    {
        var target = Resolve(root, path);
        var fitted = Fit(value, target.Parameter.ValueType);
        return root.Substitute(Substitution.Of<IConfigurationNode>(target.Owner, owner => target.Index is int index
            ? WithEntry(owner, target.Parameter, index, fitted, path)
            : WithValue(owner, target.Parameter, fitted, path)));
    }

    private static (IParameter Parameter, int? Index) Step(IConfigurationNode owner, string[] segments, int position, string path)
    {
        var (name, index) = Parse(segments[position], path);
        var reached = string.Join('.', segments[..position]);
        var parameter = Find(owner, name, path, reached);
        if (index is int entry)
            CheckEntry(owner, parameter, entry, path, reached);
        return (parameter, index);
    }

    internal static void Collect(IConfigurationNode node, string prefix, List<ParameterValue> values, HashSet<IConfigurationNode> listed)
    {
        if (!listed.Add(node))
            return;
        foreach (var parameter in node.GetParameters())
        {
            var path = prefix + parameter.Name;
            values.Add(new ParameterValue(path, parameter, parameter.GetValue(node)));
            var children = parameter.GetChildren(node);
            if (IsList(parameter))
            {
                for (var index = 0; index < children.Count; index++)
                    Collect(children[index], $"{path}[{index}].", values, listed);
            }
            else if (children.Count == 1)
            {
                Collect(children[0], path + ".", values, listed);
            }
        }
    }

    // Converts an integer or floating-point value to the declared numeric type when the conversion loses nothing, which is
    // what values from interop and serialized data need; anything else is left for the parameter to reject. A value is read
    // through IConvertible, so that number types of other runtimes, such as Python integers, convert as well.
    internal static object? Fit(object? value, Type declared)
    {
        var type = Nullable.GetUnderlyingType(declared) ?? declared;
        if (value is null || type.IsInstanceOfType(value) || value is not IConvertible number)
            return value;
        var source = number.GetTypeCode();
        return (Type.GetTypeCode(type), Integral(source), source is TypeCode.Double or TypeCode.Single) switch
        {
            (TypeCode.Int32, true, _) when number.ToInt64(CultureInfo.InvariantCulture) is var integer and >= int.MinValue and <= int.MaxValue => (int)integer,
            (TypeCode.Int32, _, true) when number.ToDouble(CultureInfo.InvariantCulture) is var real && double.IsInteger(real) && real is >= int.MinValue and <= int.MaxValue => (int)real,
            (TypeCode.Int64, true, _) => number.ToInt64(CultureInfo.InvariantCulture),
            (TypeCode.Int64, _, true) when number.ToDouble(CultureInfo.InvariantCulture) is var real && double.IsInteger(real) && real is >= long.MinValue and < long.MaxValue => (long)real,
            (TypeCode.Double, true, _) when number.ToInt64(CultureInfo.InvariantCulture) is var integer && (long)(double)integer == integer => (double)integer,
            (TypeCode.Double, _, true) => number.ToDouble(CultureInfo.InvariantCulture),
            _ => value,
        };
    }

    // Integer type codes whose values fit a long.
    private static bool Integral(TypeCode code) => code is >= TypeCode.SByte and <= TypeCode.Int64 and not TypeCode.UInt64;

    internal static IConfigurationNode WithValue(IConfigurationNode owner, IParameter parameter, object? value, string path)
    {
        if (!parameter.AcceptsValue(value))
            throw new ArgumentException($"'{path}' is declared as {ExecutionSignature.Name(parameter.ValueType)} and cannot hold {Describe(value)}.", nameof(value));
        return parameter.WithValue(owner, value);
    }

    internal static IConfigurationNode WithEntry(IConfigurationNode owner, IParameter parameter, int index, object? value, string path)
    {
        if (value is not IConfigurationNode entry || !parameter.ValueType.IsInstanceOfType(entry))
            throw new ArgumentException($"'{path}' holds {ExecutionSignature.Name(parameter.ValueType)} and cannot hold {Describe(value)}.", nameof(value));
        return parameter.Rewrite(owner, new EntryRewriter($"{parameter.Name}[{index}]", entry));
    }

    private static (string Name, int? Index) Parse(string segment, string path)
    {
        var open = segment.IndexOf('[');
        if (open < 0)
            return segment.Length > 0 ? (segment, null) : throw Malformed(path);
        if (open == 0 || !segment.EndsWith(']') ||
            !int.TryParse(segment.AsSpan(open + 1, segment.Length - open - 2), NumberStyles.None, CultureInfo.InvariantCulture, out var index))
            throw Malformed(path);
        return (segment[..open], index);
    }

    private static IParameter Find(IConfigurationNode owner, string name, string path, string reached)
    {
        var parameters = owner.GetParameters();
        var matches = parameters.Where(parameter => parameter.Name == name).ToArray();
        if (matches.Length == 1)
            return matches[0];
        var at = reached.Length == 0 ? "the root" : $"'{reached}'";
        var declared = parameters.Count == 0 ? "no parameters" : $"the parameters {string.Join(", ", parameters.Select(parameter => parameter.Name))}";
        throw new ArgumentException($"'{path}' does not name a parameter: {ExecutionSignature.Name(owner.GetType())} at {at} declares {declared}.", nameof(path));
    }

    private static void CheckEntry(IConfigurationNode owner, IParameter parameter, int index, string path, string reached)
    {
        if (!IsList(parameter))
            throw new ArgumentException($"'{path}' indexes {Describe(reached, parameter)}, which holds no list of configurations.", nameof(path));
        var count = parameter.GetChildren(owner).Count;
        if (index >= count)
            throw new ArgumentException($"'{path}' indexes {Describe(reached, parameter)}, which holds {count} configurations.", nameof(path));
    }

    private static IConfigurationNode Child(IConfigurationNode owner, IParameter parameter, int? index, string path, string reached)
    {
        if (index is int entry)
            return parameter.GetChildren(owner)[entry];
        if (IsList(parameter))
            throw new ArgumentException($"'{path}' continues past the list '{reached}'; select one configuration by index, as in '{reached}[0]'.", nameof(path));
        var children = parameter.GetChildren(owner);
        if (children.Count == 1)
            return children[0];
        var value = parameter.GetValue(owner);
        throw new ArgumentException(value is null
            ? $"'{path}' continues past '{reached}', which is empty."
            : $"'{path}' continues past '{reached}', which holds the setting {Describe(value)} rather than a configuration.", nameof(path));
    }

    // A list parameter holds its entries as places in the graph; a reference list names configurations placed elsewhere.
    private static bool IsList(IParameter parameter) => parameter.HoldsList;

    private static string Describe(string reached, IParameter parameter) =>
        reached.Length == 0 ? $"'{parameter.Name}'" : $"'{reached}.{parameter.Name}'";

    private static string Describe(object? value) => value switch
    {
        null => "null",
        IConfigurationNode or System.Collections.IEnumerable and not string => $"a {ExecutionSignature.Name(value.GetType())}",
        _ => string.Create(CultureInfo.InvariantCulture, $"the {ExecutionSignature.Name(value.GetType())} {value}"),
    };

    private static ArgumentException Malformed(string path) =>
        new($"'{path}' is not a parameter path: separate parameter names with dots and index a list as in 'Algorithms[1]'.", nameof(path));

    // Puts the entry into one list slot and leaves every other slot as it is.
    private sealed class EntryRewriter(string slot, IConfigurationNode entry) : ISlotRewriter
    {
        public IConfigurationNode Slot(IConfigurationNode owner, string name, Type slotType, IConfigurationNode child) => name == slot ? entry : child;

        public IConfigurationNode Reference(string name, IConfigurationNode entry) => entry;

        public void Boundary(IConfigurationNode owner, string name)
        {
        }
    }
}
