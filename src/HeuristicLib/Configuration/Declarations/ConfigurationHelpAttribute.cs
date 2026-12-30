namespace HEAL.HeuristicLib.Configuration;

/// <summary>States the help text of a configuration or of one of its parameters, which catalog descriptions show.</summary>
/// <remarks>
/// <para>
/// The generator of the analyzer package writes these declarations from the XML summaries of public configurations. A
/// project without the package can write them by hand. State each text once.
/// </para>
/// <para>
/// The text is plain, with code in backticks. It names a setting of the same configuration by its document key, such as
/// <c>`PopulationSize`</c>, so that a client can translate the reference.
/// </para>
/// <para>
/// A text belongs to the type that declares the parameter, and derived configurations inherit it. The text of a
/// configuration itself is not inherited.
/// </para>
/// </remarks>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class ConfigurationHelpAttribute : Attribute
{
    /// <summary>The configuration, as its definition when it is generic.</summary>
    public Type Type { get; }

    /// <summary>The case-sensitive name of the parameter or choice, or null for the text of the configuration.</summary>
    public string? ParameterName { get; }

    public string Text { get; }

    public ConfigurationHelpAttribute(Type type, string text)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        Type = type;
        Text = text;
    }

    public ConfigurationHelpAttribute(Type type, string parameterName, string text)
        : this(type, text)
    {
        ParameterName = ParameterNames.Require(parameterName);
    }
}
