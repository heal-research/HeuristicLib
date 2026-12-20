using System.Reflection;
using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib.Configuration;

/// <summary>One host's selection. Only discovery reads attributes. Construction and export use the resulting pairs.</summary>
public sealed class ConfigurationCatalog
{
    private readonly ConfigurationSettings settings;
    private readonly Dictionary<Type, string> identifiers = [];

    /// <summary>Case-sensitive identifiers mapped to the exposed types, including open generic definitions.</summary>
    public IReadOnlyDictionary<string, Type> Types { get; }

    private ConfigurationCatalog(IEnumerable<(string Id, Type Type)> declarations, ConfigurationSettings settings)
    {
        this.settings = settings;
        var types = new Dictionary<string, Type>(StringComparer.Ordinal);
        foreach (var (id, type) in declarations)
        {
            if (!types.TryAdd(id, type))
                throw new InvalidOperationException($"'{id}' identifies both {types[id]} and {type}.");
            identifiers.Add(type, id);
        }
        Types = types.AsReadOnly();
    }

    /// <summary>Collects public types that declare their own <see cref="ConfigurationAttribute"/> in the selected assemblies.</summary>
    /// <remarks>Only select trusted assemblies. Construction invokes the exposed types' code.</remarks>
    /// <exception cref="InvalidOperationException">An identifier is ambiguous.</exception>
    public static ConfigurationCatalog Discover(params Assembly[] assemblies)
    {
        ArgumentNullException.ThrowIfNull(assemblies);
        foreach (var assembly in assemblies)
            ArgumentNullException.ThrowIfNull(assembly);
        return new(from assembly in assemblies.Distinct()
                   from type in assembly.GetExportedTypes()
                   let declaration = type.GetCustomAttribute<ConfigurationAttribute>(inherit: false)
                   where declaration != null
                   select (declaration.Id, type), new ConfigurationSettings());
    }

    /// <summary>Returns a catalog with a converter for an additional setting type. Built-in conversions are fixed.</summary>
    public ConfigurationCatalog WithConverter<T>(IConfigurationValueConverter<T> converter) =>
        new(Types.Select(pair => (pair.Key, pair.Value)), settings.With(converter));

    /// <summary>Restricts discovery, construction and export to a subset of this catalog.</summary>
    public ConfigurationCatalog Where(Func<string, Type, bool> include)
    {
        ArgumentNullException.ThrowIfNull(include);
        return new(Types.Where(pair => include(pair.Key, pair.Value)).Select(pair => (pair.Key, pair.Value)), settings);
    }

    /// <summary>Checks the declarations retained by this host. Paths identify catalog entries.</summary>
    /// <remarks>Open declarations may need further checks after binding a concrete slot.</remarks>
    public ValidationReport Validate()
    {
        var diagnostics = new List<ValidationDiagnostic>();
        foreach (var id in Types.Keys.Order(StringComparer.Ordinal))
            TryDescribe(id, diagnostics);
        return new ValidationReport(diagnostics.ToValueArray());
    }

    private ConfigurationDescription? TryDescribe(string id, List<ValidationDiagnostic>? diagnostics = null)
    {
        try
        {
            return Describe(id);
        }
        catch (Exception exception) when (ConfigurationDescription.IsDeclarationError(exception))
        {
            diagnostics?.Add(new ValidationDiagnostic(id, exception.GetBaseException().Message));
            return null;
        }
    }

    /// <summary>Describes a selected configuration without constructing it. Bind a slot to refine generic inputs.</summary>
    public ConfigurationDescription Describe(string id) =>
        Types.TryGetValue(id, out var type)
            ? new ConfigurationDescription(id, type, settings)
            : throw new InvalidOperationException($"Unknown configuration '{id}'.");

    /// <summary>Checks every describable candidate for a child slot, including conditional and incompatible matches.</summary>
    /// <param name="slot">The child or child list to populate. A reference selects an existing node instead.</param>
    /// <param name="execution">The execution at this slot, after any parent mappings, if known.</param>
    public ValueArray<ConfigurationMatch> FindCompatible(ParameterDescription slot, ExecutionSignature? execution = null)
    {
        ArgumentNullException.ThrowIfNull(slot);
        if (slot.Participation != ParameterParticipation.Child)
            throw new ArgumentException($"'{slot.Name}' is not a child slot.", nameof(slot));
        var matches = new List<ConfigurationMatch>();
        foreach (var id in Types.Keys.Order(StringComparer.Ordinal))
            if (TryDescribe(id) is { } candidate)
                matches.Add(ConfigurationMatch.For(candidate, slot.ValueType, execution));
        return matches.ToValueArray();
    }

