using System.Reflection;
using System.Runtime.CompilerServices;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Inspection;

namespace HEAL.HeuristicLib.Configuration;

/// <summary>Construction metadata for a catalog entry. Binding a slot refines the description without creating an instance.</summary>
public sealed class ConfigurationDescription
{
    /// <summary>The stable identifier used in documents.</summary>
    public string Id { get; }

    /// <summary>The generic definition until all arguments are known, then the concrete configuration type.</summary>
    public Type ConfigurationType { get; }

    /// <summary>Inferred arguments in declaration order. An unresolved argument remains a generic parameter.</summary>
    /// <remarks>A partly inferred argument, such as one bound from a partially bound slot, still contains that slot's open parameters.</remarks>
    public ValueArray<Type> TypeArguments { get; }

    /// <summary>Whether all generic arguments have been resolved. Execution support still depends on the configured graph.</summary>
    public bool IsBound => !ConfigurationType.ContainsGenericParameters;

    /// <summary>Inputs keyed by their case-sensitive document names, including inherited inputs.</summary>
    public IReadOnlyDictionary<string, ParameterDescription> Parameters { get; }

    /// <summary>The constructor selected by matching its arguments to declared inputs.</summary>
    public ConstructorInfo Constructor { get; }

    private readonly ConfigurationSettings settings;

    /// <summary>Projects the current bindings and host's value conversions into portable metadata.</summary>
    public PortableConfigurationDescription ToPortable() =>
        new(Id, IsBound, [.. Parameters.Values.Select(parameter => parameter.ToPortable(settings))]);

    internal ConfigurationDescription(string id, Type type, ConfigurationSettings settings)
        : this(id, type, settings, [.. type.GetGenericArguments()])
    {
    }

