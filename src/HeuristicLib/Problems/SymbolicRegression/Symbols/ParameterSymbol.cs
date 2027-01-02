using System.Globalization;
using System.Numerics;
using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Declares an adjustable number that mutation and fitting may change.</summary>
/// <remarks>Use <see cref="ParameterSymbol{T}"/> for the bounds and the start.</remarks>
public abstract record ParameterSymbol : Symbol
{
    private protected ParameterSymbol(string? parameterName)
        : base("parameter", arity: 0)
    {
        if (parameterName is not null)
            ArgumentException.ThrowIfNullOrWhiteSpace(parameterName);

        ParameterName = parameterName;
        SharedDeclarations = parameterName is null ? [] : [this];
    }

    /// <summary>Gets the name under which occurrences share one value, or <see langword="null"/> if each has its own.</summary>
    public string? ParameterName { get; }

    internal override ValueArray<ParameterSymbol> SharedDeclarations { get; }

    // A named parameter lists itself above, so the list takes no part. It follows from the name.
    public virtual bool Equals(ParameterSymbol? other)
    {
        return ReferenceEquals(this, other) || (base.Equals(other) && string.Equals(ParameterName, other.ParameterName, StringComparison.Ordinal));
    }

    public override int GetHashCode() => HashCode.Combine(base.GetHashCode(), ParameterName);

    public override bool SupportsLocalPerturbation => true;

    // The internal members handle a parameter of either type through double, which holds every int exactly.
    internal abstract bool IsInteger { get; }

    internal abstract double? LowerBound { get; }

    internal abstract double? UpperBound { get; }

    /// <summary>Gets the subject of an error message, starting with a capital letter.</summary>
    internal string Description
    {
        get
        {
            return ParameterName is null ? $"The unnamed {TypeName} parameter" : $"The {TypeName} parameter '{ParameterName}'";
        }
    }

    /// <summary>Gets the sentence of an error message that tells which values are allowed.</summary>
    internal string ValidValues
    {
        get
        {
            return (LowerBound, UpperBound) switch
            {
                _ when IsInteger =>
                    $"Its values are integers between {Format(LowerBound ?? int.MinValue)} and {Format(UpperBound ?? int.MaxValue)}.",
                (double minimum, double maximum) => $"Its values lie between {Format(minimum)} and {Format(maximum)}.",
                (double minimum, null) => $"Its values are finite and at least {Format(minimum)}.",
                (null, double maximum) => $"Its values are finite and at most {Format(maximum)}.",
                _ => "Its values are finite."
            };
        }
    }

    private string TypeName => IsInteger ? "Int32" : "Float64";

    internal override bool IsSameDeclaration(Symbol other)
    {
        return ParameterName is null
            ? other is ParameterSymbol { ParameterName: null } parameter && IsInteger == parameter.IsInteger && HasSameBounds(parameter)
            : Equals(other);
    }

    internal bool HasSameBounds(ParameterSymbol other)
    {
        return Nullable.Equals(LowerBound, other.LowerBound) && Nullable.Equals(UpperBound, other.UpperBound);
    }

    internal bool IsValidNumber(double value)
    {
        return double.IsFinite(value)
            && !(value < LowerBound)
            && !(value > UpperBound)
            && (!IsInteger || (double.IsInteger(value) && value is >= int.MinValue and <= int.MaxValue));
    }

    /// <summary>Returns why a parameter cannot start at a number, or <see langword="null"/>.</summary>
    internal string? FindStartProblem(double start)
    {
        return IsValidNumber(start) ? null : $"{Description} cannot start at {Format(start)}. {ValidValues}";
    }

    /// <summary>Returns a valid number as the type of the parameter holds it. An <see cref="int"/> has no negative zero.</summary>
    internal double ToStoredNumber(double value) => IsInteger && value == 0.0 ? 0.0 : value;

    /// <summary>Whether every occurrence starts at the same value.</summary>
    internal abstract bool HasFixedStart { get; }

    /// <summary>Gets a valid number without a draw, for a question that does not depend on the value.</summary>
    internal double Placeholder => HasFixedStart ? CreateInitialNumber(random: null) : LowerBound ?? UpperBound ?? 0.0;

    /// <summary>Returns a start. Only a declaration with a fixed start works without a random number generator.</summary>
    internal abstract double CreateInitialNumber(IRandomNumberGenerator? random);

    /// <summary>Does the same, but returns <see langword="false"/> if the declaration never draws a valid start.</summary>
    internal abstract bool TryCreateInitialNumber(IRandomNumberGenerator random, out double value);

    /// <summary>Returns the same declaration with another name, and with a fixed start if one is given.</summary>
    internal abstract ParameterSymbol Rename(string name, double? start);

