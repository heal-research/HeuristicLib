using System.Globalization;
using HEAL.HeuristicLib.Execution;
using static HEAL.HeuristicLib.Prototypes.Documents.ConfigurationValue;

namespace HEAL.HeuristicLib.Prototypes.Documents;

/// <summary>One immutable draft or complete configuration with document-local references.</summary>
/// <remarks>Each inline occurrence is independent. Only a reference establishes shared identity.</remarks>
public sealed record ConfigurationDocument
{
    public ConfigurationDefinition Root { get; }
    public ValueMap<string, ConfigurationDefinition> Definitions { get; }
    public int Version { get; }

    public ConfigurationDocument(ConfigurationDefinition root, ValueMap<string, ConfigurationDefinition> definitions = default, int version = 1)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(version);
        foreach (var (id, definition) in definitions)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(id);
            ArgumentNullException.ThrowIfNull(definition);
        }
        Root = root;
        Definitions = definitions;
        Version = version;
    }

    public ConfigurationDocument WithDefinition(string id, ConfigurationDefinition definition) =>
        new(Root, Definitions.SetItem(id, definition), Version);

    /// <summary>Removing a definition leaves its references in place for inspection or repair.</summary>
    public ConfigurationDocument WithoutDefinition(string id) => new(Root, Definitions.Remove(id), Version);

    /// <summary>Follow references along the path. At the final slot return the stored value, including a reference.</summary>
    public ConfigurationValue GetParameterValue(string path) => Locate(path).Slots.Peek().Read(path);

    /// <summary>Set or insert a setting in an existing owner. Replacing a reference changes only that slot.</summary>
    public ConfigurationDocument WithParameterValue(string path, ConfigurationValue value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return Change(path, value);
    }

    /// <summary>Remove a supplied setting or list item. Use an explicit null to keep a setting present.</summary>
    public ConfigurationDocument WithoutParameterValue(string path) => Change(path, null);

    private ConfigurationDocument Change(string path, ConfigurationValue? value)
    {
        var (id, slots) = Locate(path);
        var updated = slots.Pop().Replace(path, value);
        while (slots.TryPop(out var parent))
            updated = parent.Replace(path, updated);
        return id is null ? new ConfigurationDocument(updated, Definitions, Version) : WithDefinition(id, updated);
    }

    private (string? Id, Stack<Slot> Slots) Locate(string path)
    {
        // ParameterPath exposes the validated text publicly. Its parsed steps are internal to core.
        var segments = ParameterPath.Parse(path).Text.Split('.');
        var owner = Root;
        var slots = new Stack<Slot>();
        string? id = null;
        for (var i = 0; i < segments.Length; i++)
        {
            var segment = segments[i];
            var bracket = segment.IndexOf('[');
            var slot = bracket < 0
                ? new Slot(owner, segment, null)
                : new Slot(owner, segment[..bracket], int.Parse(segment.AsSpan()[(bracket + 1)..^1], CultureInfo.InvariantCulture));
            slots.Push(slot);
            if (i == segments.Length - 1)
                break;

            var child = slot.Read(path);
            if (child is Reference link)
            {
                if (!Definitions.TryGetValue(link.Id, out owner))
                    throw new KeyNotFoundException($"'{path}' refers to missing definition '{link.Id}'.");
                // Edits propagate back to the last named definition. All links to that definition stay intact.
                id = link.Id;
                slots.Clear();
            }
            else
            {
                owner = child as ConfigurationDefinition
                    ?? throw new ArgumentException($"'{segment}' in '{path}' does not hold a configuration.", nameof(path));
            }
        }
        return (id, slots);
    }

    private readonly record struct Slot(ConfigurationDefinition Owner, string Name, int? Index)
    {
        public ConfigurationValue Read(string path) =>
            Index is int i ? Items(path, i)[i] : StoredValue(path);

        private ConfigurationValue StoredValue(string path) =>
            Owner.Parameters.TryGetValue(Name, out var value) ? value
                : throw new KeyNotFoundException($"'{Name}' is missing in '{path}'.");

        private ValueArray<ConfigurationValue> Items(string path, int i)
        {
            if (StoredValue(path) is not Sequence sequence || i >= sequence.Items.Count)
                throw new ArgumentException($"'{Name}[{i}]' is not an available list item in '{path}'.", nameof(path));
            return sequence.Items;
        }

        public ConfigurationDefinition Replace(string path, ConfigurationValue? value)
        {
            if (Index is int i)
            {
                var items = Items(path, i).AsImmutableArray();
                value = new Sequence(value is null ? items.RemoveAt(i) : items.SetItem(i, value));
            }
            return new ConfigurationDefinition(Owner.Type, value is null
                ? Owner.Parameters.Remove(Name)
                : Owner.Parameters.SetItem(Name, value));
        }
    }

    /// <summary>Check all references, including unused definitions. No catalog or execution context is needed.</summary>
    public ValidationReport ValidateReferences()
    {
        var findings = new List<ValidationDiagnostic>();
        var active = new HashSet<string>(StringComparer.Ordinal);
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Stack<(ConfigurationValue? Value, string Path)>();
        foreach (var (id, _) in Definitions)
            pending.Push((new Reference(id), $"definitions[{id}]"));
        pending.Push((Root, "root"));

        while (pending.TryPop(out var entry))
        {
            var (value, path) = entry;
            switch (value)
            {
                case Reference link:
                    if (!Definitions.TryGetValue(link.Id, out var definition))
                        findings.Add(new(path, $"Missing definition '{link.Id}'."));
                    else if (active.Contains(link.Id))
                        findings.Add(new(path, $"Cyclic reference to '{link.Id}'."));
                    else if (visited.Add(link.Id))
                    {
                        active.Add(link.Id);
                        // Exit the definition after visiting its descendants, including forward references.
                        pending.Push((null, link.Id));
                        pending.Push((definition, $"definitions[{link.Id}]"));
                    }
                    break;
                case null:
                    active.Remove(path);
                    break;
                case ConfigurationDefinition node:
                    foreach (var (name, child) in node.Parameters)
                        pending.Push((child, $"{path}.{name}"));
                    break;
                case ConfigurationValue.Data data:
                    foreach (var (name, field) in data.Fields)
                        pending.Push((field, $"{path}[{name}]"));
                    break;
                case Sequence sequence:
                    for (var i = 0; i < sequence.Items.Count; i++)
                        pending.Push((sequence.Items[i], $"{path}[{i}]"));
                    break;
            }
        }
        return new ValidationReport(findings.ToValueArray());
    }
}