    private ConfigurationDescription(string id, Type type, ConfigurationSettings settings, ValueArray<Type> arguments)
    {
        if (type.IsAbstract || !typeof(IConfigurationNode).IsAssignableFrom(type))
            throw new InvalidOperationException($"'{id}' must identify a concrete configuration, found {type}.");
        this.settings = settings;
        Id = id;
        ConfigurationType = type;
        TypeArguments = arguments;
        var declared = Declarations(type).ToArray();
        var matches = type.GetConstructors().Select(ctor => (Constructor: ctor,
            Slots: ctor.GetParameters().Select(arg => Match(arg, declared)).ToArray()))
            .Where(c => c.Slots.All(s => s != null) && c.Slots.Distinct().Count() == c.Slots.Length).ToArray();
        if (matches.Length != 1)
            throw new InvalidOperationException($"'{id}' needs one unambiguous constructor, found {matches.Length}.");

        var (constructor, slots) = matches[0];
        Constructor = constructor;
        var inputs = new Dictionary<string, ParameterDescription>(StringComparer.Ordinal);
        var nullability = new NullabilityInfoContext();
        var args = constructor.GetParameters();
        foreach (var declaration in declared)
        {
            var name = declaration.Name;
            var index = Array.IndexOf(slots, declaration);
            var argument = index < 0 ? null : args[index];
            var property = type.GetProperty(name);
            var required = argument is { HasDefaultValue: false } || property?.IsDefined(typeof(RequiredMemberAttribute)) == true;
            var inputType = Substitute(argument?.ParameterType ?? declaration.ValueType);
            var state = NullabilityState.Unknown;
            if (argument != null)
                state = nullability.Create(argument).ReadState;
            else if (property != null)
                state = nullability.Create(property).WriteState;
            var nullable = Nullable.GetUnderlyingType(inputType) != null || (!inputType.IsValueType && state == NullabilityState.Nullable);
            if (!inputs.TryAdd(name, new ParameterDescription(name, Substitute(declaration.ValueType), declaration.Parameter, argument, required, nullable, declaration.Descriptor)))
                throw new InvalidOperationException($"{name}: duplicate parameter on '{id}'.");
        }
        var missing = type.GetProperties().FirstOrDefault(p => p.IsDefined(typeof(RequiredMemberAttribute)) && !inputs.ContainsKey(p.Name));
        if (missing != null)
            throw new InvalidOperationException($"{missing.Name}: required member has no declared parameter.");

        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(CountedAlgorithm<,,>))
            inputs.Add("Observation", new ParameterDescription("Observation", typeof(string), null, null, true, false, null,
                ConfigurationSettings.ObservationNames));
        Parameters = inputs.AsReadOnly();
    }

    /// <summary>Refines the generic arguments using the expected slot, retaining previous bindings.</summary>
    public ConfigurationDescription Bind<TSlot>() where TSlot : class, IConfigurationNode => Bind(typeof(TSlot));

    /// <summary>Refines the generic arguments using a slot such as a child parameter's value type.</summary>
    /// <remarks>
    /// The parts that the slot leaves open leave the corresponding arguments open, so a later, more specific slot can refine them.
    /// A slot typed by a generic parameter binds through its constraints.
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    /// The configuration does not fit the slot, fits it in more than one way or violates a constraint.
    /// </exception>
    public ConfigurationDescription Bind(Type slot)
    {
        ArgumentNullException.ThrowIfNull(slot);
        var matches = GenericBinding.Matches(ConfigurationType, slot, TypeArguments);
        if (matches.Count == 0)
            throw new InvalidOperationException($"'{Id}' does not fit {ExecutionSignature.Name(slot)}.");
        var (arguments, ambiguous) = GenericBinding.Summarize(ConfigurationType, matches);
        if (ambiguous)
            throw new InvalidOperationException($"'{Id}' fits {ExecutionSignature.Name(slot)} in more than one way.");
        return BindArguments(slot, arguments);
    }

    internal ConfigurationDescription BindArguments(Type slot, Type[] inferred)
    {
        var type = ConfigurationType;
        if (TypeArguments.SequenceEqual(inferred))
            return this;
        if (!inferred.Any(t => t.ContainsGenericParameters))
            type = GenericBinding.Close(type, slot, inferred);
        return new ConfigurationDescription(Id, type, settings, [.. inferred]);
    }

    // Only close the member types that can be represented. The owner's constraints can depend on missing arguments.
    private Type Substitute(Type type)
    {
        if (!type.ContainsGenericParameters)
            return type;
        if (type.IsGenericParameter)
            return type.DeclaringType == ConfigurationType ? TypeArguments[type.GenericParameterPosition] : type;
        if (type.IsArray)
        {
            var element = Substitute(type.GetElementType()!);
            return type.IsSZArray ? element.MakeArrayType() : element.MakeArrayType(type.GetArrayRank());
        }
        if (!type.IsGenericType)
            return type;
        var arguments = type.GetGenericArguments().Select(Substitute).ToArray();
        try
        {
            return type.GetGenericTypeDefinition().MakeGenericType(arguments);
        }
        catch (ArgumentException) when (arguments.Any(t => t.ContainsGenericParameters))
        {
            return type;
        }
    }

    internal static bool IsDeclarationError(Exception error) =>
        error is InvalidOperationException or ArgumentException or AmbiguousMatchException or TargetInvocationException or TypeInitializationException;

    private sealed record Declaration(string Name, Type ValueType, IParameter? Parameter, Type Descriptor);

    private static IEnumerable<Declaration> Declarations(Type type)
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly;
        for (Type? current = type; current != null; current = current.BaseType)
        {
            var list = current.GetProperty("Parameters", flags);
            if (list == null)
                continue;
            if (!current.ContainsGenericParameters)
            {
                if (list.GetValue(null) is IReadOnlyList<IParameter> parameters)
                    foreach (var p in parameters)
                    {
                        if (p == null)
                            throw new InvalidOperationException($"A parameter declaration on {current} is null.");
                        yield return new Declaration(p.Name, p.ValueType, p, p.GetType());
                    }
                continue;
            }

            // Open generic static initializers cannot run. Read the conventional typed declarations by signature.
            foreach (var member in current.GetMembers(flags))
            {
                var descriptor = member switch
                {
                    PropertyInfo property => property.PropertyType,
                    FieldInfo field => field.FieldType,
                    _ => null
                };
                if (descriptor == null || !member.Name.EndsWith("Parameter", StringComparison.Ordinal) || !descriptor.IsGenericType ||
                    !descriptor.GetInterfaces().Contains(typeof(IParameter)))
                    continue;
                var valueType = descriptor.GetGenericTypeDefinition() == typeof(ReferenceListParameter<>)
                    ? typeof(IConfigurationNode) : descriptor.GetGenericArguments()[^1];
                yield return new Declaration(member.Name[..^"Parameter".Length], valueType, null, descriptor);
            }
        }
    }

    private static Declaration? Match(ParameterInfo argument, Declaration[] declarations)
    {
        var type = argument.ParameterType;
        var compatible = declarations.Where(p => type.IsAssignableFrom(p.ValueType) ||
            (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IReadOnlyList<>) && type.GetGenericArguments()[0] == p.ValueType));
        var exact = compatible.SingleOrDefault(p => p.Name.Equals(argument.Name, StringComparison.OrdinalIgnoreCase));
        if (exact != null || argument.Name?.StartsWith("child", StringComparison.Ordinal) != true)
            return exact;
        return compatible.SingleOrDefault(p => p.Name is "ChildOperator" or "ChildOperators");
    }
}
