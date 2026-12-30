namespace HEAL.HeuristicLib.Configuration;

/// <summary>Describes and converts one non-null setting type for a host's catalog.</summary>
/// <remarks>Mark an implementation with <see cref="ConfigurationConverterAttribute"/> so that every catalog that
/// scans its assembly uses it, or register it with <see cref="ConfigurationCatalog.WithConverter{T}"/>.
/// Implementations are shared by derived catalogs. Use immutable, thread-safe converters.
/// The catalog handles null separately. Decode must validate the supplied value.
/// Signal invalid data in Encode or Decode with <see cref="ArgumentException"/>, <see cref="InvalidOperationException"/>,
/// <see cref="FormatException"/>, <see cref="OverflowException"/> or <see cref="KeyNotFoundException"/>.
/// Checks report the message of such an error at the setting, so write it for the person who edits the document. From
/// Decode, an <see cref="OverflowException"/> has the code <see cref="ConfigurationCodes.ValueOutOfRange"/> and the others
/// have <see cref="ConfigurationCodes.InvalidValue"/>. From Encode, all have
/// <see cref="ConfigurationCodes.UnrepresentableValue"/>. Other exceptions propagate, including cancellation.
/// When <see cref="Describe"/> returns a sequence, checks first compare each item with the element shape and report a
/// misfit at the item's index, such as <c>Minimum[2]</c>.
/// A JSON Schema of the catalog accepts only values of the described shape, so describe every form that Decode accepts.
/// Before a catalog calls Decode, it converts an integer to the kind that the shape names: to a
/// <see cref="ConfigurationValue.Real"/> where the shape is real and a <see cref="double"/> represents the integer exactly,
/// and to a <see cref="ConfigurationValue.DecimalNumber"/> where the shape is decimal and the integer is in range.
/// This includes sequence items and the described fields of an object. In a choice it applies only when the value fits a
/// single alternative, where items and fields tell apart alternatives of one kind. Every other value arrives as stored.</remarks>
public interface IConfigurationValueConverter<T>
{
    ParameterShape Describe();
    ConfigurationValue Encode(T value);
    T Decode(ConfigurationValue value);
}
