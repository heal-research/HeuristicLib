namespace HEAL.HeuristicLib.Configuration.Declarations;

/// <summary>Offers a type, possibly a generic definition, as a named alternative for configuration choices.</summary>
/// <remarks>
/// <para>
/// The option serves every <see cref="ConfigurationChoiceAttribute"/> whose constraints it can satisfy. A document
/// stores its <see cref="Name"/>, never a CLR type name. The name only has to be unique among the options of one choice,
/// so options for different choices can share it.
/// </para>
/// <para>
/// An option is not a configuration: the catalog never constructs it. A host discovers options in the same assemblies
/// as configurations and can restrict them. A generic option must have its arguments determined by the choice's
/// constraints, such as <c>Calls</c>, which implements
/// <c>IAlgorithmObservation&lt;TCandidate, TSearchState, AlgorithmCallObservation&lt;TCandidate, TSearchState&gt;&gt;</c>.
/// </para>
/// </remarks>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false)]
public sealed class ConfigurationOptionAttribute : Attribute
{
    /// <summary>The case-sensitive name that selects this option.</summary>
    public string Name { get; }

    public ConfigurationOptionAttribute(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name;
    }
}
