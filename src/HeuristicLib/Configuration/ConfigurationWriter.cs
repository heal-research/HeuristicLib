using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Inspection;
using Value = HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Configuration;

/// <summary>Export the effective graph, including inherited defaults, by configuration identity.</summary>
internal sealed class ConfigurationWriter(IReadOnlyDictionary<Type, string> identifiers, ConfigurationSettings conversions)
{
    private readonly Dictionary<IConfigurationNode, string?> names = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<string, ConfigurationDefinition> definitions = new(StringComparer.Ordinal);
    private readonly HashSet<IConfigurationNode> active = new(ReferenceEqualityComparer.Instance);
    private int nextId;

    public ConfigurationDocument Write(IConfigurationNode root)
    {
        CountUses(root, "root");
        var definition = Describe(root, "root");
        return new ConfigurationDocument(definition, [.. definitions.Select(pair => (pair.Key, pair.Value))]);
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
            var location = $"{path}.{parameter.Name}";
            switch (parameter.GetValue(node))
            {
                case CancellationToken or Delegate:
                    throw new InvalidOperationException($"{location}: runtime-only value. Supply it when starting the run.");
                case var _ when ParameterDescription.IsSetting(parameter):
                    break;
                case IConfigurationNode child:
                    CountUses(child, location);
                    break;
                case IReadOnlyList<IConfigurationNode> list:
                    for (var i = 0; i < list.Count; i++)
                        CountUses(list[i], $"{location}[{i}]");
                    break;
            }
        }
    }

    private ConfigurationDefinition Describe(IConfigurationNode node, string path)
    {
        var type = node.GetType();
        var open = type.IsGenericType ? type.GetGenericTypeDefinition() : type;
        if (!identifiers.TryGetValue(open, out var id))
            throw new InvalidOperationException($"{path}: {type} is not exposed by this catalog.");
        if (!active.Add(node))
            throw new InvalidOperationException($"{path}: cyclic configuration dependency.");

        ValueMap<string, Value> settings = default;
        foreach (var parameter in node.GetParameters())
        {
            var location = $"{path}.{parameter.Name}";
            var value = parameter.GetValue(node) switch
            {
                var setting when ParameterDescription.IsSetting(parameter) => conversions.Encode(setting, parameter.ValueType, location),
                IConfigurationNode child => Child(child, location),
                IReadOnlyList<IConfigurationNode> list => new Value.Sequence([.. list.Select((item, i) => Child(item, $"{location}[{i}]"))]),
                null => Value.Null,
                _ => throw new InvalidOperationException($"{location}: expected a configuration.")
            };
            settings = settings.SetItem(parameter.Name, value);
        }
        if (open == typeof(CountedAlgorithm<,,>))
            settings = settings.SetItem("Observation", ConfigurationSettings.ObservationName(type.GetGenericArguments()[2], path));
        active.Remove(node);
        return new ConfigurationDefinition(id, settings);
    }

    private Value Child(IConfigurationNode child, string path)
    {
        if (names[child] is not { } id)
            return Describe(child, path);
        if (!definitions.ContainsKey(id))
            definitions.Add(id, Describe(child, path));
        return new Value.Reference(id);
    }
}
