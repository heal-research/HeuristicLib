using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib.Configuration;

/// <summary>Construction metadata for a catalog entry. Binding a slot refines the description.</summary>
/// <remarks>Only reading a default that no constructor argument declares creates an instance, as <see cref="ParameterDescription.HasKnownDefault"/> describes.</remarks>
[JsonConverter(typeof(ConfigurationDescriptionConverter))]
public sealed class ConfigurationDescription
{
    /// <summary>The stable identifier used in documents.</summary>
    public string Id { get; }

    /// <summary>What the configuration does, or null when its assembly declares no text.</summary>
    /// <inheritdoc cref="ParameterDescription.Description" path="/remarks"/>
    public string? Description => ConfigurationHelp.OfConfiguration(ConfigurationType);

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
    private readonly IReadOnlyDictionary<string, Type> types;

    /// <summary>Exports the current bindings as JSON without CLR types, for an editor or a client in another language.</summary>
    /// <remarks>
    /// The host's conversions encode the known defaults. The JSON omits an unknown default and one that a document of this
    /// catalog cannot hold, such as a child of a type that the catalog does not expose or a value that its conversion rejects.
    /// It writes a known null.
    /// </remarks>
    public string ToJson() => ConfigurationJson.Format(Write);

    internal void Write(Utf8JsonWriter writer) => ConfigurationDescriptionJson.Write(writer, this, settings, types);

    // The types are the catalog's entries, which decide the default children that the JSON can name.
    internal ConfigurationDescription(string id, Type type, ConfigurationSettings settings, IReadOnlyDictionary<string, Type> types)
        : this(id, type, settings, types, [.. type.GetGenericArguments()])
    {
    }

    private ConfigurationDescription(string id, Type type, ConfigurationSettings settings, IReadOnlyDictionary<string, Type> types, ValueArray<Type> arguments)
    {
        if (type.IsAbstract || !typeof(IConfigurationNode).IsAssignableFrom(type))
            throw new InvalidOperationException($"'{id}' must identify a concrete configuration, found {ExecutionSignature.Name(type)}.");
        this.settings = settings;
        this.types = types;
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
        var prototype = new Lazy<IConfigurationNode?>(ConstructPrototype);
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
            var inputType = GenericBinding.Substitute(argument?.ParameterType ?? declaration.ValueType, type, arguments);
            var valueType = GenericBinding.Substitute(declaration.ValueType, type, arguments);
            var state = NullabilityState.Unknown;
            if (argument is not null)
                state = nullability.Create(argument).WriteState;
            else if (property is not null)
                state = nullability.Create(property).WriteState;
            var nullable = Nullable.GetUnderlyingType(inputType) is not null || (!inputType.IsValueType && state == NullabilityState.Nullable);
            // An input without an argument is set through its descriptor, which decides what it accepts.
            if (argument is null && declaration.Parameter is not null)
                nullable = declaration.Parameter.IsNullable;
            if (!inputs.TryAdd(name, new ParameterDescription(type, name, valueType, declaration.Parameter, argument, required, nullable, declaration.Participation, declaration.IsList, settings, prototype)))
                throw new InvalidOperationException($"{name}: duplicate parameter on '{id}'.");
        }
        // Construction sets only declared inputs, and only a property makes one required, so these members could build unset.
        var missing = type.GetProperties().FirstOrDefault(p => p.IsDefined(typeof(RequiredMemberAttribute)) && !inputs.ContainsKey(p.Name));
        if (missing is not null)
            throw new InvalidOperationException($"{missing.Name}: required member has no declared parameter.");
        var field = type.GetFields().FirstOrDefault(f => f.IsDefined(typeof(RequiredMemberAttribute)));
        if (field is not null)
            throw new InvalidOperationException($"{field.Name}: required field is unsupported; declare a required property.");

