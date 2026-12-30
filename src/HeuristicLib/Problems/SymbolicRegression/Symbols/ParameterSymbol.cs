using System.Globalization;
using System.Numerics;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Declares an adjustable number that mutation and fitting may change.</summary>
/// <remarks>
/// <para>
/// <see cref="Symbols"/> creates <see cref="int"/> and <see cref="double"/> parameters. The declaration holds the rules
/// for the value: how it starts, its bounds and how it mutates. The current value belongs to the expression.
/// </para>
/// <para>
/// A parameter without a name has its own value at every occurrence. All occurrences of a <see cref="ParameterName"/>
/// share one value within an expression, or within one occurrence of a function made by <c>Symbols.Define</c>.
/// </para>
/// <para>The parameters of an expression are not the settings of a configuration that <c>GetParameters</c> lists.</para>
/// </remarks>
public sealed record ParameterSymbol<T> : Symbol, IParameterSymbol
    where T : struct, INumber<T>, IMinMaxValue<T>
{
    // Half of the draws of a distribution that is centered on a bound are valid, so this many failures mean a wrong declaration.
    private const int MaximumInitialDraws = 100;

    internal ParameterSymbol(string? parameterName, IDistribution<T> initialDistribution, T? minimum, T? maximum, NumericPerturbation? perturbation)
        : base("parameter", arity: 0)
    {
        if (parameterName is not null)
            ArgumentException.ThrowIfNullOrWhiteSpace(parameterName);

        ParameterName = parameterName;
        InitialDistribution = initialDistribution;
        Minimum = minimum;
        Maximum = maximum;
        Perturbation = perturbation;

        var description = ((IParameterSymbol)this).Description;
        if ((minimum is T low && !T.IsFinite(low)) || (maximum is T high && !T.IsFinite(high)))
            throw new ArgumentException($"The bounds of {description} must be finite. Leave out a bound to allow any value on that side.");
        if (minimum > maximum)
            throw new ArgumentException($"The minimum of {description} must not exceed its maximum.");
        if (initialDistribution is FixedStart<T>(var start) && !IsValidValue(start))
            throw new ArgumentException($"{description} cannot start at {Format(start)}. {((IParameterSymbol)this).ValidValues}");
    }

    /// <summary>Gets the name under which occurrences share one value, or <see langword="null"/> if each has its own.</summary>
    public string? ParameterName { get; }

    /// <summary>Gets the distribution of the value of a new occurrence. A declaration with a fixed start always returns it.</summary>
    public IDistribution<T> InitialDistribution { get; }

    /// <summary>Gets the smallest allowed value, or <see langword="null"/> if there is none.</summary>
    public T? Minimum { get; }

    /// <summary>Gets the largest allowed value, or <see langword="null"/> if there is none.</summary>
    public T? Maximum { get; }

    /// <summary>
    /// Gets the mutation of the value. It is <see langword="null"/> for an <see cref="int"/> parameter, which moves by
    /// one within its bounds.
    /// </summary>
    public NumericPerturbation? Perturbation { get; }

    public override bool SupportsLocalPerturbation => true;

    bool IParameterSymbol.IsInteger => IsInteger;

    double? IParameterSymbol.Minimum => Minimum is T minimum ? double.CreateChecked(minimum) : null;

    double? IParameterSymbol.Maximum => Maximum is T maximum ? double.CreateChecked(maximum) : null;

    double? IParameterSymbol.FixedStart => InitialDistribution is FixedStart<T>(var start) ? double.CreateChecked(start) : null;

    string IParameterSymbol.Description
    {
        get
        {
            var type = GetTypeName(IsInteger);
            return ParameterName is null ? $"The unnamed {type} parameter" : $"The {type} parameter '{ParameterName}'";
        }
    }

    private static bool IsInteger => typeof(T) == typeof(int);

    /// <summary>Returns whether <paramref name="value"/> is finite and within the bounds.</summary>
    public bool IsValidValue(T value) => T.IsFinite(value) && !(value < Minimum) && !(value > Maximum);

    /// <summary>Throws unless <see cref="IsValidValue"/> accepts <paramref name="value"/>.</summary>
    public void ThrowIfInvalidValue(T value)
    {
        if (!IsValidValue(value))
            throw new ArgumentOutOfRangeException(nameof(value), $"{((IParameterSymbol)this).Description} does not allow the value {Format(value)}. {((IParameterSymbol)this).ValidValues}");
    }

    /// <summary>
    /// Returns the declaration with other bounds. A bound that is left out is removed. A fixed start outside the new
    /// bounds is an error.
    /// </summary>
    public ParameterSymbol<T> WithBounds(T? minimum = null, T? maximum = null) =>
        new(ParameterName, InitialDistribution, minimum, maximum, Perturbation);

    public override ExpressionNode CreateNode(IRandomNumberGenerator random, params ImmutableArray<ExpressionNode> children)
    {
        ThrowIfWrongChildCount(children);
        return ParameterName is null ? new TerminalValueNode<T>(this, SampleInitialValue(random)) : new TerminalNode(this);
    }

    /// <summary>Creates an occurrence of an unnamed parameter with the given value.</summary>
    /// <remarks>An occurrence of a named parameter holds no value. Author it as an <see cref="ExpressionDraft"/>.</remarks>
    public ExpressionNode<T> CreateNode(T value)
    {
        if (ParameterName is not null)
            throw new InvalidOperationException($"{((IParameterSymbol)this).Description} is shared, so its value belongs to the expression and not to an occurrence.");

        ThrowIfInvalidValue(value);
        return new TerminalValueNode<T>(this, value);
    }

    ExpressionNode IParameterSymbol.CreateNode(double value) => CreateNode(T.CreateChecked(value));

    double IParameterSymbol.GetValue(ExpressionNode node) => double.CreateChecked(((ExpressionNode<T>)node).Value);

    bool IParameterSymbol.IsValidNumber(double value) => (!IsInteger || (double.IsInteger(value) && value is >= int.MinValue and <= int.MaxValue)) && IsValidValue(T.CreateChecked(value));

    double IParameterSymbol.ToStoredNumber(double value) => double.CreateChecked(T.CreateChecked(value));

    double IParameterSymbol.CreateInitialNumber(IRandomNumberGenerator? random)
    {
        if (((IParameterSymbol)this).FixedStart is double start)
            return start;
        if (random is null)
            throw new InvalidOperationException($"{((IParameterSymbol)this).Description} starts at a random value, so creating it needs a random number generator.");

        return double.CreateChecked(SampleInitialValue(random));
    }

    bool IParameterSymbol.TryPerturbNumber(double value, IRandomNumberGenerator random, out double perturbed)
    {
        if (TryPerturbValue(T.CreateChecked(value), random, out var changed))
        {
            perturbed = double.CreateChecked(changed);
            return true;
        }

        perturbed = value;
        return false;
    }

    ExpressionParameter IParameterSymbol.CreateEntry(ExpressionTree expression, int index, double value) =>
        new ExpressionParameter<T>(expression, index, this, T.CreateChecked(value));

    internal override bool TryPerturb(ExpressionNode node, IRandomNumberGenerator random, out ExpressionNode perturbed)
    {
        if (node is ExpressionNode<T> valueNode && TryPerturbValue(valueNode.Value, random, out var value))
        {
            perturbed = new TerminalValueNode<T>(this, value);
            return true;
        }

        perturbed = node;
        return false;
    }

    internal override void EmitNode(ExpressionNode node, ISymbolEmitter emitter)
    {
        switch (node)
        {
            case ExpressionNode<T> valueNode:
                emitter.EmitParameter(double.CreateChecked(valueNode.Value));
                break;
            case LocalParameterNode local:
                emitter.EmitLocalParameter(local.Slot);
                break;
            default:
                emitter.EmitSharedParameter(ParameterName!);
                break;
        }
    }

    private T SampleInitialValue(IRandomNumberGenerator random)
    {
        for (var draw = 0; draw < MaximumInitialDraws; draw++)
        {
            var value = InitialDistribution.Sample(random);
            if (IsValidValue(value))
                return value;
        }

        throw new InvalidOperationException($"{((IParameterSymbol)this).Description} drew no valid start in {MaximumInitialDraws} attempts. {((IParameterSymbol)this).ValidValues}");
    }

    private bool TryPerturbValue(T value, IRandomNumberGenerator random, out T perturbed)
    {
        if ((Symbol)this is ParameterSymbol<double> { Perturbation: not null } continuous)
        {
            var isChanged = continuous.Perturbation.TryApply(double.CreateChecked(value), continuous, random, out var changed) && continuous.IsValidValue(changed);
            perturbed = isChanged ? T.CreateChecked(changed) : value;
            return isChanged;
        }

        var canDecrease = value > (Minimum ?? T.MinValue);
        var canIncrease = value < (Maximum ?? T.MaxValue);
        if (!canDecrease && !canIncrease)
        {
            perturbed = value;
            return false;
        }

        var increases = canIncrease && (!canDecrease || random.NextInt(2) == 0);
        perturbed = increases ? value + T.One : value - T.One;
        return true;
    }

    string IParameterSymbol.ValidValues => (Minimum, Maximum) switch
    {
        _ when IsInteger => $"Its values are integers between {Format(Minimum ?? T.MinValue)} and {Format(Maximum ?? T.MaxValue)}.",
        (T minimum, T maximum) => $"Its values lie between {Format(minimum)} and {Format(maximum)}.",
        (T minimum, null) => $"Its values are finite and at least {Format(minimum)}.",
        (null, T maximum) => $"Its values are finite and at most {Format(maximum)}.",
        _ => "Its values are finite."
    };

    string IParameterSymbol.DescribeDifference(IParameterSymbol other)
    {
        var difference = other switch
        {
            not ParameterSymbol<T> => $"type: {GetTypeName(IsInteger)} and {GetTypeName(other.IsInteger)}",
            ParameterSymbol<T> same when !Nullable.Equals(Minimum, same.Minimum) || !Nullable.Equals(Maximum, same.Maximum) => $"bounds: {FormatBounds()} and {same.FormatBounds()}",
            ParameterSymbol<T> { InitialDistribution: FixedStart<T>(var otherStart) } when InitialDistribution is FixedStart<T>(var start) && !ExactValueComparer<T>.Instance.Equals(start, otherStart) => $"start: {Format(start)} and {Format(otherStart)}",
            ParameterSymbol<T> same when !InitialDistribution.Equals(same.InitialDistribution) => "start",
            _ => "mutation"
        };
        return $"The declarations of the parameter '{ParameterName}' differ in their {difference}.";
    }

    private string FormatBounds() => (Minimum, Maximum) switch
    {
        (T minimum, T maximum) => $"{Format(minimum)} to {Format(maximum)}",
        (T minimum, null) => $"at least {Format(minimum)}",
        (null, T maximum) => $"at most {Format(maximum)}",
        _ => "none"
    };

    private static string GetTypeName(bool isInteger) => isInteger ? "Int32" : "Float64";

    private static string Format(T value) => value.ToString(format: null, CultureInfo.InvariantCulture);
}

