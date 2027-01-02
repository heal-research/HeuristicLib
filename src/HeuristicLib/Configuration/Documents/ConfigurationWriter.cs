using HEAL.HeuristicLib.Execution;
using Value = HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Configuration;

/// <summary>Export the effective graph, including inherited defaults, by configuration identity.</summary>
/// <remarks>Use one writer per export or check. Locations are relative to the root, as when validating a graph. Export
/// messages prefix them with <c>root</c>.</remarks>
internal sealed class ConfigurationWriter(IReadOnlyDictionary<string, Type> types, IReadOnlyDictionary<Type, string> identifiers, ConfigurationSettings conversions,
    IReadOnlyDictionary<string, IConfigurationNode>? named = null)
{
    // The identifier of each node that becomes a definition of its own, because the caller names it or because it has several places.
    private readonly Dictionary<IConfigurationNode, string?> names = Names(named);
    // The number of levels that a counted node spans, or zero while its children are being counted.
    private readonly Dictionary<IConfigurationNode, int> heights = new(ReferenceEqualityComparer.Instance);
    // The declared parameters of each counted node, or null for a declaration that throws.
    private readonly Dictionary<IConfigurationNode, IParameter[]?> parameters = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<Type, (ConfigurationDescription? Description, string? Error)> descriptions = [];
    private readonly Dictionary<string, ConfigurationDefinition> definitions = new(StringComparer.Ordinal);
    // What each definition was written from. Equal definitions can come from nodes of different types.
    private readonly Dictionary<ConfigurationDefinition, (Type Type, ValidationLocation Location)> sources = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<IConfigurationNode> active = new(ReferenceEqualityComparer.Instance);
    // Only a check collects. Writing stops at the first problem.
    private List<ValidationDiagnostic>? diagnostics;
    private int nextId;
    private bool tooDeep;

    public ConfigurationDocument Write(IConfigurationNode root)
    {
        var document = Export(root);
        var absent = named?.Keys.Where(id => !definitions.ContainsKey(id)).Order(StringComparer.Ordinal).FirstOrDefault();
        if (absent is not null)
            throw new ArgumentException($"'{absent}' names a configuration that the document does not store below its root.", nameof(named));
        CheckSize(document);
        CheckTypes(document, root.GetType());
        return document;
    }

    /// <summary>Runs the same export, but reports every independent problem instead of stopping at the first.</summary>
    /// <remarks>Types are checked once everything can be written, because a placeholder supplies no type arguments.</remarks>
    public ValidationReport Check(IConfigurationNode root)
    {
        diagnostics = [];
        var document = Export(root);
        // A graph with a cycle or too many levels has no size to check.
        if (diagnostics.Count == 0)
            CheckSize(document);
        if (diagnostics.Count == 0)
            CheckTypes(document, root.GetType());
        return ValidationReport.Of(diagnostics);
    }

    private void CheckSize(ConfigurationDocument document)
    {
        foreach (var finding in document.ValidateSize().Diagnostics)
            Report(ValidationLocation.Empty, finding.Code, finding.Message);
    }

    /// <summary>Writes nodes that fill the slots of one input, or returns null when a document could not restore them there.</summary>
    /// <remarks>The result has no place for named definitions, so the nodes must not share a configuration.</remarks>
    public IReadOnlyList<ConfigurationDefinition>? WriteStandalone(IReadOnlyList<IConfigurationNode> nodes, Type slot)
    {
        diagnostics = [];
        foreach (var node in nodes)
            CountUses(node, ValidationLocation.Empty, 1);
        if (tooDeep || names.Values.Any(name => name is not null))
            return null;
        var written = nodes.Select(node => Describe(node, ValidationLocation.Empty)).ToArray();
        if (diagnostics.Count == 0)
        {
            foreach (var definition in written)
                CheckTypes(new ConfigurationDocument(definition), slot);
        }
        return diagnostics.Count == 0 ? written : null;
    }

    private ConfigurationDocument Export(IConfigurationNode root)
    {
        CountUses(root, ValidationLocation.Empty, 1);
        // Describing recurses as deep as counting would have, so a check stops here.
        var definition = tooDeep ? new ConfigurationDefinition(root.GetType().Name) : Describe(root, ValidationLocation.Empty);
        return new ConfigurationDocument(definition, [.. definitions.Select(pair => (pair.Key, pair.Value))]);
    }

    /// <summary>Reports each node whose type construction would not infer again from the document.</summary>
    /// <remarks>
    /// Except for semantic choices, a document stores no type arguments. The exact root type determines the most of them that
    /// a host can request.
    /// </remarks>
    private void CheckTypes(ConfigurationDocument document, Type rootType)
    {
        var binder = new ConfigurationBinder(types, document, conversions);
        binder.ResolveReferences(rootType);
        var visited = new HashSet<string>(StringComparer.Ordinal);
        CheckType(document.Root, rootType);

        void CheckType(Value value, Type slot)
        {
            IReadOnlyList<Type> alternatives = [];
            if (value is Value.Reference link)
            {
                if (!visited.Add(link.Id))
                    return;
                value = document.Definitions[link.Id];
                slot = binder.ReferencedType(link.Id) ?? typeof(IConfigurationNode);
                alternatives = binder.ConflictingTypes(link.Id);
            }
            if (value is not ConfigurationDefinition definition)
                return;

            var binding = binder.Bind(definition, slot);
            var (type, location) = sources[definition];
            // Conflicting uses prevent construction even where the children alone determine the right type.
            if (alternatives.Count == 0 && binding.Type == type)
            {
                foreach (var (parameter, child) in ConfigurationBinder.Children(definition, binding.Description!))
                    CheckType(child, parameter.ValueType);
                return;
            }
            // The children take their arguments from this node, so their findings would only repeat this one.
            var name = ExecutionSignature.Name(type);
            var message = binding.Type switch
            {
                _ when alternatives.Count > 0 =>
                    $"a document cannot restore {name}. Its uses require different types: {string.Join(", ", alternatives.Select(ExecutionSignature.Name))}.",
                null => $"a document cannot restore {name}. {(binding.Error ?? binding.Unresolved)!.Message}",
                var restored => $"a document would restore {name} as {ExecutionSignature.Name(restored)}."
            };
            Report(location, ConfigurationCodes.UnrestorableType, message);
        }
    }

    /// <returns>The number of levels that the node spans.</returns>
    private int CountUses(IConfigurationNode node, ValidationLocation location, int depth)
    {
        // A shared node is counted once, but a longer chain can reach it later.
        var known = heights.TryGetValue(node, out var height);
        if (!tooDeep && depth + (known ? height : 1) - 1 > ConfigurationLimits.Depth)
        {
            tooDeep = true;
            Report(location, ConfigurationCodes.ExcessiveDepth, ConfigurationDocument.DepthMessage);
        }
        if (known)
        {
            names[node] ??= NextId();
            return height;
        }
        if (tooDeep)
            return 0;

        names.TryAdd(node, null);
        heights.Add(node, 0);
        parameters.Add(node, ReadParameters(node, location));
        var below = 0;
        // Include reference lists such as Sharing.Shared even though execution does not traverse them.
        foreach (var parameter in parameters[node] ?? [])
        {
            var parameterLocation = location.Then(parameter.Name);
            switch (parameter.GetValue(node))
            {
                case CancellationToken or Delegate:
                    Report(parameterLocation, ConfigurationCodes.RuntimeOnly, ConfigurationSettings.RuntimeOnly);
                    break;
                case var _ when ParameterDescription.IsSetting(parameter):
                    break;
                case IConfigurationNode child:
                    below = Math.Max(below, CountUses(child, parameterLocation, depth + 1));
                    break;
                case IReadOnlyList<IConfigurationNode> list:
                    for (var i = 0; i < list.Count; i++)
                        below = Math.Max(below, CountUses(list[i], parameterLocation.At(i), depth + 1));
                    break;
            }
        }
        return heights[node] = below + 1;
    }

    private string NextId()
    {
        string id;
        do
            id = $"node{++nextId}";
        while (named?.ContainsKey(id) == true);
        return id;
    }

    private static Dictionary<IConfigurationNode, string?> Names(IReadOnlyDictionary<string, IConfigurationNode>? named)
    {
        var names = new Dictionary<IConfigurationNode, string?>(ReferenceEqualityComparer.Instance);
        foreach (var (id, node) in named ?? ImmutableDictionary<string, IConfigurationNode>.Empty)
        {
            if (string.IsNullOrWhiteSpace(id))
                throw new ArgumentException("The name of a configuration is blank.", nameof(named));
            if (!names.TryAdd(node, id))
                throw new ArgumentException($"'{id}' and '{names[node]}' name the same configuration.", nameof(named));
        }
        return names;
    }

    // Reports a declaration that throws and returns null for it. A list declared before its descriptors holds nulls, which the
    // declaration check reports.
    private IParameter[]? ReadParameters(IConfigurationNode node, ValidationLocation location)
    {
        try
        {
            IParameter[] declared = [.. node.GetParameters().Where(parameter => parameter is not null)];
            // A descriptor of a list that walks cannot enter throws when it is asked what it holds.
            foreach (var parameter in declared)
                ParameterDescription.Classify(parameter);
            return declared;
        }
        catch (Exception error) when (ConfigurationDescription.IsDeclarationError(error))
        {
            Report(location, ConfigurationCodes.InvalidDeclaration, ConfigurationDescription.Unwrap(error).Message, error);
            return null;
        }
    }

    // Each problem is reported once, at the first location that reaches it. A check continues with placeholders and discards the document.
    private ConfigurationDefinition Describe(IConfigurationNode node, ValidationLocation location)
    {
        var type = node.GetType();
        // Counting uses has reported a declaration that throws.
        if (parameters[node] is not IParameter[] declarations)
            return new ConfigurationDefinition(type.Name);
        var open = type.IsGenericType ? type.GetGenericTypeDefinition() : type;
        if (!active.Add(node))
        {
            Report(location, ConfigurationCodes.CyclicReference, "cyclic configuration dependency.");
            return new ConfigurationDefinition(type.Name);
        }
        if (!identifiers.TryGetValue(open, out var id))
            Report(location, ConfigurationCodes.UnknownConfiguration, $"{ExecutionSignature.Name(type)} is not exposed by this catalog.");
        // The catalog does not construct a type that it does not expose, so its declarations do not matter.
        var (description, error) = id is null ? default : DescribeType(id, open, type);

        ValueMap<string, Value> settings = default;
        foreach (var parameter in declarations)
        {
            var parameterLocation = location.Then(parameter.Name);
            var current = parameter.GetValue(node);
            var value = current switch
            {
                // Counting uses has reported it.
                CancellationToken or Delegate => Value.Null,
                var setting when ParameterDescription.IsSetting(parameter) =>
                    Encode(parameterLocation, () => conversions.Encode(setting, parameter.ValueType)),
                IConfigurationNode child => Child(child, parameterLocation),
                IReadOnlyList<IConfigurationNode> list => new Value.Sequence([.. list.Select((item, i) => Child(item, parameterLocation.At(i)))]),
                null => Value.Null,
                _ => Report(parameterLocation, ConfigurationCodes.InvalidValue, "expected a configuration.")
            };
            settings = settings.SetItem(parameter.Name, value);
            if (current is null && description?.Parameters.GetValueOrDefault(parameter.Name) is { IsNullable: false })
                Report(parameterLocation, ConfigurationCodes.InvalidValue, "null is not permitted.");
            if (description?.Parameters.ContainsKey(parameter.Name) == false && current is not (CancellationToken or Delegate))
            {
                Report(parameterLocation, ConfigurationCodes.InvalidDeclaration,
                    "no static Parameters list declares this parameter, so a document cannot restore it.");
            }
        }
        // A semantic choice has no instance parameter.
        var omitted = (description?.Parameters.Values ?? [])
            .Where(declared => declared.Parameter is not null && !settings.ContainsKey(declared.Name));
        foreach (var declared in omitted)
        {
            Report(location.Then(declared.Name), ConfigurationCodes.InvalidDeclaration,
                "GetParameters() omits this declared parameter, so its value cannot be saved.");
        }

        var before = diagnostics?.Count;
        // A chosen type argument is stored by the name of its option.
        foreach (var (name, parameter) in TypeChoice.Declared(type))
            settings = settings.SetItem(name, Encode(location.Then(name),
                () => conversions.OptionName(type.GetGenericArguments()[parameter.GenericParameterPosition])));
        // A type argument that is not an option also prevents the description, so its own finding suffices.
        if (error is not null && diagnostics?.Count == before)
            Report(location, ConfigurationCodes.InvalidDeclaration, error);
        active.Remove(node);
        var definition = new ConfigurationDefinition(id ?? type.Name, settings);
        sources.Add(definition, (type, location));
        return definition;
    }

    /// <summary>Describes the type as construction does, first open and then bound, or states why it cannot be constructed.</summary>
    private (ConfigurationDescription? Description, string? Error) DescribeType(string id, Type open, Type type)
    {
        if (descriptions.TryGetValue(type, out var entry))
            return entry;
        entry = ConfigurationDescription.Attempt(
            () => new ConfigurationDescription(id, open, conversions, types).WithArguments(type, type.GetGenericArguments()));
        descriptions.Add(type, entry);
        return entry;
    }

    private Value Child(IConfigurationNode child, ValidationLocation location)
    {
        var id = names[child];
        if (id is null)
            return Describe(child, location);
        // Inside a cycle a check stores a placeholder first. The outer description replaces it.
        if (!definitions.ContainsKey(id))
            definitions[id] = Describe(child, location);
        return new Value.Reference(id);
    }

    private Value Encode(ValidationLocation location, Func<Value> encode)
    {
        try
        {
            return encode();
        }
        catch (Exception error) when (ConfigurationSettings.IsConversionError(error))
        {
            return Report(location, ConfigurationCodes.UnrepresentableValue, error.Message, error);
        }
    }

    /// <summary>Throws while writing. A check records the problem and continues with a null placeholder.</summary>
    private Value Report(ValidationLocation location, string code, string message, Exception? error = null)
    {
        if (diagnostics is null)
            throw new InvalidOperationException($"{ConfigurationDocument.RootLocation.Then(location)}: {message}", error);
        diagnostics.Add(new ValidationDiagnostic(code, location, message));
        return Value.Null;
    }
}
