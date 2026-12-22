using System.Numerics;
using System.Reflection;
using HEAL.HeuristicLib.Execution;
using Value = HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Configuration;

/// <summary>A host's portable settings: the value conversions and the options that semantic choices select.</summary>
/// <remarks>
/// Booleans, text, characters, the fixed-width integral types, <see cref="BigInteger"/>, <see cref="Half"/>, <see cref="float"/>,
/// <see cref="double"/>, <see cref="decimal"/> and enumerations convert without a converter. Every other setting type needs a
/// converter that the host discovers or registers.
/// </remarks>
internal sealed class ConfigurationSettings
{
    private sealed record Conversion(object Converter, ParameterShape Shape, Func<object, Value> Encode, Func<Value, object?> Decode);

    // A built-in setting type. Decode returns null for a value that does not fit.
    private sealed record Scalar(Type Type, ParameterShape Shape, Func<object, Value> Encode, Func<Value, object?> Decode)
    {
        public static Scalar Of<T>(ParameterShape shape, Func<T, Value> encode, Func<Value, object?> decode)
        {
            return new(typeof(T), shape, value => encode((T)value), decode);
        }

        public static Scalar Integral<T>() where T : INumber<T>
        {
            return Of<T>(new ParameterShape.Integer(),
                value => new Value.Integer(BigInteger.CreateTruncating(value)), value => TryInteger(value, out T number) ? number : null);
        }

        public static Scalar Binary<T>() where T : IBinaryFloatingPointIeee754<T>
        {
            return Of<T>(new ParameterShape.Real(),
                value => new Value.Real(double.CreateTruncating(value)), value => TryReal(value, out T number) ? number : null);
        }
    }

    private static readonly ImmutableDictionary<Type, Scalar> Scalars = new[]
    {
        Scalar.Of<bool>(new ParameterShape.Boolean(), value => value, value => value is Value.Boolean flag ? flag.Value : null),
        Scalar.Of<string>(new ParameterShape.Text(), value => value, value => value is Value.Text text ? text.Value : null),
        Scalar.Of<char>(new ParameterShape.Text(), value => value,
            value => value is Value.Text { Value: [var character] } && !char.IsSurrogate(character) ? character : null),
        Scalar.Integral<sbyte>(), Scalar.Integral<byte>(), Scalar.Integral<short>(), Scalar.Integral<ushort>(),
        Scalar.Integral<int>(), Scalar.Integral<uint>(), Scalar.Integral<long>(), Scalar.Integral<ulong>(),
        Scalar.Integral<Int128>(), Scalar.Integral<UInt128>(), Scalar.Integral<BigInteger>(),
        Scalar.Binary<Half>(), Scalar.Binary<float>(), Scalar.Binary<double>(),
        Scalar.Of<decimal>(new ParameterShape.Decimal(), value => value, value => TryDecimal(value, out var number) ? number : null)
    }.ToImmutableDictionary(scalar => scalar.Type);

    // Adapts a converter discovered at runtime to its setting type.
    private interface IRegistration
    {
        Conversion Adapt(object converter);
    }

    private sealed class Registration<T> : IRegistration
    {
        public Conversion Adapt(object converter) => Create((IConfigurationValueConverter<T>)converter);
    }

    private readonly ImmutableDictionary<Type, Conversion> conversions;
    private readonly ImmutableDictionary<Type, string> options;

    internal ConfigurationSettings() : this(ImmutableDictionary<Type, Conversion>.Empty, ImmutableDictionary<Type, string>.Empty) { }

    private ConfigurationSettings(ImmutableDictionary<Type, Conversion> conversions, ImmutableDictionary<Type, string> options)
    {
        this.conversions = conversions;
        this.options = options;
    }

    /// <summary>Collects the options and converters that the exported types declare for themselves.</summary>
    /// <exception cref="InvalidOperationException">A converter cannot be created, or two converters claim one setting type.</exception>
    internal static ConfigurationSettings Discover(IEnumerable<Type> types)
    {
        var options = ImmutableDictionary.CreateBuilder<Type, string>();
        var converters = new List<Type>();
        foreach (var type in types)
        {
            var option = type.GetCustomAttribute<ConfigurationOptionAttribute>(inherit: false);
            if (option is not null)
                options.Add(type, option.Name);
            if (type.IsDefined(typeof(ConfigurationConverterAttribute), inherit: false))
                converters.Add(type);
        }

        var settings = new ConfigurationSettings(ImmutableDictionary<Type, Conversion>.Empty, options.ToImmutable());
        // A fixed order reports the same conflict whatever the order of the assemblies.
        foreach (var converter in converters.OrderBy(type => type.FullName, StringComparer.Ordinal))
            settings = settings.Register(converter);
        return settings;
    }

