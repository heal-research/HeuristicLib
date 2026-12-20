using System.Reflection;
using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib.Configuration;

/// <summary>A named input to a configuration, including settings that select a generic argument.</summary>
public sealed class ParameterDescription
{
    internal ParameterDescription(string name, Type valueType, IParameter? parameter, ParameterInfo? argument,
        bool required, bool nullable, ValueArray<string> choices = default)
    {
        Name = name;
        ValueType = valueType;
        Parameter = parameter;
        ConstructorArgument = argument;
        IsRequired = required;
        IsNullable = nullable;
        Choices = choices;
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
    public bool HasKnownDefault => !IsRequired && ConstructorArgument?.HasDefaultValue == true;

    /// <summary>The declared constructor default. Check <see cref="HasKnownDefault"/> to distinguish a known null from an unknown default.</summary>
    public object? DefaultValue => HasKnownDefault ? ConstructorArgument!.DefaultValue : null;

    /// <summary>Named alternatives for a semantic type selection, empty for an ordinary declaration.</summary>
    public ValueArray<string> Choices { get; }
}