/// <summary>
/// Gives the library access to a parameter declaration of either type. Every <see cref="int"/> is exact as a
/// <see cref="double"/>, so values pass through as <see cref="double"/>.
/// </summary>
internal interface IParameterSymbol
{
    string? ParameterName { get; }

    bool IsInteger { get; }

    double? Minimum { get; }

    double? Maximum { get; }

    /// <summary>Gets the start that needs no random draw, if the declaration has one.</summary>
    double? FixedStart { get; }

    /// <summary>Gets the subject of an error message, starting with a capital letter.</summary>
    string Description { get; }

    /// <summary>Gets the sentence of an error message that tells which values are allowed.</summary>
    string ValidValues { get; }

    /// <summary>Returns a sentence that names what distinguishes this declaration from an unequal one of the same name.</summary>
    string DescribeDifference(IParameterSymbol other);

    bool IsValidNumber(double value);

    /// <summary>Returns a valid number as the type of the parameter holds it. An <see cref="int"/> has no negative zero.</summary>
    double ToStoredNumber(double value);

    /// <summary>Returns a start. Only a declaration with a fixed start works without a random number generator.</summary>
    double CreateInitialNumber(IRandomNumberGenerator? random);

    bool TryPerturbNumber(double value, IRandomNumberGenerator random, out double perturbed);

    double GetValue(ExpressionNode node);

    ExpressionNode CreateNode(double value);

    ExpressionParameter CreateEntry(ExpressionTree expression, int index, double value);
}

/// <summary>Starts every occurrence at the same value without consuming a random draw.</summary>
internal sealed record FixedStart<T>(T Value) : IDistribution<T>
{
    public T Sample(IRandomNumberGenerator random) => Value;

    public bool Equals(FixedStart<T>? other) => other is not null && ExactValueComparer<T>.Instance.Equals(Value, other.Value);

    public override int GetHashCode() => ExactValueComparer<T>.Instance.GetHashCode(Value);
}
