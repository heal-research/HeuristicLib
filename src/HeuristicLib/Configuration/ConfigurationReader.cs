using System.Reflection;
using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Inspection;
using Value = HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Configuration;

/// <summary>One construction, with one instance per reachable named definition.</summary>
internal sealed class ConfigurationReader(IReadOnlyDictionary<string, Type> types, ConfigurationDocument document)
{
    private readonly Dictionary<string, IConfigurationNode> instances = new(StringComparer.Ordinal);

    internal IConfigurationNode Read(Value value, Type slot, string path)
    {
        if (value is Value.Reference link)
        {
            if (!instances.TryGetValue(link.Id, out var instance))
            {
                instance = Read(document.Definitions[link.Id], slot, path);
                instances.Add(link.Id, instance);
            }
            if (!slot.IsInstanceOfType(instance))
                throw new InvalidOperationException($"{path}: '{link.Id}' does not fit {slot}.");
            return instance;
        }
        if (value is not ConfigurationDefinition definition)
            throw new InvalidOperationException($"{path}: expected a configuration.");
        try
        {
            return Construct(definition, Close(definition, slot));
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or TargetInvocationException)
        {
            var detail = error is TargetInvocationException ? error.GetBaseException().Message : error.Message;
            throw new InvalidOperationException($"{path}.{detail}", error);
        }
    }

    private Type Close(ConfigurationDefinition definition, Type slot)
    {
        if (!types.TryGetValue(definition.Type, out var open))
            throw new InvalidOperationException($"Unknown configuration '{definition.Type}'.");
        var counts = open == typeof(CountedAlgorithm<,,>);
        if (!counts && open != typeof(SharingAlgorithm<,>) && open != typeof(CycleAlgorithm<,>))
            return GenericBinding.Bind(open, slot);

        var arguments = GenericBinding.Infer(open, slot);
        if (arguments[1].ContainsGenericParameters)
        {
            // A wrapper has the state of its child. A cycle requires the same state on all entries.
            // Once the first entry supplies that state, construction checks every entry against it.
            Value child;
            if (open == typeof(CycleAlgorithm<,>))
            {
                if (Required(definition, "Algorithms") is not Value.Sequence { Items.Count: > 0 } list)
                    throw new InvalidOperationException("Algorithms: need a child to infer the search state.");
                child = list.Items[0];
            }
            else
            {
                child = Required(definition, "ChildAlgorithm");
            }
            if (child is Value.Reference reference)
                child = document.Definitions[reference.Id];
            if (child is not ConfigurationDefinition inner || arguments[0].ContainsGenericParameters)
                throw new InvalidOperationException("ChildAlgorithm: expected a typed algorithm.");
            var innerType = Close(inner, typeof(IAlgorithm<>).MakeGenericType(arguments[0]));
            var contract = open.GetInterfaces().Single(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IAlgorithm<,>));
            arguments = GenericBinding.Infer(open, slot, (contract, innerType));
        }
        var state = (open.GetGenericArguments()[1], arguments[1]);
        if (!counts)
            return GenericBinding.Bind(open, slot, state);
        var observation = ConfigurationSettings.ObservationType(Required(definition, "Observation"), arguments[0], arguments[1], "Observation");
        return GenericBinding.Bind(open, slot, state, (open.GetGenericArguments()[2], observation));
    }

    private static Value Required(ConfigurationDefinition definition, string name) =>
        definition.Parameters.TryGetValue(name, out var supplied) ? supplied
            : throw new InvalidOperationException($"{name}: missing required setting.");

    private IConfigurationNode Construct(ConfigurationDefinition definition, Type type)
    {
        var description = new ConfigurationDescription(definition.Type, type);
        var supplied = definition.Parameters;
        foreach (var (name, _) in supplied)
            if (!description.Parameters.ContainsKey(name))
                throw new InvalidOperationException($"{name}: unknown setting on '{definition.Type}'.");

        var arguments = new object?[description.Constructor.GetParameters().Length];
        foreach (var parameter in description.Parameters.Values)
        {
            if (parameter.IsRequired)
                Required(definition, parameter.Name);
            if (parameter.ConstructorArgument is not { } argument)
                continue;
            arguments[argument.Position] = supplied.TryGetValue(parameter.Name, out var value)
                ? Decode(value, argument.ParameterType, parameter.Name, parameter.IsNullable)
                : parameter.DefaultValue;
        }

        var node = (IConfigurationNode)description.Constructor.Invoke(arguments);
        foreach (var parameter in description.Parameters.Values)
        {
            if (parameter.ConstructorArgument == null && parameter.Parameter != null && supplied.TryGetValue(parameter.Name, out var value))
                node = node.WithParameterValue(parameter.Name, Decode(value, parameter.ValueType, parameter.Name, parameter.IsNullable));
        }
        return node;
    }

    private object? Decode(Value value, Type type, string path, bool nullable)
    {
        if (value == Value.Null)
        {
            if (nullable)
                return null;
            throw new InvalidOperationException($"{path}: null is not permitted.");
        }
        if (typeof(IConfigurationNode).IsAssignableFrom(type))
            return Read(value, type, path);
        if (value is Value.Sequence list && type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IReadOnlyList<>))
        {
            var element = type.GetGenericArguments()[0];
            var array = Array.CreateInstance(element, list.Items.Count);
            for (var i = 0; i < array.Length; i++)
                array.SetValue(Read(list.Items[i], element, $"{path}[{i}]"), i);
            return array;
        }
        return ConfigurationSettings.Decode(value, type, path);
    }
}
