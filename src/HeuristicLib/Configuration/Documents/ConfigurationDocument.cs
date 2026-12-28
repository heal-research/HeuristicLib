using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;
using static HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Configuration;

/// <summary>One immutable draft or complete configuration with document-local references.</summary>
/// <remarks>Each inline occurrence is independent. Only a reference establishes shared identity.</remarks>
[JsonConverter(typeof(ConfigurationDocumentConverter))]
public sealed record ConfigurationDocument
{
    internal const int CurrentVersion = 1;

    internal static readonly string DepthMessage =
        $"exceeds the maximum depth of {ConfigurationLimits.Depth} nested configurations. Flatten the composition, for example by listing its steps in one pipeline.";

    internal static string NewerVersion(int version)
    {
        return $"The document has format version {version}, but this library reads versions up to {CurrentVersion}. Update the library to read it.";
    }

    public ConfigurationDefinition Root { get; }
    public ValueMap<string, ConfigurationDefinition> Definitions { get; }
    public int Version { get; }

    public ConfigurationDocument(ConfigurationDefinition root, ValueMap<string, ConfigurationDefinition> definitions = default, int version = CurrentVersion)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(version);
        foreach (var (id, _) in definitions)
            ArgumentException.ThrowIfNullOrWhiteSpace(id);
        Root = root;
        Definitions = definitions;
        Version = version;
    }

    // Does not check the identifiers again, which would make many changes to a document with many definitions slow.
    private ConfigurationDocument(
        ConfigurationDocument original, ConfigurationDefinition root, ValueMap<string, ConfigurationDefinition> definitions)
    {
        Root = root;
        Definitions = definitions;
        Version = original.Version;
    }

    public ConfigurationDocument WithDefinition(string id, ConfigurationDefinition definition)
    {
        return new(Root, Definitions.SetItem(id, definition), Version);
    }

    /// <summary>Removing a definition leaves its references in place for inspection or repair.</summary>
    public ConfigurationDocument WithoutDefinition(string id) => new(Root, Definitions.Remove(id), Version);

    /// <summary>Follow references along the path. At the final slot return the stored value, including a reference.</summary>
    public ConfigurationValue GetParameterValue(string path)
    {
        var parsed = ParameterPath.Parse(path);
        return Locate(parsed).Slots.Peek().Read(parsed);
    }

    /// <summary>Set or insert a setting in an existing owner. Replacing a reference changes only that slot.</summary>
    public ConfigurationDocument WithParameterValue(string path, ConfigurationValue value)
    {
        return WithParameterValue(ParameterPath.Parse(path), value);
    }

    internal ConfigurationDocument WithParameterValue(ParameterPath path, ConfigurationValue value) => Change(path, value);

    /// <summary>Remove a supplied setting or list item. Use an explicit null to keep a setting present.</summary>
    public ConfigurationDocument WithoutParameterValue(string path) => Change(ParameterPath.Parse(path), null);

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
            if (!LeadsOn(value))
                return this;
        }
        return this;
    }

    private bool LeadsOn(ConfigurationValue value)
    {
        return value is Reference link ? Definitions.ContainsKey(link.Id) : value is ConfigurationDefinition;
    }

    /// <summary>
    /// Where the setting that the path names is or would be, or null when the document does not state a configuration on the way.
    /// </summary>
    /// <remarks>A path through a reference continues at its definition.</remarks>
    internal ValidationLocation? FindLocation(ParameterPath path)
    {
        var location = RootLocation;
        var remaining = path.Steps.Count;
        foreach (var slot in Trace(path))
        {
            location = (slot.Definition is null ? location : DefinitionLocation(slot.Definition)).Then(slot.Name);
            if (slot.Index is int index)
                location = location.At(index);
            var isStated = slot.TryRead(out var value);
            if (--remaining == 0)
                return isStated || slot.Index is null ? location : null;
            if (!isStated || !LeadsOn(value!))
                return null;
        }
        return null;
    }

    /// <summary>Leaves out the definitions that the root does not reach.</summary>
    internal ConfigurationDocument WithUsedDefinitions()
    {
        if (Definitions.IsEmpty)
            return this;
        var used = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Stack<ConfigurationValue>([Root]);
        while (pending.TryPop(out var value))
        {
            if (value is Reference link)
            {
                if (Definitions.TryGetValue(link.Id, out var definition) && used.Add(link.Id))
                    pending.Push(definition);
                continue;
            }
            foreach (var (child, _) in Children(value, RootLocation))
                pending.Push(child);
        }
        return used.Count == Definitions.Count
            ? this
            : new ConfigurationDocument(Root, [.. used.Select(id => (id, Definitions[id]))], Version);
    }

    private ConfigurationDocument Change(ParameterPath path, ConfigurationValue? value)
    {
        var (id, slots) = Locate(path);
        var updated = slots.Pop().Replace(path, value);
        while (slots.TryPop(out var parent))
            updated = parent.Replace(path, updated);
        return id is null
            ? new ConfigurationDocument(this, updated, Definitions)
            : new ConfigurationDocument(this, Root, Definitions.SetItem(id, updated));
    }

    private (string? Id, Stack<Slot> Slots) Locate(ParameterPath path)
    {
        var slots = new Stack<Slot>();
        string? id = null;
        foreach (var slot in Trace(path))
        {
            if (slot.Definition is not null)
            {
                id = slot.Definition;
                slots.Clear();
            }
            slots.Push(slot);
        }
        return (id, slots);
    }

    internal IEnumerable<Slot> Trace(string path) => Trace(ParameterPath.Parse(path));

    private IEnumerable<Slot> Trace(ParameterPath path)
    {
        var steps = path.Steps;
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
        public ConfigurationValue Read(ParameterPath path)
        {
            return Index is int i ? Items(path, i)[i] : StoredValue(path);
        }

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

        private ConfigurationValue StoredValue(ParameterPath path)
        {
            return Owner.Parameters.TryGetValue(Name, out var value)
                ? value
                : throw new KeyNotFoundException($"'{Name}' is missing in '{path}'.");
        }

        private ValueArray<ConfigurationValue> Items(ParameterPath path, int i)
        {
            if (StoredValue(path) is not Sequence sequence || i >= sequence.Items.Count)
                throw new ArgumentException($"'{Name}[{i}]' is not an available list item in '{path}'.", nameof(path));
            return sequence.Items;
        }

        public ConfigurationDefinition Replace(ParameterPath path, ConfigurationValue? value)
        {
            if (Index is int i)
            {
                var items = Items(path, i).AsImmutableArray();
                value = new Sequence(value is null ? items.RemoveAt(i) : items.SetItem(i, value));
            }
            return Owner.WithParameter(Name, value);
        }
    }

    /// <summary>Check all references, including unused definitions. No catalog or execution context is needed.</summary>
    /// <remarks>
    /// A finding is located at the reference, with the code <see cref="ConfigurationCodes.MissingReference"/> or
    /// <see cref="ConfigurationCodes.CyclicReference"/>.
    /// </remarks>
    public ValidationReport ValidateReferences() => ValidateReferences(null);

    /// <param name="rootDefinition">The definition that the root is a changed copy of, if any. A reference to it is a cycle.</param>
    internal ValidationReport ValidateReferences(string? rootDefinition)
    {
        var findings = new List<ValidationDiagnostic>();
        var active = new HashSet<string>(StringComparer.Ordinal);
        var visited = new HashSet<string>(StringComparer.Ordinal);
        // An entry with an identifier leaves that definition after its descendants, including forward references.
        var pending = new Stack<(ConfigurationValue Value, ValidationLocation Location, string? Leaving)>();
        // The stack visits the last entry first, so entries are pushed in reverse.
        foreach (var (id, _) in Ordered(Definitions).Reverse())
            pending.Push((new Reference(id), DefinitionLocation(id), null));
        if (rootDefinition is not null)
        {
            active.Add(rootDefinition);
            visited.Add(rootDefinition);
            pending.Push((Root, RootLocation, rootDefinition));
        }
        pending.Push((Root, RootLocation, null));

        while (pending.TryPop(out var entry))
        {
            var (value, location, leaving) = entry;
            if (leaving is not null)
            {
                active.Remove(leaving);
                continue;
            }
            if (value is not Reference link)
            {
                foreach (var child in Children(value, location).Reverse())
                    pending.Push((child.Value, child.Location, null));
                continue;
            }
            if (!Definitions.TryGetValue(link.Id, out var definition))
                findings.Add(new(ConfigurationCodes.MissingReference, location, $"Missing definition '{link.Id}'."));
            else if (active.Contains(link.Id))
                findings.Add(new(ConfigurationCodes.CyclicReference, location, $"Cyclic reference to '{link.Id}'."));
            else if (visited.Add(link.Id))
            {
                active.Add(link.Id);
                pending.Push((link, location, link.Id));
                pending.Push((definition, DefinitionLocation(link.Id), null));
            }
        }
        return ValidationReport.Of(findings);
    }

    /// <summary>Reports the first configuration below more than <see cref="ConfigurationLimits.Depth"/> levels, including unused definitions.</summary>
    /// <remarks>
    /// A definition is one level deeper than the one that holds it, inline or by reference, directly or in a list. The longest
    /// chain counts when several reach a shared definition. Following references requires that they have no cycle.
    /// </remarks>
    /// <param name="follow">Whether references add levels. Without them, each named definition counts on its own.</param>
    internal ValidationReport ValidateDepth(bool follow = true)
    {
        // The levels that each searched definition spans, so that it is searched again only on the way to a chain that is too long.
        var heights = new Dictionary<ConfigurationDefinition, int>(ReferenceEqualityComparer.Instance);
        var excessive = Ordered(Definitions).Select(pair => (Definition: pair.Value, Location: DefinitionLocation(pair.Key)))
            .Prepend((Definition: Root, Location: RootLocation))
            .Select(start => FindExcessive(start.Definition, start.Location, 1))
            .FirstOrDefault(location => location is not null);
        return new ValidationReport(excessive is null
            ? []
            : [new ValidationDiagnostic(ConfigurationCodes.ExcessiveDepth, excessive, DepthMessage)]);

        // Recurses at most one level beyond the limit.
        ValidationLocation? FindExcessive(ConfigurationDefinition definition, ValidationLocation location, int depth)
        {
            if (depth > ConfigurationLimits.Depth)
                return location;
            if (heights.TryGetValue(definition, out var height) && depth + height - 1 <= ConfigurationLimits.Depth)
                return null;
            height = 1;
            foreach (var (child, childLocation) in NestedDefinitions(definition, location, follow))
            {
                if (FindExcessive(child, childLocation, depth + 1) is ValidationLocation found)
                    return found;
                height = Math.Max(height, heights[child] + 1);
            }
            heights[definition] = height;
            return null;
        }
    }

    /// <summary>Reports a root that describes more than <see cref="ConfigurationLimits.Size"/> configurations.</summary>
    /// <remarks>
    /// Requires a permitted depth and, to follow references, that they have no cycle. Definitions that the root does not reach
    /// are not built and do not count.
    /// </remarks>
    /// <param name="follow">Whether references add what they refer to. Without them, only what the root holds inline counts.</param>
    internal ValidationReport ValidateSize(bool follow = true)
    {
        var sizes = new Dictionary<ConfigurationDefinition, int>(ReferenceEqualityComparer.Instance);
        return SizeOf(Root) <= ConfigurationLimits.Size
            ? ValidationReport.Valid
            : new ValidationReport([new ValidationDiagnostic(ConfigurationCodes.ExcessiveSize, RootLocation,
                $"describes more than {ConfigurationLimits.Size} configurations, counting a shared one at each of its places. Share fewer composed configurations.")]);

        // Stops counting just above the limit, so no sum overflows.
        int SizeOf(ConfigurationDefinition definition)
        {
            if (sizes.TryGetValue(definition, out var size))
                return size;
            size = 1;
            foreach (var (child, _) in NestedDefinitions(definition, RootLocation, follow))
                size = Math.Min(size + SizeOf(child), ConfigurationLimits.Size + 1);
            sizes.Add(definition, size);
            return size;
        }
    }

    // The definitions one level below the owner, directly or in lists and data.
    private IEnumerable<(ConfigurationDefinition Definition, ValidationLocation Location)> NestedDefinitions(
        ConfigurationDefinition owner, ValidationLocation location, bool follow)
    {
        var pending = new Queue<(ConfigurationValue Value, ValidationLocation Location)>(Children(owner, location));
        while (pending.TryDequeue(out var entry))
        {
            switch (entry.Value)
            {
                case ConfigurationDefinition child:
                    yield return (child, entry.Location);
                    break;
                case Reference link:
                    if (follow && Definitions.TryGetValue(link.Id, out var target))
                        yield return (target, DefinitionLocation(link.Id));
                    break;
                default:
                    foreach (var nested in Children(entry.Value, entry.Location))
                        pending.Enqueue(nested);
                    break;
            }
        }
    }

    /// <summary>The values directly inside a value with their locations, by ordinal key or ascending index. References are not followed.</summary>
    private static IEnumerable<(ConfigurationValue Value, ValidationLocation Location)> Children(ConfigurationValue value, ValidationLocation location)
    {
        return value switch
        {
            ConfigurationDefinition definition => Ordered(definition.Parameters).Select(pair => (pair.Value, location.Then(pair.Key))),
            ConfigurationValue.Data data => Ordered(data.Fields).Select(pair => (pair.Value, location.AtKey(pair.Key))),
            Sequence sequence => sequence.Items.Select((item, i) => (item, location.At(i))),
            _ => []
        };
    }

    /// <summary>Where findings inside the root start.</summary>
    internal static ValidationLocation RootLocation { get; } = ValidationLocation.Empty.Then("root");

    /// <summary>Where findings inside a named definition start.</summary>
    internal static ValidationLocation DefinitionLocation(string id) => ValidationLocation.Empty.Then("definitions").AtKey(id);

    // A map enumerates in an order that differs between processes. The order of findings must not.
    private static IEnumerable<(string Key, T Value)> Ordered<T>(ValueMap<string, T> map)
    {
        return map.OrderBy(pair => pair.Key, StringComparer.Ordinal);
    }
}
