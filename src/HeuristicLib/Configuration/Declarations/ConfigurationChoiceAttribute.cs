using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib.Configuration;

/// <summary>Lets a configuration document select a generic argument by name.</summary>
/// <remarks>
/// <para>
/// A catalog describes the choice as a required text setting called <see cref="Name"/>. Its alternatives are the types
/// marked with <see cref="ConfigurationOptionAttribute"/> in the host's catalog that satisfy the parameter's constraints.
/// For example, <c>CountedAlgorithm</c> declares <c>[ConfigurationChoice("Observation")] TObservation</c>, and the
/// observations <c>Calls</c> and <c>Iterations</c> are options for it.
/// </para>
/// <para>
/// The catalog closes a generic option from the parameter's constraints once the configuration's other arguments are
/// known. Use a choice only for an argument that no declared parameter determines. The name must differ from the
/// configuration's declared parameters.
/// </para>
/// </remarks>
[AttributeUsage(AttributeTargets.GenericParameter, Inherited = false)]
public sealed class ConfigurationChoiceAttribute : Attribute
{
    /// <summary>The case-sensitive document key of the choice, which follows the rules for parameter names.</summary>
    public string Name { get; }

    public ConfigurationChoiceAttribute(string name)
    {
        Name = ParameterNames.Require(name);
    }
}
