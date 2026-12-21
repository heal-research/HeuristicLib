using HEAL.HeuristicLib.Execution;
using Value = HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Configuration;

/// <summary>Export the effective graph, including inherited defaults, by configuration identity.</summary>
/// <remarks>Use one writer per export or check. Paths are relative to the root, as in a <see cref="ValidationDiagnostic"/>.
/// Export messages prefix them with <c>root</c>.</remarks>
internal sealed class ConfigurationWriter(IReadOnlyDictionary<Type, string> identifiers, ConfigurationSettings conversions)
{
    private readonly Dictionary<IConfigurationNode, string?> names = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<string, ConfigurationDefinition> definitions = new(StringComparer.Ordinal);
    private readonly HashSet<IConfigurationNode> active = new(ReferenceEqualityComparer.Instance);
    // Only a check collects. Writing stops at the first problem.
    private List<ValidationDiagnostic>? diagnostics;
    private int nextId;

    public ConfigurationDocument Write(IConfigurationNode root)
    {
        var definition = Export(root);
        return new ConfigurationDocument(definition, [.. definitions.Select(pair => (pair.Key, pair.Value))]);
    }

    /// <summary>Runs the same export, but reports every independent problem instead of stopping at the first.</summary>
    public ValidationReport Check(IConfigurationNode root)
    {
        diagnostics = [];
        Export(root);
        return new ValidationReport(diagnostics.ToValueArray());
    }

    private ConfigurationDefinition Export(IConfigurationNode root)
    {
        CountUses(root, "");
        return Describe(root, "");
    }

    private void CountUses(IConfigurationNode node, string path)
    {
        if (!names.TryAdd(node, null))
        {
            names[node] ??= $"node{++nextId}";
            return;
        }
        // Include reference lists such as Sharing.Shared even though execution does not traverse them.
        foreach (var parameter in node.GetParameters())
        {
            var location = ParameterPathResolution.Combine(path, parameter.Name);
            switch (parameter.GetValue(node))
            {
                case CancellationToken or Delegate:
                    Report(location, "runtime-only value. Supply it when starting the run.");
                    break;
                case var _ when ParameterDescription.IsSetting(parameter):
                    break;
                case IConfigurationNode child:
                    CountUses(child, location);
                    break;
                case IReadOnlyList<IConfigurationNode> list:
                    for (var i = 0; i < list.Count; i++)
                        if (list[i] is { } item)
                            CountUses(item, $"{location}[{i}]");
                    break;
            }
        }
    }

    // Each problem is reported once, at the first path that reaches it. A check continues with placeholders and discards the document.
    private ConfigurationDefinition Describe(IConfigurationNode node, string path)
    {
        var type = node.GetType();
        var open = type.IsGenericType ? type.GetGenericTypeDefinition() : type;
        if (!active.Add(node))
        {
            Report(path, "cyclic configuration dependency.");
            return new ConfigurationDefinition(type.Name);
        }
        if (!identifiers.TryGetValue(open, out var id))
            Report(path, $"{type} is not exposed by this catalog.");

        ValueMap<string, Value> settings = default;
        foreach (var parameter in node.GetParameters())
        {
            var location = ParameterPathResolution.Combine(path, parameter.Name);
            var value = parameter.GetValue(node) switch
            {
                // Counting uses has reported it.
                CancellationToken or Delegate => Value.Null,
                var setting when ParameterDescription.IsSetting(parameter) =>
                    Encode(location, () => conversions.Encode(setting, parameter.ValueType)),
                IConfigurationNode child => Child(child, location),
                IReadOnlyList<IConfigurationNode> list => new Value.Sequence([.. list.Select((item, i) => Child(item, $"{location}[{i}]"))]),
                null => Value.Null,
                _ => Report(location, "expected a configuration.")
            };
            settings = settings.SetItem(parameter.Name, value);
        }
        // A chosen type argument is stored by the name of its option.
        foreach (var (name, parameter) in TypeChoice.Declared(type))
            settings = settings.SetItem(name, Encode(ParameterPathResolution.Combine(path, name),
                () => conversions.OptionName(type.GetGenericArguments()[parameter.GenericParameterPosition])));
        active.Remove(node);
        return new ConfigurationDefinition(id ?? type.Name, settings);
    }

    private Value Child(IConfigurationNode? child, string path)
    {
        if (child == null)
            return Report(path, "expected a configuration.");
        if (names[child] is not { } id)
            return Describe(child, path);
        // Inside a cycle a check stores a placeholder first. The outer description replaces it.
        if (!definitions.ContainsKey(id))
            definitions[id] = Describe(child, path);
        return new Value.Reference(id);
    }

    private Value Encode(string path, Func<Value> encode)
    {
        try
        {
            return encode();
        }
        catch (Exception error) when (ConfigurationSettings.IsConversionError(error))
        {
            return Report(path, error.Message, error);
        }
    }

    /// <summary>Throws while writing. A check records the problem and continues with a null placeholder.</summary>
    private Value Report(string path, string message, Exception? error = null)
    {
        if (diagnostics is null)
            throw new InvalidOperationException($"{Format(path)}: {message}", error);
        diagnostics.Add(new ValidationDiagnostic(path, message));
        return Value.Null;
    }

    private static string Format(string path) => path.Length == 0 ? "root" : $"root.{path}";
}
