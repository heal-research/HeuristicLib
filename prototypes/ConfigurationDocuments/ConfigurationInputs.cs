using System.Reflection;

namespace HEAL.HeuristicLib.Prototypes.Documents;

/// <summary>Generated calls use the same conversions and shared instance cache as reflected constructors.</summary>
internal sealed class ConfigurationInputs(ConfigurationReader reader, ConfigurationDefinition definition)
{
    internal void RequireKnown(params string[] names)
    {
        foreach (var (name, _) in definition.Parameters)
            if (!names.Contains(name, StringComparer.Ordinal))
                throw new InvalidOperationException($"{name}: unknown setting on '{definition.Type}'.");
    }

    internal bool Contains(string name) => definition.Parameters.ContainsKey(name);

    internal T Get<T>(string name, bool nullable) =>
        (T)reader.Decode(ConfigurationReader.Required(definition, name), typeof(T), name,
            nullable ? NullabilityState.Nullable : NullabilityState.NotNull)!;
}
