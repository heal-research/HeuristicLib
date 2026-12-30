using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>One adjustable number of a particular expression, with its current value.</summary>
/// <remarks>
/// An entry belongs to the expression it was read from. Two entries are equal if they stand for the same number of the
/// same <see cref="ExpressionTree"/> object. Read the entries again after an edit, which returns another expression.
/// </remarks>
#pragma warning disable S4035 // The only derived class is sealed and adds nothing to the comparison.
public abstract class ExpressionParameter : IEquatable<ExpressionParameter>
#pragma warning restore S4035
{
    private protected ExpressionParameter(ExpressionTree expression, int index)
    {
        Expression = expression;
        Index = index;
    }

    /// <summary>Gets the name that identifies the number within its scope, or <see langword="null"/> if it has none.</summary>
    public string? Name => Symbol.ParameterName;

    /// <summary>Gets the expression the entry was read from.</summary>
    internal ExpressionTree Expression { get; }

    /// <summary>Gets the position among all adjustable numbers of the expression.</summary>
    internal int Index { get; }

    internal abstract ParameterSymbol Symbol { get; }

    /// <summary>Gets the current value, whatever the type of the parameter.</summary>
    internal abstract double Number { get; }

    /// <summary>Returns this entry with the type of its value.</summary>
    /// <exception cref="ArgumentException">The parameter has the other type.</exception>
    public ExpressionParameter<T> As<T>()
        where T : struct, INumber<T>, IMinMaxValue<T> =>
        this as ExpressionParameter<T> ?? throw new ArgumentException($"{Symbol.Description} does not hold values of type {typeof(T).Name}.");

    public bool Equals(ExpressionParameter? other) => other is not null && ReferenceEquals(Expression, other.Expression) && Index == other.Index;

    public override bool Equals(object? obj) => Equals(obj as ExpressionParameter);

    public override int GetHashCode() => HashCode.Combine(RuntimeHelpers.GetHashCode(Expression), Index);

#pragma warning disable S3875 // Two reads of the same number return different objects, which must still compare as equal.
    public static bool operator ==(ExpressionParameter? left, ExpressionParameter? right) => Equals(left, right);
#pragma warning restore S3875

    public static bool operator !=(ExpressionParameter? left, ExpressionParameter? right) => !Equals(left, right);
}

/// <summary>One adjustable number of type <typeparamref name="T"/>, which is <see cref="int"/> or <see cref="double"/>.</summary>
public sealed class ExpressionParameter<T> : ExpressionParameter
    where T : struct, INumber<T>, IMinMaxValue<T>
{
    internal ExpressionParameter(ExpressionTree expression, int index, ParameterSymbol<T> declaration, T value)
        : base(expression, index)
    {
        Declaration = declaration;
        Value = value;
    }

    /// <summary>Gets the rules for the value.</summary>
    public ParameterSymbol<T> Declaration { get; }

    public T Value { get; }

    /// <summary>Gets the smallest allowed value, or <see langword="null"/> if there is none.</summary>
    public T? Minimum => Declaration.Minimum;

    /// <summary>Gets the largest allowed value, or <see langword="null"/> if there is none.</summary>
    public T? Maximum => Declaration.Maximum;

    internal override ParameterSymbol Symbol => Declaration;

    internal override double Number => double.CreateChecked(Value);

    /// <inheritdoc cref="ParameterSymbol{T}.IsValidValue"/>
    public bool IsValidValue(T value) => Declaration.IsValidValue(value);

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Name ?? "parameter"} = {Value}");
}

public static class ExpressionParameterExtensions
{
    /// <remarks>All results follow the order of the list. Changing a returned array or a filled span changes no expression.</remarks>
    extension<T>(IReadOnlyList<ExpressionParameter<T>> parameters)
        where T : struct, INumber<T>, IMinMaxValue<T>
    {
        /// <summary>Returns the current values.</summary>
        public T[] GetValues()
        {
            var values = new T[parameters.Count];
            parameters.CopyValuesTo(values);
            return values;
        }

        /// <summary>Writes the current values to the start of <paramref name="destination"/>.</summary>
        public void CopyValuesTo(Span<T> destination)
        {
            ThrowIfTooShort(destination, parameters.Count, nameof(destination));
            for (var i = 0; i < parameters.Count; i++)
                destination[i] = parameters[i].Value;
        }

        /// <summary>
        /// Returns the inclusive bounds. A missing bound is an infinity for <see cref="double"/> and the smallest or
        /// largest <see cref="int"/>.
        /// </summary>
        public (T[] Minimum, T[] Maximum) GetBounds()
        {
            var minimum = new T[parameters.Count];
            var maximum = new T[parameters.Count];
            parameters.CopyBoundsTo(minimum, maximum);
            return (minimum, maximum);
        }

        /// <summary>Writes the bounds that <c>GetBounds</c> returns to the start of two spans, which must not overlap.</summary>
        public void CopyBoundsTo(Span<T> minimum, Span<T> maximum)
        {
            ThrowIfTooShort(minimum, parameters.Count, nameof(minimum));
            ThrowIfTooShort(maximum, parameters.Count, nameof(maximum));
            if (minimum[..parameters.Count].Overlaps(maximum[..parameters.Count]))
                throw new ArgumentException("The minimum and the maximum must be written to different memory.", nameof(maximum));

            // An infinity saturates to the smallest or largest integer.
            for (var i = 0; i < parameters.Count; i++)
            {
                minimum[i] = parameters[i].Minimum ?? T.CreateSaturating(double.NegativeInfinity);
                maximum[i] = parameters[i].Maximum ?? T.CreateSaturating(double.PositiveInfinity);
            }
        }
    }

    private static void ThrowIfTooShort<T>(Span<T> destination, int count, string parameterName)
    {
        if (destination.Length < count)
            throw new ArgumentException($"The destination holds {destination.Length} values, but {count} are needed.", parameterName);
    }
}
