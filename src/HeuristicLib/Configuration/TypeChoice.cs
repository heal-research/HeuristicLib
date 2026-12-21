using System.Reflection;
using HEAL.HeuristicLib.Configuration.Declarations;
using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib.Configuration;

/// <summary>A generic argument that a document selects by name from the host's options.</summary>
internal sealed class TypeChoice(string name, Type parameter, ValueMap<string, Type> options)
{
    /// <summary>The document key declared by <see cref="ConfigurationChoiceAttribute"/>.</summary>
    internal string Name { get; } = name;

    /// <summary>The owner's generic parameter.</summary>
    internal Type Parameter { get; } = parameter;

    /// <summary>The host's options that can still satisfy the parameter, by name.</summary>
    internal ValueMap<string, Type> Options { get; } = options;

    /// <summary>The choices a configuration declares on its generic parameters, in declaration order.</summary>
    internal static IEnumerable<(string Name, Type Parameter)> Declared(Type configuration)
    {
        if (!configuration.IsGenericType)
            yield break;
        foreach (var parameter in configuration.GetGenericTypeDefinition().GetGenericArguments())
        {
            var choice = parameter.GetCustomAttribute<ConfigurationChoiceAttribute>(inherit: false);
            if (choice is not null)
                yield return (choice.Name, parameter);
        }
    }

    /// <summary>Whether the owner's other arguments that the constraints read are known, so an option can be closed.</summary>
    internal bool IsReady(IReadOnlyList<Type> arguments)
    {
        return Parameter.GetGenericParameterConstraints().SelectMany(OwnerParameters)
            .All(parameter => parameter == Parameter || !arguments[parameter.GenericParameterPosition].ContainsGenericParameters);
    }

    /// <summary>Closes an option for the owner's arguments, or explains why it cannot be closed.</summary>
    /// <returns>Neither a type nor an error when the option does not satisfy the constraints for these arguments.</returns>
    internal static (Type? Type, string? Error) Close(Type option, Type parameter, IReadOnlyList<Type> arguments)
    {
        var (determined, error) = Determine(option, parameter, arguments);
        if (determined is null)
            return (null, error);
        if (!option.IsGenericTypeDefinition)
            return (option, null);
        try
        {
            return (option.MakeGenericType(determined), null);
        }
        catch (ArgumentException)
        {
            return (null, $"rejects {string.Join(", ", determined.Select(ExecutionSignature.Name))}");
        }
    }

    /// <summary>The option's arguments that the constraints determine for the owner's arguments, without checking the option's own constraints.</summary>
    /// <returns>Neither arguments nor an error when the option does not satisfy the constraints for these arguments.</returns>
    internal static (Type[]? Arguments, string? Error) Determine(Type option, Type parameter, IReadOnlyList<Type> arguments)
    {
        var matches = GenericBinding.OptionMatches(option, parameter, arguments);
        if (matches.Count == 0)
            return (null, null);
        if (matches.Count > 1)
            return (null, $"satisfies the constraints of {parameter.Name} in more than one way");
        var open = option.GetGenericArguments().Where((_, i) => matches[0][i].ContainsGenericParameters)
            .Select(argument => argument.Name).ToArray();
        return open.Length > 0
            ? (null, $"leaves {string.Join(", ", open)} undetermined by the constraints of {parameter.Name}")
            : (matches[0], null);
    }

    private IEnumerable<Type> OwnerParameters(Type type)
    {
        if (type.IsGenericParameter)
        {
            if (type.DeclaringMethod is null && type.DeclaringType == Parameter.DeclaringType)
                yield return type;
            yield break;
        }
        IEnumerable<Type> parts = type.HasElementType ? [type.GetElementType()!] : type.GetGenericArguments();
        foreach (var part in parts.SelectMany(OwnerParameters))
            yield return part;
    }
}
