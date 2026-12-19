using System.Reflection;
using System.Runtime.CompilerServices;
using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Inspection;
using Value = HEAL.HeuristicLib.Prototypes.Documents.ConfigurationValue;

namespace HEAL.HeuristicLib.Prototypes.Documents;

/// <summary>One construction, with one instance per reachable named definition.</summary>
internal sealed class ConfigurationReader(IReadOnlyDictionary<string, Type> types, ConfigurationDocument document,
    Func<Type, ConfigurationInputs, IConfigurationNode?>? factory = null)
{
    private readonly Dictionary<string, IConfigurationNode> instances = new(StringComparer.Ordinal);
    private readonly NullabilityInfoContext nullability = new();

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
            var type = Close(definition, slot);
            return factory?.Invoke(type, new ConfigurationInputs(this, definition)) ?? Construct(definition, type);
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

    internal static Value Required(ConfigurationDefinition definition, string name) =>
        definition.Parameters.TryGetValue(name, out var supplied) ? supplied
            : throw new InvalidOperationException($"{name}: missing required setting.");

    private IConfigurationNode Construct(ConfigurationDefinition definition, Type type)
    {
        var parameters = Declared(type).ToArray();
        var supplied = definition.Parameters;
        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(CountedAlgorithm<,,>))
            supplied = supplied.Remove("Observation");
        foreach (var (name, _) in supplied)
            if (!parameters.Any(parameter => parameter.Name == name))
                throw new InvalidOperationException($"{name}: unknown setting on '{definition.Type}'.");

        foreach (var property in type.GetProperties().Where(p => p.IsDefined(typeof(RequiredMemberAttribute))))
            Required(definition, property.Name);

        var matches = type.GetConstructors().Select(ctor => (Constructor: ctor,
            Arguments: ctor.GetParameters().Select(arg => (Argument: arg, Parameter: FindParameter(arg, parameters))).ToArray()))
            .Where(c => c.Arguments.All(a => a.Parameter != null)).ToArray();
        if (matches.Length != 1)
            throw new InvalidOperationException($"'{definition.Type}' needs one unambiguous constructor, found {matches.Length}.");

        var (constructor, arguments) = matches[0];
        var values = new object?[arguments.Length];
        for (var i = 0; i < arguments.Length; i++)
        {
            var (argument, parameter) = arguments[i];
            var name = parameter!.Name;
            values[i] = !supplied.ContainsKey(name) && argument.HasDefaultValue
                ? argument.DefaultValue
                : Decode(Required(definition, name), argument.ParameterType, name, nullability.Create(argument).ReadState);
            supplied = supplied.Remove(name);
        }

        var node = (IConfigurationNode)constructor.Invoke(values);
        // Use the descriptor order, independent of JSON key order or the map's enumeration order.
        foreach (var parameter in parameters)
        {
            var name = parameter.Name;
            if (!supplied.TryGetValue(name, out var value))
                continue;
            var property = type.GetProperty(name);
            var nullable = property is null ? NullabilityState.Unknown : nullability.Create(property).WriteState;
            node = node.WithParameterValue(name, Decode(value, parameter.ValueType, name, nullable));
        }
        return node;
    }

    private static IEnumerable<IParameter> Declared(Type type)
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly;
        for (Type? current = type; current != null; current = current.BaseType)
            if (current.GetProperty("Parameters", flags)?.GetValue(null) is IReadOnlyList<IParameter> declared)
                foreach (var parameter in declared)
                    yield return parameter;
    }

    private static IParameter? FindParameter(ParameterInfo argument, IEnumerable<IParameter> parameters)
    {
        var compatible = parameters.Where(p => argument.ParameterType.IsAssignableFrom(p.ValueType)
            || IsListOf(argument.ParameterType, p.ValueType));
        var exact = compatible.SingleOrDefault(p => p.Name.Equals(argument.Name, StringComparison.OrdinalIgnoreCase));
        if (exact != null)
            return exact;
        // A role-specific constructor name such as childMutators can forward the inherited ChildOperators slot.
        if (argument.Name?.StartsWith("child", StringComparison.Ordinal) != true)
            return null;
        return compatible.SingleOrDefault(p => p.Name is "ChildOperator" or "ChildOperators");
    }

    private static bool IsListOf(Type type, Type element) => type.IsGenericType
        && type.GetGenericTypeDefinition() == typeof(IReadOnlyList<>) && type.GetGenericArguments()[0] == element;

    internal object? Decode(Value value, Type type, string path, NullabilityState nullable)
    {
        if (value == Value.Null)
        {
            if (Nullable.GetUnderlyingType(type) != null || (!type.IsValueType && nullable == NullabilityState.Nullable))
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
