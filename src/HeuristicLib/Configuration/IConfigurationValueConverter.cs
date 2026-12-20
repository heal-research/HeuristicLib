namespace HEAL.HeuristicLib.Configuration;

/// <summary>Describes and converts one non-null setting type for a host's catalog.</summary>
/// <remarks>Implementations are shared by derived catalogs. Use immutable, thread-safe converters.
/// The catalog handles null separately. Decode must validate the supplied value.
/// Signal invalid data in Encode or Decode with <see cref="ArgumentException"/>, <see cref="InvalidOperationException"/>,
/// <see cref="FormatException"/>, <see cref="OverflowException"/> or <see cref="KeyNotFoundException"/>.
/// Checks report these errors at the setting path. Other exceptions propagate, including cancellation.</remarks>
public interface IConfigurationValueConverter<T>
{
    ParameterShape Describe();
    ConfigurationValue Encode(T value);
    T Decode(ConfigurationValue value);
}
