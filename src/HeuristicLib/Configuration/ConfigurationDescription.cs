using System.Reflection;
using System.Runtime.CompilerServices;
using HEAL.HeuristicLib.Execution;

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
    internal ConstructorInfo Constructor { get; }

    private readonly ConfigurationSettings settings;

    /// <summary>Exports the current bindings as JSON without CLR types, for an editor or a client in another language.</summary>
    /// <remarks>The host's conversions encode the known defaults. The JSON omits an unknown default and writes a known null.</remarks>
    /// <exception cref="InvalidOperationException">A known default cannot be encoded.</exception>
    public string ToJson() => ConfigurationDescriptionJson.Write(this, settings);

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
            .Where(c => c.Slots.All(s => s is not null) && c.Slots.Distinct().Count() == c.Slots.Length).ToArray();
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
            if (argument is not null)
                state = nullability.Create(argument).ReadState;
            else if (property is not null)
                state = nullability.Create(property).WriteState;
            var nullable = Nullable.GetUnderlyingType(inputType) is not null || (!inputType.IsValueType && state == NullabilityState.Nullable);
            if (!inputs.TryAdd(name, new ParameterDescription(name, Substitute(declaration.ValueType), declaration.Parameter, argument, required, nullable, declaration.Descriptor, settings)))
                throw new InvalidOperationException($"{name}: duplicate parameter on '{id}'.");
        }
        // Construction sets only declared inputs, and only a property makes one required, so these members could build unset.
        var missing = type.GetProperties().FirstOrDefault(p => p.IsDefined(typeof(RequiredMemberAttribute)) && !inputs.ContainsKey(p.Name));
        if (missing is not null)
            throw new InvalidOperationException($"{missing.Name}: required member has no declared parameter.");
        var field = type.GetFields().FirstOrDefault(f => f.IsDefined(typeof(RequiredMemberAttribute)));
        if (field is not null)
            throw new InvalidOperationException($"{field.Name}: required field is unsupported; declare a required property.");

        // A semantic choice selects a type argument. It has no instance parameter, and no other input may determine that argument.
        var choices = ImmutableArray.CreateBuilder<TypeChoice>();
        foreach (var (name, parameter) in TypeChoice.Declared(type))
        {
            if (inputs.ContainsKey(name))
                throw new InvalidOperationException($"{name}: duplicate parameter on '{id}'.");
            var other = type.ContainsGenericParameters ? declared.FirstOrDefault(input => Mentions(input.ValueType, parameter)) : null;
            if (other is not null)
                throw new InvalidOperationException($"{name}: '{id}' also determines {parameter.Name} through '{other.Name}'.");
            var choice = settings.Choice(id, name, parameter, TypeArguments);
            inputs.Add(name, new ParameterDescription(name, typeof(string), null, null, true, false, null, settings,
                [.. choice.Options.Select(option => option.Key).Order(StringComparer.Ordinal)]));
            choices.Add(choice);
        }
        TypeChoices = choices.ToImmutable();
        Parameters = inputs.AsReadOnly();
    }

    /// <summary>The generic arguments that documents select by name, with the options that can still satisfy them.</summary>
    internal ImmutableArray<TypeChoice> TypeChoices { get; }

    private static bool Mentions(Type type, Type parameter)
    {
        return type == parameter || (type.HasElementType && Mentions(type.GetElementType()!, parameter))
            || (type.IsGenericType && type.GetGenericArguments().Any(argument => Mentions(argument, parameter)));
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

    internal static bool IsDeclarationError(Exception error)
    {
        return error is InvalidOperationException or ArgumentException or AmbiguousMatchException or TargetInvocationException or TypeInitializationException;
    }

    /// <summary>Removes the wrappers that reflection and type initialization add around the exception that an author threw.</summary>
    /// <remarks>An exception that the author wrapped stays wrapped, because its message explains the inner one.</remarks>
    internal static Exception Unwrap(Exception error)
    {
        while (error is TargetInvocationException or TypeInitializationException && error.InnerException is not null)
            error = error.InnerException;
        return error;
    }

    private sealed record Declaration(string Name, Type ValueType, IParameter? Parameter, Type Descriptor);

    private static IEnumerable<Declaration> Declarations(Type type)
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly;
        for (Type? current = type; current is not null; current = current.BaseType)
        {
            var list = current.GetProperty("Parameters", flags);
            if (list is null)
                continue;
            if (!current.ContainsGenericParameters)
            {
                if (list.GetValue(null) is IReadOnlyList<IParameter> parameters)
                {
                    foreach (var p in parameters)
                    {
                        if (p is null)
                            throw new InvalidOperationException($"{ExecutionSignature.Name(current)}.Parameters contains a null entry. "
                                + "Declare the list after its descriptors, because static initializers run in textual order.");
                        yield return new Declaration(p.Name, p.ValueType, p, p.GetType());
                    }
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
                if (descriptor is null || !member.Name.EndsWith("Parameter", StringComparison.Ordinal) || !descriptor.IsGenericType
                    || !descriptor.GetInterfaces().Contains(typeof(IParameter)))
                    continue;
                var valueType = descriptor.GetGenericTypeDefinition() == typeof(ReferenceListParameter<>)
                    ? typeof(IConfigurationNode) : descriptor.GetGenericArguments()[^1];
                yield return new Declaration(member.Name[..^"Parameter".Length], valueType, null, descriptor);
            }
        }
    }

    // An argument initializes the parameter its [ConfigurationArgument] names, otherwise the one of its own name, ignoring case.
    // An explicit mapping that cannot apply is a declaration error, whichever constructor would otherwise be selected.
    private static Declaration? Match(ParameterInfo argument, Declaration[] declarations)
    {
        var type = argument.ParameterType;
        bool Accepts(Declaration declaration)
        {
            return type.IsAssignableFrom(declaration.ValueType)
                || (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IReadOnlyList<>) && type.GetGenericArguments()[0] == declaration.ValueType);
        }

        var mapping = argument.GetCustomAttribute<ConfigurationArgumentAttribute>();
        if (mapping is null)
            return declarations.Where(Accepts).SingleOrDefault(p => p.Name.Equals(argument.Name, StringComparison.OrdinalIgnoreCase));

        var named = declarations.FirstOrDefault(p => p.Name.Equals(mapping.ParameterName, StringComparison.Ordinal)) ?? throw new InvalidOperationException(
            $"{argument.Name}: [ConfigurationArgument] names '{mapping.ParameterName}', which {ExecutionSignature.Name(argument.Member.DeclaringType!)} does not declare.");
        return Accepts(named) ? named : throw new InvalidOperationException(
            $"{argument.Name}: [ConfigurationArgument] names '{named.Name}' of type {ExecutionSignature.Name(named.ValueType)}, which {ExecutionSignature.Name(type)} cannot receive.");
    }
}