        // A semantic choice selects a type argument. It has no instance parameter, and no setting may determine that argument.
        // A child slot may mention it, because a child that disagrees with the choice does not fit its slot.
        var choices = ImmutableArray.CreateBuilder<TypeChoice>();
        foreach (var (name, parameter) in TypeChoice.Declared(type))
        {
            if (inputs.ContainsKey(name))
                throw new InvalidOperationException($"{name}: duplicate parameter on '{id}'.");
            var other = type.ContainsGenericParameters ? declared.FirstOrDefault(input => inputs[input.Name].Participation == ParameterParticipation.Setting
                && GenericBinding.MentionedParameters(input.ValueType).Contains(parameter)) : null;
            if (other is not null)
                throw new InvalidOperationException($"{name}: '{id}' also determines {parameter.Name} through '{other.Name}'.");
            var argument = TypeArguments[parameter.GenericParameterPosition];
            if (!argument.IsGenericParameter)
                settings.RequireOption(argument, name);
            var choice = TypeChoice.For(id, name, parameter, TypeArguments, settings.Options);
            inputs.Add(name, new ParameterDescription(type, name, typeof(string), null, null, true, false, ParameterParticipation.Setting, false, settings, prototype,
                [.. choice.Options.Select(option => option.Key).Order(StringComparer.Ordinal)]));
            choices.Add(choice);
        }
        TypeChoices = choices.ToImmutable();
        Parameters = inputs.AsReadOnly();
    }

    // Creates an instance to read the defaults of property initializers and constructors from. Null when the type is still open
    // or its constructor rejects a placeholder.
    private IConfigurationNode? ConstructPrototype()
    {
        if (!IsBound)
            return null;
        var arguments = Constructor.GetParameters().Select(argument => argument.HasDefaultValue ? Type.Missing : Placeholder(argument.ParameterType));
        try
        {
            return (IConfigurationNode)Constructor.Invoke(BindingFlags.DoNotWrapExceptions, null, [.. arguments], null);
        }
        catch (Exception error) when (ConfigurationReader.IsRejection(Unwrap(error)))
        {
            return null;
        }
    }

    private static object? Placeholder(Type type)
    {
        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IReadOnlyList<>))
            return Array.CreateInstance(type.GetGenericArguments()[0], 0);
        return type.IsValueType ? Activator.CreateInstance(type) : null;
    }

    /// <summary>The generic arguments that documents select by name, with the options that can still satisfy them.</summary>
    internal ImmutableArray<TypeChoice> TypeChoices { get; }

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
        var (type, rejection) = GenericBinding.Close(ConfigurationType, arguments);
        if (type is null)
            throw new InvalidOperationException($"Generic constraints on {ConfigurationType} reject {string.Join<Type>(", ", arguments)}.", rejection);
        return WithArguments(type, arguments);
    }

    /// <summary>Describes this entry for refined arguments and the type that <see cref="GenericBinding.Close"/> returns for them.</summary>
    internal ConfigurationDescription WithArguments(Type type, Type[] arguments)
    {
        return TypeArguments.SequenceEqual(arguments) ? this : new ConfigurationDescription(Id, type, settings, types, [.. arguments]);
    }

    /// <summary>Whether a failure to describe this entry for refined arguments is due to the arguments, not to its declaration.</summary>
    /// <remarks>
    /// This description read the same declaration, so an open type can only fail for its arguments. A closed type also reads
    /// its static list, so its arguments are at fault only when the host does not offer one of them as an option.
    /// </remarks>
    internal bool RejectsArguments(Type type)
    {
        return type.ContainsGenericParameters || TypeChoice.Declared(type)
            .Any(choice => !settings.IsOption(type.GetGenericArguments()[choice.Parameter.GenericParameterPosition]));
    }

    /// <summary>Describes an entry, or states in the words of its author why its declaration cannot be described.</summary>
    internal static (ConfigurationDescription? Description, string? Error) Attempt(Func<ConfigurationDescription> describe)
    {
        try
        {
            return (describe(), null);
        }
        catch (Exception error) when (IsDeclarationError(error))
        {
            return (null, Unwrap(error).Message);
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

    private sealed record Declaration(string Name, Type ValueType, IParameter? Parameter, ParameterParticipation Participation, bool IsList);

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
                        yield return new Declaration(p.Name, p.ValueType, p, ParameterDescription.Classify(p), p.HoldsList || p.HoldsReferences);
                    }
                }
                continue;
            }

            // Open generic static initializers cannot run. Read the conventional typed declarations by signature, in the
            // order of their properties, as generated and handwritten descriptors of one type are in different files.
            var names = current.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly).Select(static p => p.Name + "Parameter").ToList();
            foreach (var member in current.GetMembers(flags).OrderBy(member => names.IndexOf(member.Name) is >= 0 and var index ? index : int.MaxValue))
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
                yield return OpenDeclaration(member.Name[..^"Parameter".Length], descriptor);
            }
        }
    }

    // Reads the signature alone. It does not show StopsWalk, which matters only for a value whose type says that it holds configurations.
    private static Declaration OpenDeclaration(string name, Type descriptor)
    {
        if (descriptor.GetGenericTypeDefinition() == typeof(ReferenceParameter<>))
            return new Declaration(name, typeof(IConfigurationNode), null, ParameterParticipation.Reference, IsList: true);
        var valueType = descriptor.GetGenericArguments()[^1];
        if (valueType.IsGenericType && valueType.GetGenericTypeDefinition() == typeof(ValueArray<>))
        {
            var element = valueType.GetGenericArguments()[0];
            // A list of structs is never a list of children.
            if (!element.IsValueType && ParameterDescription.IsConfiguration(element))
                return new Declaration(name, element, null, ParameterParticipation.Child, IsList: true);
        }
        var participation = ParameterDescription.IsConfiguration(valueType) ? ParameterParticipation.Child : ParameterParticipation.Setting;
        return new Declaration(name, valueType, null, participation, IsList: false);
    }

    // An argument initializes the parameter its [ConfigurationArgument] names, otherwise the one of its own name, ignoring case.
    // An explicit mapping that cannot apply is a declaration error, whichever constructor would otherwise be selected.
    private static Declaration? Match(ParameterInfo argument, Declaration[] declarations)
    {
        var type = argument.ParameterType;
        bool Accepts(Declaration declaration)
        {
            return declaration.IsList
                ? type == typeof(IReadOnlyList<>).MakeGenericType(declaration.ValueType)
                : type.IsAssignableFrom(declaration.ValueType);
        }

        var mapping = argument.GetCustomAttribute<ConfigurationArgumentAttribute>();
        if (mapping is null)
        {
            var candidates = declarations.Where(Accepts).Where(p => p.Name.Equals(argument.Name, StringComparison.OrdinalIgnoreCase)).ToArray();
            return candidates.Length <= 1 ? candidates.SingleOrDefault() : throw new InvalidOperationException(
                $"{argument.Name}: matches {string.Join(" and ", candidates.Select(p => $"'{p.Name}'"))}. Select one with [ConfigurationArgument].");
        }

        var named = declarations.FirstOrDefault(p => p.Name.Equals(mapping.ParameterName, StringComparison.Ordinal)) ?? throw new InvalidOperationException(
            $"{argument.Name}: [ConfigurationArgument] names '{mapping.ParameterName}', which {ExecutionSignature.Name(argument.Member.DeclaringType!)} does not declare.");
        return Accepts(named) ? named : throw new InvalidOperationException(
            $"{argument.Name}: [ConfigurationArgument] names '{named.Name}' of type {ExecutionSignature.Name(named.ValueType)}, which {ExecutionSignature.Name(type)} cannot receive.");
    }
}
