namespace HEAL.HeuristicLib.Configuration;

/// <summary>Describes and converts one non-null setting type for a host's catalog.</summary>
/// <remarks>Implementations are shared by derived catalogs. Use immutable, thread-safe converters.
/// The catalog handles null separately. Decode must validate the supplied value.</remarks>
public interface IConfigurationValueConverter<T>
{
    ParameterShape Describe();
    ConfigurationValue Encode(T value);
    T Decode(ConfigurationValue value);
}
