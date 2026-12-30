using System.Reflection;
using System.Runtime.CompilerServices;

namespace HEAL.HeuristicLib.Configuration;

/// <summary>A named input to a configuration, including settings that select a generic argument.</summary>
public sealed class ParameterDescription
{
    private readonly Type owner;
    private readonly Lazy<IConfigurationNode?> prototype;

    internal ParameterDescription(Type owner, string name, Type valueType, IParameter? parameter, ParameterInfo? argument,
        bool required, bool nullable, Type? descriptor, ConfigurationSettings settings, Lazy<IConfigurationNode?> prototype, ValueArray<string> choices = default)
    {
        this.owner = owner;
        this.prototype = prototype;
        Name = name;
        ValueType = valueType;
        Parameter = parameter;
        ConstructorArgument = argument;
        IsRequired = required;
        IsNullable = nullable;
        Choices = choices;
        var kind = descriptor?.IsGenericType == true ? descriptor.GetGenericTypeDefinition() : descriptor;
        IsList = descriptor is not null && IsListDescriptor(descriptor);
        Participation = Classify(kind, valueType);

        ParameterShape shape;
        if (Participation != ParameterParticipation.Setting)
            shape = new ParameterShape.Configuration();
        else if (Choices.Count != 0)
            shape = new ParameterShape.Enumeration(Choices);
        else
            shape = settings.Shape(ValueType);
        Shape = IsList ? new ParameterShape.Sequence(shape) : shape;
    }

    /// <summary>The case-sensitive document key.</summary>
    public string Name { get; }

    /// <summary>What the input means, or null when its assembly declares no text.</summary>
    /// <remarks>
    /// Plain text with code in backticks. It names another input of the same configuration by its document key.
    /// <see cref="ConfigurationHelpAttribute"/> declares it.
    /// </remarks>
    public string? Description => ConfigurationHelp.OfParameter(owner, Name);

    /// <summary>The declared value type, or the element type for a list of configuration slots.</summary>
    public Type ValueType { get; }

    /// <summary>The structure of the values a document can supply, as the host's conversions encode them.</summary>
    /// <remarks>A list is a sequence of its element's shape. A setting type that the host cannot convert has an unknown shape.</remarks>
    public ParameterShape Shape { get; }

    /// <summary>The executable declaration, absent for open types and settings that select a type argument.</summary>
    public IParameter? Parameter { get; }

    /// <summary>The matching constructor argument, if any. Its type may still contain generic parameters.</summary>
    internal ParameterInfo? ConstructorArgument { get; }

    /// <summary>Whether the document must supply a value. A required input may permit explicit null.</summary>
    public bool IsRequired { get; }

    /// <summary>Whether the reader accepts explicit null.</summary>
    public bool IsNullable { get; }

    /// <summary>Whether the value that an omitted input takes is known.</summary>
    /// <remarks>
    /// <para>
    /// The default of a constructor argument is known, unless it is a structure whose type is still open. It is null for an
    /// argument that the constructor replaces when it is null, because a document that states null builds the same
    /// configuration. Any other default is read from an instance that the description constructs on first use, with an empty
    /// list, a zero value or null for each required argument. It is unknown while the description is unbound and when the
    /// constructor or the input's property fails on these placeholders.
    /// </para>
    /// <para>
    /// A default that the constructor derives from a required argument is derived from its placeholder here, so declare such
    /// an input as nullable and derive its value during execution instead.
    /// </para>
    /// </remarks>
    public bool HasKnownDefault => ReadDefault().IsKnown;

    /// <summary>The value that an omitted input takes. Check <see cref="HasKnownDefault"/> to distinguish a known null from an unknown default.</summary>
    /// <remarks>Use a default child to show what an omitted input means. Building a document creates the children it needs.</remarks>
    public object? DefaultValue => ReadDefault().Value;

    private (bool IsKnown, object? Value) ReadDefault()
    {
        if (IsRequired)
            return (false, null);
        if (ConstructorArgument is { HasDefaultValue: true })
        {
            // Reflection returns the integral constant for a nullable enumeration, and null for the default of any other structure.
            var type = Nullable.GetUnderlyingType(ConstructorArgument.ParameterType) ?? ConstructorArgument.ParameterType;
            var declared = ConstructorArgument.DefaultValue;
            if (declared is not null)
                return (true, type.IsEnum ? Enum.ToObject(type, declared) : declared);
            if (IsNullable)
                return (true, null);
            if (type is { IsValueType: true, ContainsGenericParameters: false })
                return (true, RuntimeHelpers.GetUninitializedObject(type));
        }
        if (Parameter is null || prototype.Value is not IConfigurationNode instance)
            return (false, null);
        try
        {
            var value = Parameter.GetValue(instance);
            // A list can hold the placeholder of a required child.
            if (value is IReadOnlyList<IConfigurationNode?> children && children.Contains(null))
                return (false, null);
            return (value is not null || IsNullable, value);
        }
        catch (Exception error) when (ConfigurationReader.IsRejection(error))
        {
            // A computed property can fail on the placeholders that the constructor accepted.
            return (false, null);
        }
    }

    /// <summary>Named alternatives for a semantic type selection, empty for an ordinary declaration.</summary>
    public ValueArray<string> Choices { get; }

    /// <summary>How the input participates in the configuration graph.</summary>
    public ParameterParticipation Participation { get; }

    /// <summary>Whether this input holds a list of children or references. For lists, <see cref="ValueType"/> describes one element.</summary>
    public bool IsList { get; }

    internal static bool IsListDescriptor(Type descriptor)
    {
        return descriptor.IsGenericType
            && (descriptor.GetGenericTypeDefinition() == typeof(ListParameter<,>) || descriptor.GetGenericTypeDefinition() == typeof(ReferenceListParameter<>));
    }

    internal static bool IsSetting(IParameter parameter)
    {
        var type = parameter.GetType();
        return Classify(type.IsGenericType ? type.GetGenericTypeDefinition() : type, parameter.ValueType) == ParameterParticipation.Setting;
    }

    private static ParameterParticipation Classify(Type? kind, Type valueType)
    {
        if (kind == typeof(ReferenceListParameter<>))
            return ParameterParticipation.Reference;
        if (kind == typeof(SettingParameter<,>))
            return ParameterParticipation.Setting;
        if (kind == typeof(ListParameter<,>) || typeof(IConfigurationNode).IsAssignableFrom(valueType)
            || valueType.GetInterfaces().Contains(typeof(IConfigurationNode)))
            return ParameterParticipation.Child;
        return ParameterParticipation.Setting;
    }
}

/// <summary>Distinguishes ordinary settings from children and references in the configuration graph.</summary>
public enum ParameterParticipation
{
    Setting,
    Child,
    Reference
}
