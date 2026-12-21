namespace HEAL.HeuristicLib.Configuration.Declarations;

/// <summary>Opts a configuration type into discovery under a stable, case-sensitive identifier.</summary>
/// <remarks>
/// Each concrete type opts in separately. The identifier names the definition, including for open generic types.
/// Hosts select which assemblies and configurations to expose. This declaration alone does not guarantee that
/// every value held by an instance can be saved.
/// </remarks>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class ConfigurationAttribute : Attribute
{
    public string Id { get; }

    public ConfigurationAttribute(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        Id = id;
    }
}
