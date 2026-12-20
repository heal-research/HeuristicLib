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
            if (type.IsAbstract || !typeof(IConfigurationNode).IsAssignableFrom(type))
                throw new InvalidOperationException($"'{id}' must identify a concrete configuration, found {type}.");
            if (!types.TryAdd(id, type))
                throw new InvalidOperationException($"'{id}' identifies both {types[id]} and {type}.");
            identifiers.Add(type, id);
        }
        Types = types.AsReadOnly();
    }

    /// <summary>Collects public types that declare their own <see cref="ConfigurationAttribute"/> in the selected assemblies.</summary>
    /// <remarks>Only select trusted assemblies. Construction invokes the exposed types' code.</remarks>
    /// <exception cref="InvalidOperationException">An identifier is ambiguous or identifies an invalid configuration type.</exception>
    public static ConfigurationCatalog Discover(params Assembly[] assemblies) =>
        new(from assembly in assemblies.Distinct()
            from type in assembly.GetExportedTypes()
            let declaration = type.GetCustomAttribute<ConfigurationAttribute>(inherit: false)
            where declaration != null
            select (declaration.Id, type), new ConfigurationSettings());

    /// <summary>Returns a catalog with a converter for an additional setting type. Built-in conversions are fixed.</summary>
    public ConfigurationCatalog WithConverter<T>(IConfigurationValueConverter<T> converter) =>
        new(Types.Select(pair => (pair.Key, pair.Value)), settings.With(converter));

    /// <summary>Restricts discovery, construction and export to a subset of this catalog.</summary>
    public ConfigurationCatalog Where(Func<string, Type, bool> include) =>
        new(Types.Where(pair => include(pair.Key, pair.Value)).Select(pair => (pair.Key, pair.Value)), settings);

    /// <summary>Describes a selected configuration without constructing it. Bind a slot to refine generic inputs.</summary>
    public ConfigurationDescription Describe(string id) =>
        Types.TryGetValue(id, out var type)
            ? new ConfigurationDescription(id, type, settings)
            : throw new InvalidOperationException($"Unknown configuration '{id}'.");

    /// <summary>Constructs the root and its children, preserving identity for references to the same definition.</summary>
    /// <typeparam name="T">Expected configuration or slot type used to infer generic arguments.</typeparam>
    /// <remarks>Execution compatibility must still be checked in the context of the problem and run.</remarks>
    public T Build<T>(ConfigurationDocument document) where T : class, IConfigurationNode
    {
        document.ValidateReferences().ThrowIfInvalid();
        var root = (T)new ConfigurationReader(Types, document, settings).Read(document.Root, typeof(T), "root");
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

    private void RequireExposed(IConfigurationNode node, string path)
    {
        var type = node.GetType();
        if (!identifiers.ContainsKey(type.IsGenericType ? type.GetGenericTypeDefinition() : type))
            throw new InvalidOperationException($"{path}: {type} is not exposed by this catalog.");
    }

    /// <summary>Captures the effective settings of a configuration graph, including defaults and shared references.</summary>
    /// <exception cref="InvalidOperationException">A type is unavailable or a value cannot be represented in a document.</exception>
    public ConfigurationDocument Export(IConfigurationNode root) => new ConfigurationWriter(identifiers, settings).Write(root);
}