    /// <summary>Creates an occurrence of an unnamed parameter.</summary>
    internal abstract ExpressionNode CreateOccurrence(double value);

    /// <summary>Returns the value a node holds, or <see langword="null"/> for a named parameter.</summary>
    internal abstract double? GetStoredNumber(ExpressionNode node);

    internal abstract ExpressionParameter CreateEntry(ExpressionTree expression, int index, double value);

    /// <summary>Returns a sentence that names what distinguishes this declaration from an unequal one of the same name.</summary>
    internal string DescribeDifference(ParameterSymbol other)
    {
        string difference;
        if (IsInteger != other.IsInteger)
            difference = $"type: {TypeName} and {other.TypeName}";
        else if (!HasSameBounds(other))
            difference = $"bounds: {FormatBounds()} and {other.FormatBounds()}";
        else
            difference = DescribeOtherDifference(other);

        return $"The declarations of the parameter '{ParameterName}' differ in their {difference}.";
    }

    /// <summary>Names the difference from a declaration of the same type and bounds.</summary>
    private protected abstract string DescribeOtherDifference(ParameterSymbol other);

    /// <summary>
    /// Derives another valid number. A <see cref="double"/> follows the perturbation of its declaration. An
    /// <see cref="int"/> moves by one within its bounds.
    /// </summary>
    internal bool TryPerturbNumber(double value, IRandomNumberGenerator random, out double perturbed)
    {
#pragma warning disable S3060 // The subclass is generic, so it cannot treat double and int differently without a type test either.
        if (this is ParameterSymbol<double> { Perturbation: NumericPerturbation perturbation } continuous)
#pragma warning restore S3060
            return perturbation.TryApply(value, continuous, random, out perturbed) && IsValidNumber(perturbed);

        var canDecrease = value > (LowerBound ?? int.MinValue);
        var canIncrease = value < (UpperBound ?? int.MaxValue);
        if (!canDecrease && !canIncrease)
        {
            perturbed = value;
            return false;
        }

        var increases = canIncrease && (!canDecrease || random.NextInt(2) == 0);
        perturbed = increases ? value + 1.0 : value - 1.0;
        return true;
    }

    internal sealed override bool TryPerturb(ExpressionNode node, IRandomNumberGenerator random, out ExpressionNode perturbed)
    {
        if (GetStoredNumber(node) is double value && TryPerturbNumber(value, random, out var changed))
        {
            perturbed = CreateOccurrence(changed);
            return true;
        }

        perturbed = node;
        return false;
    }

    private protected static string Format(double value) => value.ToString(CultureInfo.InvariantCulture);

    private string FormatBounds()
    {
        return (LowerBound, UpperBound) switch
        {
            (double minimum, double maximum) => $"{Format(minimum)} to {Format(maximum)}",
            (double minimum, null) => $"at least {Format(minimum)}",
            (null, double maximum) => $"at most {Format(maximum)}",
            _ => "none"
        };
    }
}