    /// <summary>Option types, including generic definitions, mapped to their names.</summary>
    internal IReadOnlyDictionary<Type, string> Options => options;

    internal ConfigurationSettings WhereOption(Func<string, Type, bool> include)
    {
        return new(conversions, options.Where(pair => include(pair.Value, pair.Key)).ToImmutableDictionary());
    }

    internal ConfigurationSettings With<T>(IConfigurationValueConverter<T> converter)
    {
        var type = typeof(T);
        if (!Accepts(type) || conversions.ContainsKey(type))
            throw new ArgumentException($"Cannot register a converter for {type}.", nameof(converter));
        return new ConfigurationSettings(conversions.Add(type, Create(converter)), options);
    }

    private ConfigurationSettings Register(Type type)
    {
        var targets = type.GetInterfaces()
            .Where(contract => contract.IsGenericType && contract.GetGenericTypeDefinition() == typeof(IConfigurationValueConverter<>))
            .Select(contract => contract.GetGenericArguments()[0])
            .OrderBy(target => target.FullName, StringComparer.Ordinal).ToArray();
        if (!type.IsClass || type.IsAbstract || type.ContainsGenericParameters || type.GetConstructor(Type.EmptyTypes) is null || targets.Length == 0)
            throw new InvalidOperationException(
                $"Converter {type} must be a concrete, nongeneric converter class with a public parameterless constructor.");

        object converter;
        try
        {
            converter = Activator.CreateInstance(type)!;
        }
        catch (TargetInvocationException error) when (error.InnerException is not null)
        {
            throw new InvalidOperationException($"Converter {type} cannot be created: {error.InnerException.Message}", error.InnerException);
        }

        var settings = this;
        foreach (var target in targets)
        {
            if (settings.conversions.TryGetValue(target, out var existing))
                throw new InvalidOperationException($"Converters {existing.Converter.GetType()} and {type} both convert {target}.");
            if (!Accepts(target))
                throw new InvalidOperationException($"Converter {type} cannot convert {target}.");
            Conversion conversion;
            try
            {
                conversion = ((IRegistration)Activator.CreateInstance(typeof(Registration<>).MakeGenericType(target))!).Adapt(converter);
            }
            catch (ArgumentException error)
            {
                throw new InvalidOperationException($"Converter {type} cannot describe {target}: {error.Message}", error);
            }
            settings = new ConfigurationSettings(settings.conversions.Add(target, conversion), options);
        }
        return settings;
    }

    private static Conversion Create<T>(IConfigurationValueConverter<T> converter)
    {
        return new Conversion(converter, converter.Describe(), value => converter.Encode((T)value), value => converter.Decode(value));
    }

    // A nullable type converts through its underlying type, and a configuration is never a setting.
    private static bool Accepts(Type type)
    {
        return Nullable.GetUnderlyingType(type) is null && !type.ContainsGenericParameters
            && !typeof(IConfigurationNode).IsAssignableFrom(type) && BuiltInShape(type) is ParameterShape.Unknown;
    }

    internal ParameterShape Shape(Type target)
    {
        var type = Nullable.GetUnderlyingType(target) ?? target;
        return conversions.TryGetValue(type, out var conversion) ? conversion.Shape : BuiltInShape(type);
    }

    private static ParameterShape BuiltInShape(Type type)
    {
        if (Scalars.TryGetValue(type, out var scalar))
            return scalar.Shape;
        if (type.IsEnum)
            return new ParameterShape.Enumeration([.. Enum.GetNames(type)]);
        if (type == typeof(CancellationToken) || typeof(Delegate).IsAssignableFrom(type))
            return new ParameterShape.Runtime();
        return new ParameterShape.Unknown();
    }

    /// <summary>The name that selects a chosen type argument in this host.</summary>
    internal string OptionName(Type argument)
    {
        return FindOption(argument) ?? throw new InvalidOperationException(MissingOption(argument));
    }