    /// <summary>Inspects a child slot in a draft. Only the owners along the path need to be present.</summary>
    /// <remarks>
    /// The matches describe what can replace the slot's current child, so that child does not constrain them. Siblings and
    /// other uses of a referenced definition still do. The optional execution describes the target slot. No constructor or
    /// instance mapping is invoked.
    /// </remarks>
    public ValueArray<ConfigurationMatch> FindCompatible<TRoot>(ConfigurationDocument document, string path, ExecutionSignature? execution = null)
        where TRoot : class, IConfigurationNode => FindCompatible(document, path, typeof(TRoot), execution);

    /// <summary>Inspects a draft slot for a root contract selected by the host at runtime.</summary>
    public ValueArray<ConfigurationMatch> FindCompatible(ConfigurationDocument document, string path, Type rootType, ExecutionSignature? execution = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        RequireRootType(rootType);
        var slot = new ConfigurationReader(Types, document.WithoutOccurrence(path), settings).ResolveSlot(rootType, path);
        return FindCompatible(slot, execution);
    }

    private static void RequireRootType(Type rootType)
    {
        ArgumentNullException.ThrowIfNull(rootType);
        if (rootType.ContainsGenericParameters || rootType.IsValueType || !typeof(IConfigurationNode).IsAssignableFrom(rootType))
            throw new ArgumentException("Expected a closed configuration class or interface.", nameof(rootType));
    }

    /// <summary>Checks a document against a root slot without invoking configuration constructors.</summary>
    /// <remarks>Uses the host's converters. Constructors, property defaults and execution validation can still fail separately.</remarks>
    public ValidationReport CheckBuild<T>(ConfigurationDocument document) where T : class, IConfigurationNode =>
        CheckBuild(document, typeof(T));

    /// <summary>Checks a document without constructing it for a root contract selected by the host at runtime.</summary>
    public ValidationReport CheckBuild(ConfigurationDocument document, Type rootType)
    {
        RequireRootType(rootType);
        var report = CheckDocument(document);
        return report.IsValid ? new ConfigurationReader(Types, document, settings).Check(rootType) : report;
    }

    private static ValidationReport CheckDocument(ConfigurationDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return document.Version == ConfigurationDocument.CurrentVersion
            ? document.ValidateReferences()
            : new ValidationReport([new ValidationDiagnostic("version", $"Unsupported configuration document version {document.Version}.")]);
    }

    /// <summary>Constructs the root and its children, preserving identity for references to the same definition.</summary>
    /// <typeparam name="T">Expected configuration or slot type used to infer generic arguments.</typeparam>
    /// <remarks>Execution compatibility must still be checked in the context of the problem and run.</remarks>
    public T Build<T>(ConfigurationDocument document) where T : class, IConfigurationNode =>
        (T)Build(document, typeof(T));

    /// <summary>Constructs a document for a root contract selected by the host at runtime.</summary>
    public IConfigurationNode Build(ConfigurationDocument document, Type rootType)
    {
        RequireRootType(rootType);
        CheckDocument(document).ThrowIfInvalid();
        var root = new ConfigurationReader(Types, document, settings).Build(rootType);
        // A constructor can supply a child that the document omitted, such as the GA's default selector.
        foreach (var (path, parameter, value) in root.GetParameterValues())
        {
            if (ParameterDescription.IsSetting(parameter))
                continue;
            if (value is IConfigurationNode node)
                RequireExposed(node, path);
            if (value is IReadOnlyList<IConfigurationNode> list)
                for (var i = 0; i < list.Count; i++)
                    RequireExposed(list[i], $"{path}[{i}]");
        }
        return root;
    }

    private void RequireExposed(IConfigurationNode? node, string path)
    {
        if (node == null)
            throw new InvalidOperationException($"{path}: expected a configuration.");
        var type = node.GetType();
        if (!identifiers.ContainsKey(type.IsGenericType ? type.GetGenericTypeDefinition() : type))
            throw new InvalidOperationException($"{path}: {type} is not exposed by this catalog.");
    }

    /// <summary>Checks whether the current graph can be exported by this catalog, independently of run validation.</summary>
    public ValidationReport CheckExport(IConfigurationNode root)
    {
        ArgumentNullException.ThrowIfNull(root);
        return new ConfigurationWriter(identifiers, settings).Check(root);
    }

    /// <summary>Captures the effective settings of a configuration graph, including defaults and shared references.</summary>
    /// <exception cref="InvalidOperationException">A type is unavailable or a value cannot be represented in a document.</exception>
    public ConfigurationDocument Export(IConfigurationNode root)
    {
        ArgumentNullException.ThrowIfNull(root);
        return new ConfigurationWriter(identifiers, settings).Write(root);
    }
}
