using System.Reflection;
using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib.Prototypes.Documents;

/// <summary>One host's selection. Only discovery reads attributes. Construction and export use the resulting pairs.</summary>
internal sealed class ConfigurationCatalog
{
    private readonly Dictionary<Type, string> identifiers = [];

    public IReadOnlyDictionary<string, Type> Types { get; }

    private ConfigurationCatalog(IEnumerable<(string Id, Type Type)> declarations)
    {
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

    public static ConfigurationCatalog Discover(params Assembly[] assemblies) =>
        new(from assembly in assemblies.Distinct()
            from type in assembly.GetExportedTypes()
            let declaration = type.GetCustomAttribute<ConfigurationAttribute>(inherit: false)
            where declaration != null
            select (declaration.Id, type));

    public ConfigurationCatalog Where(Func<string, Type, bool> include) =>
        new(Types.Where(pair => include(pair.Key, pair.Value)).Select(pair => (pair.Key, pair.Value)));

    public T Build<T>(ConfigurationDocument document) where T : class, IConfigurationNode =>
        Build<T>(document, new ConfigurationReader(Types, document));

    public T BuildGenerated<T>(ConfigurationDocument document) where T : class, IConfigurationNode =>
        Build<T>(document, new ConfigurationReader(Types, document, GeneratedConfigurations.Construct));

    private T Build<T>(ConfigurationDocument document, ConfigurationReader reader) where T : class, IConfigurationNode
    {
        document.ValidateReferences().ThrowIfInvalid();
        var root = (T)reader.Read(document.Root, typeof(T), "root");
        // A constructor can supply a child that the document omitted, such as the GA's default selector.
        foreach (var (path, _, value) in root.GetParameterValues())
        {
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

    public ConfigurationDocument Export(IConfigurationNode root) => new ConfigurationWriter(identifiers).Write(root);
}
