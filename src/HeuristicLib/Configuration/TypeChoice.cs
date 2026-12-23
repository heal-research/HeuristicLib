using System.Reflection;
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

    /// <summary>Describes a choice with the options of the host that satisfy its constraints for the owner's other arguments.</summary>
    /// <exception cref="InvalidOperationException">
    /// No option fits, two fitting options have the same name, or the constraints cannot close a fitting option.
    /// </exception>
    internal static TypeChoice For(string id, string name, Type parameter, IReadOnlyList<Type> arguments, IReadOnlyDictionary<Type, string> options)
    {
        var fitting = new SortedDictionary<string, Type>(StringComparer.Ordinal);
        var known = Placeholders(parameter);
        foreach (var (type, option) in options.OrderBy(pair => pair.Key.FullName, StringComparer.Ordinal))
        {
            if (GenericBinding.OptionMatches(type, parameter, arguments).Count == 0)
                continue;
            if (!fitting.TryAdd(option, type))
                throw new InvalidOperationException(
                    $"{name}: options {ExecutionSignature.Name(fitting[option])} and {ExecutionSignature.Name(type)} of '{id}' are both called '{option}'.");
            // Once the owner's other arguments are known, the constraints must determine every argument of the option.
            var (_, error) = Determine(type, parameter, known);
            if (error is not null)
                throw new InvalidOperationException($"{name}: option {ExecutionSignature.Name(type)} of '{id}' {error}.");
        }
        if (fitting.Count == 0)
            throw new InvalidOperationException($"{name}: no option of this catalog fits {parameter.Name} of '{id}'.");
        return new TypeChoice(name, parameter, ValueMap.Create([.. fitting.Select(pair => (pair.Key, pair.Value))]));
    }

    // Distinct closed stand-ins for the owner's other arguments. Unification only compares them, so their kind does not matter.
    private static Type[] Placeholders(Type parameter)
    {
        var arguments = parameter.DeclaringType!.GetGenericArguments();
        for (var i = 0; i < arguments.Length; i++)
        {
            if (arguments[i] != parameter)
                arguments[i] = i == 0 ? typeof(Placeholder).MakeArrayType() : typeof(Placeholder).MakeArrayType(i + 1);
        }
        return arguments;
    }

    private sealed class Placeholder;

    /// <summary>Whether the owner's other arguments that the constraints read are known, so an option can be closed.</summary>
    internal bool IsReady(IReadOnlyList<Type> arguments)
    {
        return Parameter.GetGenericParameterConstraints().SelectMany(GenericBinding.MentionedParameters)
            .All(parameter => parameter == Parameter || !arguments[parameter.GenericParameterPosition].ContainsGenericParameters);
    }

    /// <summary>Closes an option for the owner's arguments, or explains why it cannot be closed.</summary>
    /// <returns>Neither a type nor an error when the option does not satisfy the constraints for these arguments.</returns>
    internal static (Type? Type, string? Error) Close(Type option, Type parameter, IReadOnlyList<Type> arguments)
    {
        var (determined, error) = Determine(option, parameter, arguments);
        if (determined is null)
            return (null, error);
        var (type, _) = GenericBinding.Close(option, determined);
        return type is null
            ? (null, $"rejects {string.Join(", ", determined.Select(ExecutionSignature.Name))}")
            : (type, null);
    }

    /// <summary>The option's arguments that the constraints determine for the owner's arguments, without checking the option's own constraints.</summary>
    /// <returns>Neither arguments nor an error when the option does not satisfy the constraints for these arguments.</returns>
    private static (Type[]? Arguments, string? Error) Determine(Type option, Type parameter, IReadOnlyList<Type> arguments)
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
}
