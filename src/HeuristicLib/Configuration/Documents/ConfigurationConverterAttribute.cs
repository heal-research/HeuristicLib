namespace HEAL.HeuristicLib.Configuration;

/// <summary>Registers a setting converter with every catalog that discovers its assembly.</summary>
/// <remarks>
/// Mark a public, nongeneric, nonabstract class with a public parameterless constructor that implements
/// <see cref="IConfigurationValueConverter{T}"/> for one or more setting types. Discovery creates one instance and
/// shares it with every derived catalog, so keep it immutable and thread-safe. Discovery fails when two converters
/// claim the same setting type. A converter that needs constructor arguments is registered by the host instead.
/// </remarks>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class ConfigurationConverterAttribute : Attribute;
