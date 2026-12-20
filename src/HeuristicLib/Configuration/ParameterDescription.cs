using System.Reflection;
using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Inspection;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Configuration;

/// <summary>A named input to a configuration, including settings that select a generic argument.</summary>
public sealed class ParameterDescription
{
    internal ParameterDescription(string name, Type valueType, IParameter? parameter, ParameterInfo? argument,
        bool required, bool nullable, Type? descriptor, ValueArray<string> choices = default)
    {
        Name = name;
        ValueType = valueType;
        Parameter = parameter;
        ConstructorArgument = argument;
        IsRequired = required;
        IsNullable = nullable;
        Choices = choices;
        var kind = descriptor?.IsGenericType == true ? descriptor.GetGenericTypeDefinition() : descriptor;
        IsList = kind == typeof(ListParameter<,>) || kind == typeof(ReferenceListParameter<>);
        Participation = Classify(kind, valueType);
    }

    /// <summary>The case-sensitive document key.</summary>
    public string Name { get; }

    /// <summary>The declared value type, or the element type for a list of configuration slots.</summary>
    public Type ValueType { get; }

    /// <summary>The executable declaration, absent for open types and settings that select a type argument.</summary>
    public IParameter? Parameter { get; }

    /// <summary>The matching constructor argument, if any. Its type may still contain generic parameters.</summary>
    public ParameterInfo? ConstructorArgument { get; }

    /// <summary>Whether the document must supply a value. A required input may permit explicit null.</summary>
    public bool IsRequired { get; }

    /// <summary>Whether the reader accepts explicit null.</summary>
    public bool IsNullable { get; }

    /// <summary>Whether a default can be read without constructing the configuration.</summary>
    public bool HasKnownDefault => !IsRequired && ConstructorArgument is { HasDefaultValue: true } &&
        (IsNullable || ConstructorArgument.DefaultValue != null);

    /// <summary>The declared constructor default. Check <see cref="HasKnownDefault"/> to distinguish a known null from an unknown default.</summary>
    public object? DefaultValue
    {
        get
        {
            if (!HasKnownDefault)
                return null;
            var value = ConstructorArgument!.DefaultValue;
            // Reflection can return the underlying integral constant for a nullable enum.
            if (value != null && Nullable.GetUnderlyingType(ValueType) is { IsEnum: true } type && value.GetType() != type)
                return Enum.ToObject(type, value);
            return value;
        }
    }

    /// <summary>Named alternatives for a semantic type selection, empty for an ordinary declaration.</summary>
    public ValueArray<string> Choices { get; }

    /// <summary>How the input participates in the configuration graph.</summary>
    public ParameterParticipation Participation { get; }

    internal bool IsList { get; }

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
        if (kind == typeof(ListParameter<,>) || typeof(IConfigurationNode).IsAssignableFrom(valueType) ||
            valueType.GetInterfaces().Contains(typeof(IConfigurationNode)))
            return ParameterParticipation.Child;
        return ParameterParticipation.Setting;
    }

    internal PortableParameterDescription ToPortable(ConfigurationSettings settings)
    {
        ParameterShape shape;
        if (Participation != ParameterParticipation.Setting)
            shape = new ParameterShape.Configuration(Role(ValueType));
        else if (Choices.Count != 0)
            shape = new ParameterShape.Enumeration(Choices);
        else
            shape = settings.Shape(ValueType);
        if (IsList)
            shape = new ParameterShape.Sequence(shape);

        ConfigurationValue? known = null;
        if (HasKnownDefault && shape is not ParameterShape.Runtime && (DefaultValue == null || shape is not ParameterShape.Unknown))
        {
            try
            {
                known = settings.Encode(DefaultValue, ValueType);
            }
            catch (Exception error) when (ConfigurationSettings.IsConversionError(error))
            {
                throw new InvalidOperationException($"{Name}: {error.Message}", error);
            }
        }
        return new PortableParameterDescription(Name, IsRequired, IsNullable, Participation, shape, known);
    }

    private static string? Role(Type type)
    {
        if (typeof(ITrigger).IsAssignableFrom(type))
            return "Trigger";
        if (typeof(IConfigurationNode<CountAccumulator>).IsAssignableFrom(type))
            return "Counter";
        if (typeof(IConfigurationNode<IAdaptation>).IsAssignableFrom(type))
            return "Adaptation";
        if (!type.IsGenericType)
            return null;
        var contract = type.GetGenericTypeDefinition();
        if (contract == typeof(IAlgorithm<>) || contract == typeof(IAlgorithm<,>))
            return "Algorithm";
        if (contract != typeof(IOperator<,>))
            return null;
        var operation = type.GetGenericArguments()[0];
        if (operation == typeof(Creation))
            return "Creation";
        if (operation == typeof(Crossover))
            return "Crossover";
        if (operation == typeof(Mutation))
            return "Mutation";
        if (operation == typeof(Evaluation))
            return "Evaluation";
        if (operation == typeof(Selection))
            return "Selection";
        if (operation == typeof(Termination))
            return "Termination";
        if (operation == typeof(Refinement))
            return "Refinement";
        if (operation.IsGenericType && operation.GetGenericTypeDefinition() == typeof(Interception<>))
            return "Interception";
        return null;
    }
}
