using System.Reflection;
using System.Runtime.CompilerServices;

namespace HEAL.HeuristicLib.Configuration;

/// <summary>Finds the help texts that assemblies declare with <see cref="ConfigurationHelpAttribute"/>.</summary>
/// <remarks>The assembly of a base can lie outside the catalog, so each text is read from the assembly of the type it describes.</remarks>
internal static class ConfigurationHelp
{
    private static readonly ConditionalWeakTable<Assembly, Dictionary<(Type, string?), string>> Texts = [];

    internal static string? OfConfiguration(Type type) => Find(type, null);

    // A parameter's text belongs to the type that declares it, which can be a base.
    internal static string? OfParameter(Type type, string name)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            var text = Find(current, name);
            if (text is not null)
                return text;
        }
        return null;
    }

    private static string? Find(Type type, string? name)
    {
        var definition = Definition(type);
        return Texts.GetValue(definition.Assembly, Read).GetValueOrDefault((definition, name));
    }

    private static Type Definition(Type type) => type.IsGenericType ? type.GetGenericTypeDefinition() : type;

    private static Dictionary<(Type, string?), string> Read(Assembly assembly)
    {
        var texts = new Dictionary<(Type, string?), string>();
        foreach (var help in assembly.GetCustomAttributes<ConfigurationHelpAttribute>())
            texts.TryAdd((Definition(help.Type), help.ParameterName), help.Text);
        return texts;
    }
}
