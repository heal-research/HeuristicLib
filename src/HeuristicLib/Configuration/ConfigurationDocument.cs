using System.Diagnostics.CodeAnalysis;
using HEAL.HeuristicLib.Execution;
using static HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Configuration;

/// <summary>One immutable draft or complete configuration with document-local references.</summary>
/// <remarks>Each inline occurrence is independent. Only a reference establishes shared identity.</remarks>
public sealed record ConfigurationDocument
{
    internal const int CurrentVersion = 1;

    public ConfigurationDefinition Root { get; }
    public ValueMap<string, ConfigurationDefinition> Definitions { get; }
    public int Version { get; }

    public ConfigurationDocument(ConfigurationDefinition root, ValueMap<string, ConfigurationDefinition> definitions = default, int version = CurrentVersion)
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

    /// <summary>Removes the value at the path, if any, so that it does not constrain the slot it would vacate.</summary>
    /// <remarks>
    /// Like <see cref="WithoutParameterValue"/>, this removes one occurrence: a referenced definition keeps its other uses,
    /// and a path through a referenced definition edits it for all uses. An absent target or a path that cannot be followed
    /// leaves the draft unchanged.
    /// </remarks>
    internal ConfigurationDocument WithoutOccurrence(string path)
    {
        var remaining = ParameterPath.Parse(path).Steps.Count;
        foreach (var slot in Trace(path))
        {
            // An absent target leaves nothing to remove. Before the target, the caller reports a path the trace cannot follow.
            if (!slot.TryRead(out var value))
                return this;
            if (--remaining == 0)
                return WithoutParameterValue(path);
            if (value is Reference link ? !Definitions.ContainsKey(link.Id) : value is not ConfigurationDefinition)
                return this;
        }
        return this;
    }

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
        var slots = new Stack<Slot>();
        string? id = null;
        foreach (var slot in Trace(path))
        {
            if (slot.Definition != null)
            {
                id = slot.Definition;
                slots.Clear();
            }
            slots.Push(slot);
        }
        return (id, slots);
    }

    internal IEnumerable<Slot> Trace(string path)
    {
        var steps = ParameterPath.Parse(path).Steps;
        var owner = Root;
        string? id = null;
        for (var i = 0; i < steps.Count; i++)
        {
            var step = steps[i];
            var slot = new Slot(owner, step.Name, step.Index, id);
            yield return slot;
            if (i == steps.Count - 1)
                yield break;

            id = null;
            var child = slot.Read(path);
            if (child is Reference link)
            {
                if (!Definitions.TryGetValue(link.Id, out owner))
                    throw new KeyNotFoundException($"'{path}' refers to missing definition '{link.Id}'.");
                id = link.Id;
            }
            else
            {
                owner = child as ConfigurationDefinition
                    ?? throw new ArgumentException($"'{ParameterPathResolution.Format([step])}' in '{path}' does not hold a configuration.", nameof(path));
            }
        }
    }

    internal readonly record struct Slot(ConfigurationDefinition Owner, string Name, int? Index, string? Definition)
    {
        public ConfigurationValue Read(string path) =>
            Index is int i ? Items(path, i)[i] : StoredValue(path);

        public bool TryRead([NotNullWhen(true)] out ConfigurationValue? value)
        {
            value = null;
            if (!Owner.Parameters.TryGetValue(Name, out var stored))
                return false;
            if (Index is not int i)
                value = stored;
            else if (stored is Sequence sequence && i < sequence.Items.Count)
                value = sequence.Items[i];
            return value is not null;
        }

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
