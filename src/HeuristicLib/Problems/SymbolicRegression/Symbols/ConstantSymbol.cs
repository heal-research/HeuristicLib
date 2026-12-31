using System.Globalization;
using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Declares a fixed value that neither mutation nor fitting changes.</summary>
/// <remarks>Use <see cref="ConstantSymbol{T}"/> for the value.</remarks>
public abstract record ConstantSymbol : Symbol
{
    private protected ConstantSymbol(string valueText, string? displayName)
        : base(displayName ?? valueText, arity: 0)
    {
        if (displayName is not null)
            ArgumentException.ThrowIfNullOrWhiteSpace(displayName);

        DisplayName = displayName;
    }

    /// <summary>Gets the name shown for the constant, which also tells it from an unnamed constant of the same value.</summary>
    public string? DisplayName { get; }

    /// <summary>Gets the value as a number, or <see langword="null"/> for a Boolean.</summary>
    internal abstract double? Number { get; }
}

/// <summary>Declares a fixed value of type <typeparamref name="T"/> that neither mutation nor fitting changes.</summary>
/// <remarks>
/// <see cref="Symbols"/> creates Boolean, <see cref="int"/> and <see cref="double"/> constants. The type of the value is
/// part of the declaration, so the integer 2 differs from the floating-point number 2. So does the sign of a zero,
/// because it can change a result.
/// </remarks>
public sealed record ConstantSymbol<T> : ConstantSymbol
    where T : struct, IEquatable<T>
{
    private readonly TerminalNode node;

    internal ConstantSymbol(T value, string? displayName)
        : base(Format(value), displayName)
    {
        Value = value;
        node = new TerminalNode(this);
    }

    public T Value { get; }

    internal override double? Number
    {
        get
        {
            return Value switch
            {
                double number => number,
                int number => number,
                _ => null
            };
        }
    }

    /// <summary>Creates an occurrence of the constant.</summary>
    public ExpressionNode CreateNode() => node;

    public override ExpressionNode CreateNode(IRandomNumberGenerator random, params ImmutableArray<ExpressionNode> children)
    {
        ThrowIfWrongChildCount(children);
        return node;
    }

    public bool Equals(ConstantSymbol<T>? other)
    {
        return ReferenceEquals(this, other)
            || (other is not null && ExactValueComparer<T>.Instance.Equals(Value, other.Value) && string.Equals(DisplayName, other.DisplayName, StringComparison.Ordinal));
    }

    public override int GetHashCode() => HashCode.Combine(ExactValueComparer<T>.Instance.GetHashCode(Value), DisplayName);

    internal override void EmitNode(ExpressionNode node, IExpressionEmitter emitter)
    {
        switch (Value)
        {
            case int number:
                emitter.EmitConstant(number);
                break;
            case bool flag:
                emitter.EmitConstant(flag);
                break;
            case double number:
                emitter.EmitConstant(number);
                break;
        }
    }

    private static string Format(T value) => value switch
    {
        double number => number.ToString("G", CultureInfo.InvariantCulture),
        bool flag => flag ? "true" : "false",
        IFormattable formattable => formattable.ToString(format: null, CultureInfo.InvariantCulture),
        _ => value.ToString()!
    };
}
