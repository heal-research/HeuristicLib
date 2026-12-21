namespace HEAL.HeuristicLib.Configuration.Declarations;

/// <summary>Names the declared parameter that a constructor argument initializes when the argument has a name of its own.</summary>
/// <remarks>
/// <para>
/// A configuration description matches each constructor argument to the declared parameter of the same name, ignoring
/// case. An argument can keep a name that says what it holds, such as <c>childMutators</c> for the inherited
/// <c>ChildOperators</c>, by naming that parameter: <c>[ConfigurationArgument(nameof(ChildOperators))]</c>.
/// </para>
/// <para>
/// The name is the parameter's case-sensitive document key. Describing the configuration fails if no declared parameter
/// has that name or if the argument cannot receive the parameter's value.
/// </para>
/// </remarks>
[AttributeUsage(AttributeTargets.Parameter, Inherited = false)]
public sealed class ConfigurationArgumentAttribute : Attribute
{
    /// <summary>The name of the declared parameter that the argument initializes.</summary>
    public string ParameterName { get; }

    public ConfigurationArgumentAttribute(string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(parameterName);
        ParameterName = parameterName;
    }
}