    /// <summary>Rejects a type argument that no document of this host can select, naming the choice.</summary>
    internal void RequireOption(Type argument, string choice)
    {
        if (FindOption(argument) is null)
            throw new InvalidOperationException($"{choice}: {MissingOption(argument)}");
    }

    private string? FindOption(Type argument)
    {
        return options.GetValueOrDefault(argument.IsGenericType ? argument.GetGenericTypeDefinition() : argument);
    }

    private static string MissingOption(Type argument) => $"{ExecutionSignature.Name(argument)} is not an option of this catalog.";

    internal static bool IsConversionError(Exception error)
    {
        return error is ArgumentException or InvalidOperationException or FormatException or OverflowException or KeyNotFoundException;
    }

    internal Value Encode(object? value, Type target)
    {
        if (value is null)
            return Value.Null;
        var type = Nullable.GetUnderlyingType(target) ?? target;
        if (conversions.TryGetValue(type, out var conversion))
        {
            var encoded = conversion.Encode(value);
            if (encoded == Value.Null)
                throw new InvalidOperationException("a non-null setting cannot encode as null.");
            return encoded;
        }
        if (type != value.GetType())
            throw new InvalidOperationException($"no portable representation for {target}.");
        if (Scalars.TryGetValue(type, out var scalar))
            return scalar.Encode(value);
        var name = value is Enum ? Enum.GetName(type, value) : null;
        return name ?? throw new InvalidOperationException($"no portable representation for {type}.");
    }

    internal object? Decode(Value value, Type target, string path, List<ValidationDiagnostic> diagnostics)
    {
        try
        {
            var type = Nullable.GetUnderlyingType(target) ?? target;
            if (!conversions.TryGetValue(type, out var conversion))
                return DecodeBuiltIn(value, type, target);
            // Decode can report one error for the whole value. The items of a sequence are checked against the described
            // shape first, so that each misfit is reported at its own index.
            var before = diagnostics.Count;
            if (conversion.Shape is ParameterShape.Sequence shape && value is Value.Sequence sequence)
                CheckItems(sequence, shape.Element, path, diagnostics);
            if (diagnostics.Count > before)
                return null;
            return conversion.Decode(Conform(value, conversion.Shape)) ?? throw new InvalidOperationException("The converter returned null.");
        }
        catch (Exception error) when (IsConversionError(error))
        {
            diagnostics.Add(new ValidationDiagnostic(path, error.Message));
            return null;
        }
    }

    private static object DecodeBuiltIn(Value value, Type type, Type target)
    {
        object? decoded = null;
        if (Scalars.TryGetValue(type, out var scalar))
            decoded = scalar.Decode(value);
        else if (value is Value.Text text && type.IsEnum && Enum.IsDefined(type, text.Value))
            decoded = Enum.Parse(type, text.Value);
        return decoded ?? throw new InvalidOperationException($"value does not fit {target}.");
    }

    /// <summary>Reads an integer that <typeparamref name="T"/> represents exactly.</summary>
    private static bool TryInteger<T>(Value value, out T number) where T : INumber<T>
    {
        if (value is not Value.Integer integer)
        {
            number = T.Zero;
            return false;
        }
        number = T.CreateSaturating(integer.Value);
        return BigInteger.CreateTruncating(number) == integer.Value;
    }

    /// <summary>Reads a binary floating-point number. An integer counts when <typeparamref name="T"/> represents it exactly.</summary>
    /// <remarks>A real rounds to the nearest <typeparamref name="T"/>, but a finite real must stay finite and a nonzero real
    /// must stay nonzero. Signed zeros, infinities and NaN keep their meaning.</remarks>
    private static bool TryReal<T>(Value value, out T number) where T : IBinaryFloatingPointIeee754<T>
    {
        switch (value)
        {
            case Value.Real real:
                number = T.CreateTruncating(real.Value);
                return T.IsFinite(number) == double.IsFinite(real.Value) && T.IsZero(number) == (real.Value == 0);
            case Value.Integer integer:
                number = T.CreateTruncating(integer.Value);
                return T.IsFinite(number) && BigInteger.CreateTruncating(number) == integer.Value;
            default:
                number = T.Zero;
                return false;
        }
    }

    /// <summary>Reads a decimal number or an integer that a <see cref="decimal"/> represents exactly. A binary real does not count.</summary>
    private static bool TryDecimal(Value value, out decimal number)
    {
        if (value is not Value.DecimalNumber tagged)
            return TryInteger(value, out number);
        number = tagged.Value;
        return true;
    }

