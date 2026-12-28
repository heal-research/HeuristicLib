using System.Numerics;

namespace HEAL.HeuristicLib.Configuration;

/// <summary>A portable value independent of the installed configuration types.</summary>
public abstract record ConfigurationValue
{
    private protected ConfigurationValue() { }

    /// <summary>An explicit null. Omit a key to leave a setting unspecified.</summary>
    public static ConfigurationValue Null { get; } = new NullValue();

    private sealed record NullValue : ConfigurationValue;
    public sealed record Boolean(bool Value) : ConfigurationValue;
    public sealed record Integer(BigInteger Value) : ConfigurationValue;
    public sealed record Real(double Value) : ConfigurationValue
    {
        // Settings that differ only in the sign of a zero are not equal.
        private long Bits => BitConverter.DoubleToInt64Bits(double.IsNaN(Value) ? double.NaN : Value);

        public bool Equals(Real? other) => other is not null && Bits == other.Bits;

        public override int GetHashCode() => Bits.GetHashCode();
    }
    public sealed record DecimalNumber(decimal Value) : ConfigurationValue;

    public sealed record Text(string Value) : ConfigurationValue
    {
        public string Value { get; } = Value;
    }

    /// <summary>A link to a named definition in the containing document.</summary>
    public sealed record Reference(string Id) : ConfigurationValue
    {
        public string Id { get; } = RequireName(Id);
    }

    public sealed record Sequence(ValueArray<ConfigurationValue> Items) : ConfigurationValue
    {
        public ValueArray<ConfigurationValue> Items { get; } = Items;
    }

    /// <summary>Structured data, even when a field happens to be called "type".</summary>
    public sealed record Data(ValueMap<string, ConfigurationValue> Fields) : ConfigurationValue
    {
        public ValueMap<string, ConfigurationValue> Fields { get; } = Fields;
    }

    public static implicit operator ConfigurationValue(bool value) => new Boolean(value);
    // Each integral type has its own operator: between int and uint alone, a byte or ushort finds no best one.
    public static implicit operator ConfigurationValue(sbyte value) => new Integer(value);
    public static implicit operator ConfigurationValue(byte value) => new Integer(value);
    public static implicit operator ConfigurationValue(short value) => new Integer(value);
    public static implicit operator ConfigurationValue(ushort value) => new Integer(value);
    public static implicit operator ConfigurationValue(int value) => new Integer(value);
    public static implicit operator ConfigurationValue(uint value) => new Integer(value);
    public static implicit operator ConfigurationValue(long value) => new Integer(value);
    public static implicit operator ConfigurationValue(ulong value) => new Integer(value);
    public static implicit operator ConfigurationValue(Int128 value) => new Integer(value);
    public static implicit operator ConfigurationValue(UInt128 value) => new Integer(value);
    public static implicit operator ConfigurationValue(BigInteger value) => new Integer(value);
    public static implicit operator ConfigurationValue(Half value) => new Real((double)value);
    public static implicit operator ConfigurationValue(float value) => new Real(value);
    public static implicit operator ConfigurationValue(double value) => new Real(value);
    public static implicit operator ConfigurationValue(decimal value) => new DecimalNumber(value);
    /// <summary>Stores one non-surrogate UTF-16 code unit as text.</summary>
    public static implicit operator ConfigurationValue(char value)
    {
        if (char.IsSurrogate(value))
#pragma warning disable S3877 // text cannot represent a lone surrogate, so the conversion must reject it
            throw new InvalidOperationException("a surrogate is not a whole character.");
#pragma warning restore S3877
        return new Text(value.ToString());
    }

    public static implicit operator ConfigurationValue(string value) => new Text(value);

    internal static string RequireName(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return name;
    }
}

/// <summary>A configuration supplied as data. Its type or some of its settings can still be unknown to the host.</summary>
public sealed record ConfigurationDefinition : ConfigurationValue
{
    public string Type { get; }
    public ValueMap<string, ConfigurationValue> Parameters { get; }

    public ConfigurationDefinition(string type, ValueMap<string, ConfigurationValue> parameters = default)
    {
        Type = RequireName(type);
        foreach (var (name, _) in parameters)
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Parameters = parameters;
    }

    private ConfigurationDefinition(ConfigurationDefinition original, ValueMap<string, ConfigurationValue> parameters)
        : base(original)
    {
        Type = original.Type;
        Parameters = parameters;
    }

    /// <summary>Sets or removes one parameter without checking the names of the others again.</summary>
    internal ConfigurationDefinition WithParameter(string name, ConfigurationValue? value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return new(this, value is null ? Parameters.Remove(name) : Parameters.SetItem(name, value));
    }
}