/// <summary>Declares an adjustable number of type <typeparamref name="T"/> that mutation and fitting may change.</summary>
/// <remarks>
/// <para>
/// <see cref="Symbols"/> creates <see cref="int"/> and <see cref="double"/> parameters. The declaration holds the rules
/// for the value: how it starts, its bounds and how it mutates. The current value belongs to the expression.
/// </para>
/// <para>
/// A parameter without a name has its own value at every occurrence. All occurrences of a
/// <see cref="ParameterSymbol.ParameterName"/> share one value within an expression, or within one occurrence of a
/// function made by <c>Symbols.Define</c> that does not share its parameters.
/// </para>
/// <para>The parameters of an expression are not the settings of a configuration that <c>GetParameters</c> lists.</para>
/// </remarks>
public sealed record ParameterSymbol<T> : ParameterSymbol
    where T : struct, INumber<T>, IMinMaxValue<T>
{
    // Half of the draws of a distribution that is centered on a bound are valid, so this many failures mean a wrong declaration.
    private const int MaximumInitialDraws = 100;

    internal ParameterSymbol(string? parameterName, IDistribution<T> initialDistribution, T? minimum, T? maximum, NumericPerturbation? perturbation)
        : base(parameterName)
    {
        InitialDistribution = initialDistribution;
        // Adding zero turns -0 into 0. A bound of either sign allows the same values, so the declaration keeps only one.
        Minimum = minimum + T.Zero;
        Maximum = maximum + T.Zero;
        Perturbation = perturbation;

        if ((minimum is T low && !T.IsFinite(low)) || (maximum is T high && !T.IsFinite(high)))
            throw new ArgumentException($"The bounds of {Description} must be finite. Leave out a bound to allow any value on that side.");
        if (minimum > maximum)
            throw new ArgumentException($"The minimum of {Description} must not exceed its maximum.");
        if (initialDistribution is FixedStart<T>(var start) && FindStartProblem(double.CreateChecked(start)) is string problem)
            throw new ArgumentException(problem);
    }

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

    internal override bool IsInteger => typeof(T) == typeof(int);

    internal override bool HasFixedStart => InitialDistribution is FixedStart<T>;

    internal override double? LowerBound => Minimum is T minimum ? double.CreateChecked(minimum) : null;

    internal override double? UpperBound => Maximum is T maximum ? double.CreateChecked(maximum) : null;

    /// <summary>Returns whether <paramref name="value"/> is finite and within the bounds.</summary>
    public bool IsValidValue(T value) => IsValidNumber(double.CreateChecked(value));

    /// <summary>Throws unless <see cref="IsValidValue"/> accepts <paramref name="value"/>.</summary>
    public void ThrowIfInvalidValue(T value)
    {
        if (IsValidValue(value))
            return;

        var text = Format(double.CreateChecked(value));
        throw new ArgumentOutOfRangeException(nameof(value), $"{Description} does not allow the value {text}. {ValidValues}");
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
            throw new InvalidOperationException($"{Description} is shared, so its value belongs to the expression, not to an occurrence.");

        ThrowIfInvalidValue(value);
        return new TerminalValueNode<T>(this, value);
    }

    internal override ParameterSymbol<T> Rename(string name, double? start)
    {
        var distribution = start is double value ? new FixedStart<T>(T.CreateChecked(value)) : InitialDistribution;
        return new ParameterSymbol<T>(name, distribution, Minimum, Maximum, Perturbation);
    }

    internal override ExpressionNode CreateOccurrence(double value) => CreateNode(T.CreateChecked(value));

    internal override double? GetStoredNumber(ExpressionNode node)
    {
        return node is ExpressionNode<T> occurrence ? double.CreateChecked(occurrence.Value) : null;
    }

    internal override double CreateInitialNumber(IRandomNumberGenerator? random)
    {
        if (InitialDistribution is FixedStart<T>(var start))
            return double.CreateChecked(start);
        if (random is null)
            throw new InvalidOperationException($"{Description} starts at a random value, so creating it needs a random number generator.");

        return double.CreateChecked(SampleInitialValue(random));
    }

    internal override bool TryCreateInitialNumber(IRandomNumberGenerator random, out double value)
    {
        var isFound = TrySampleInitialValue(random, out var start);
        value = double.CreateChecked(start);
        return isFound;
    }

    internal override ExpressionParameter CreateEntry(ExpressionTree expression, int index, double value)
    {
        return new ExpressionParameter<T>(expression, index, this, T.CreateChecked(value));
    }

    internal override void EmitNode(ExpressionNode node, IExpressionEmitter emitter)
    {
        switch (node)
        {
            case ExpressionNode<T> valueNode:
                emitter.EmitParameter(double.CreateChecked(valueNode.Value), DType.Of<T>());
                break;
            case LocalParameterNode local:
                emitter.EmitLocalParameter(local.Slot, DType.Of<T>());
                break;
            default:
                emitter.EmitSharedParameter(ParameterName!, DType.Of<T>());
                break;
        }
    }

    private protected override string DescribeOtherDifference(ParameterSymbol other)
    {
        if (other is not ParameterSymbol<T> same || InitialDistribution.Equals(same.InitialDistribution))
            return "mutation";

        return (InitialDistribution, same.InitialDistribution) is (FixedStart<T>(var start), FixedStart<T>(var otherStart))
            ? $"start: {Format(double.CreateChecked(start))} and {Format(double.CreateChecked(otherStart))}"
            : "start";
    }

    private T SampleInitialValue(IRandomNumberGenerator random)
    {
        return TrySampleInitialValue(random, out var value)
            ? value
            : throw new InvalidOperationException($"{Description} drew no valid start in {MaximumInitialDraws} attempts. {ValidValues}");
    }

    private bool TrySampleInitialValue(IRandomNumberGenerator random, out T value)
    {
        for (var draw = 0; draw < MaximumInitialDraws; draw++)
        {
            value = InitialDistribution.Sample(random);
            if (IsValidValue(value))
                return true;
        }

        value = T.Zero;
        return false;
    }
}

/// <summary>Starts every occurrence at the same value without consuming a random draw.</summary>
internal sealed record FixedStart<T>(T Value) : IDistribution<T>
{
    public T Sample(IRandomNumberGenerator random) => Value;

    public bool Equals(FixedStart<T>? other) => other is not null && ExactValueComparer<T>.Instance.Equals(Value, other.Value);

    public override int GetHashCode() => ExactValueComparer<T>.Instance.GetHashCode(Value);
}
