using System.Reflection;
using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib.Configuration;

/// <summary>A named input to a configuration, including settings that select a generic argument.</summary>
public sealed class ParameterDescription
{
    internal ParameterDescription(string name, Type valueType, IParameter? parameter, ParameterInfo? argument,
        bool required, bool nullable, Type? descriptor, ConfigurationSettings settings, ValueArray<string> choices = default)
    {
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

    /// <summary>Whether a default can be read without constructing the configuration.</summary>
    public bool HasKnownDefault
    {
        get
        {
            return !IsRequired && ConstructorArgument is { HasDefaultValue: true }
                && (IsNullable || ConstructorArgument.DefaultValue is not null);
        }
    }

    /// <summary>The declared constructor default. Check <see cref="HasKnownDefault"/> to distinguish a known null from an unknown default.</summary>
    public object? DefaultValue
    {
        get
        {
            if (!HasKnownDefault)
                return null;
            var value = ConstructorArgument!.DefaultValue;
            // Reflection can return the underlying integral constant for a nullable enum.
            if (value is not null && Nullable.GetUnderlyingType(ValueType) is { IsEnum: true } type && value.GetType() != type)
                return Enum.ToObject(type, value);
            return value;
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