    private static void CheckItems(Value.Sequence sequence, ParameterShape element, string path, List<ValidationDiagnostic> diagnostics)
    {
        for (var i = 0; i < sequence.Items.Count; i++)
        {
            var item = sequence.Items[i];
            var at = $"{path}[{i}]";
            if (element is ParameterShape.Sequence nested && item is Value.Sequence items)
                CheckItems(items, nested.Element, at, diagnostics);
            else if (!Fits(item, element))
                diagnostics.Add(new ValidationDiagnostic(at, $"expected {Expected(element)}."));
        }
    }

    // Gives each integer the real or decimal kind that the shape names. A choice names a kind only when all alternatives that
    // the value fits agree on it. Every other value stays as it is for the converter to check.
    private static Value Conform(Value value, ParameterShape shape)
    {
        return (value, shape) switch
        {
            (Value.Integer, ParameterShape.Real) when TryReal(value, out double real) => real,
            (Value.Integer, ParameterShape.Decimal) when TryDecimal(value, out var number) => number,
            (Value.Sequence sequence, ParameterShape.Sequence list) =>
                new Value.Sequence([.. sequence.Items.Select(item => Conform(item, list.Element))]),
            (Value.Data data, ParameterShape.Object known) => new Value.Data([.. data.Fields.Select(pair =>
                (pair.Key, known.Fields.TryGetValue(pair.Key, out var field) ? Conform(pair.Value, field) : pair.Value))]),
            (_, ParameterShape.Choice choice) => Conform(value, choice),
            _ => value
        };
    }

    // Items and fields matter only between alternatives of one kind, such as two sequences. A misfit inside the only
    // alternative of its kind is left to the converter.
    private static Value Conform(Value value, ParameterShape.Choice choice)
    {
        var alternatives = choice.Alternatives.Select(pair => pair.Value).Where(shape => Fits(value, shape)).ToArray();
        if (alternatives.Length > 1)
            alternatives = [.. alternatives.Where(shape => FitsThroughout(value, shape))];
        return alternatives.Select(shape => Conform(value, shape)).Distinct().ToArray() is [var agreed] ? agreed : value;
    }

    private static bool FitsThroughout(Value value, ParameterShape shape)
    {
        return (value, shape) switch
        {
            (Value.Sequence sequence, ParameterShape.Sequence list) => sequence.Items.All(item => FitsThroughout(item, list.Element)),
            (Value.Data data, ParameterShape.Object known) => data.Fields.All(pair =>
                known.Fields.TryGetValue(pair.Key, out var field) && FitsThroughout(pair.Value, field)),
            (_, ParameterShape.Choice choice) => choice.Alternatives.Any(pair => FitsThroughout(value, pair.Value)),
            _ => Fits(value, shape)
        };
    }

    // A configuration, an unknown or a runtime shape leaves the value to the converter.
    private static bool Fits(Value value, ParameterShape shape)
    {
        return shape switch
        {
            ParameterShape.Boolean => value is Value.Boolean,
            ParameterShape.Integer => value is Value.Integer,
            ParameterShape.Real => TryReal<double>(value, out _),
            ParameterShape.Decimal => TryDecimal(value, out _),
            ParameterShape.Text => value is Value.Text,
            ParameterShape.Enumeration enumeration => value is Value.Text text && enumeration.Choices.Contains(text.Value),
            ParameterShape.Choice choice => choice.Alternatives.Any(alternative => Fits(value, alternative.Value)),
            ParameterShape.Sequence => value is Value.Sequence,
            ParameterShape.Object => value is Value.Data,
            _ => true
        };
    }

    private static string Expected(ParameterShape shape)
    {
        return shape switch
        {
            ParameterShape.Boolean => "a boolean",
            ParameterShape.Integer => "an integer",
            ParameterShape.Real => "a real number",
            ParameterShape.Decimal => "a decimal number",
            ParameterShape.Text => "text",
            ParameterShape.Enumeration enumeration => $"one of {string.Join(", ", enumeration.Choices)}",
            ParameterShape.Choice choice => string.Join(" or ", choice.Alternatives
                .OrderBy(alternative => alternative.Key, StringComparer.Ordinal).Select(alternative => Expected(alternative.Value))),
            ParameterShape.Sequence => "a sequence",
            ParameterShape.Object => "structured data",
            _ => "a value"
        };
    }
}
