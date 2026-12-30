using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Writes a formula in C#, to be built into an <see cref="ExpressionTree"/>.</summary>
/// <remarks>
/// <para>
/// A draft can be used several times. Each use becomes an occurrence of its own, so an unnamed
/// <c>Parameter</c> gets an independent value at each. Give the parameter a name to share one value.
/// </para>
/// <para>
/// Building without a search space uses the declarations of the draft. Building with a search space or a list of symbols
/// takes the matching declarations from there: a variable matches by name, a constant and a function by value, and a
/// parameter by its name and number type. Exactly one symbol must match. If several do, name the wanted declaration in
/// the draft.
/// </para>
/// </remarks>
public abstract record ExpressionDraft
{
    /// <summary>Builds the expression.</summary>
    /// <param name="random">
    /// Initializes the parameters for which neither the draft nor the declaration gives a start. Without them, no random
    /// number generator is needed.
    /// </param>
    /// <exception cref="InvalidOperationException">The draft cannot be built, for example because uses of one name conflict.</exception>
    public ExpressionTree Build(IRandomNumberGenerator? random = null) => ExpressionBinder.Bind(this, symbols: null, random);

    /// <inheritdoc cref="Build(IRandomNumberGenerator?)"/>
    public ExpressionTree Build(ExpressionTreeSearchSpace searchSpace, IRandomNumberGenerator? random = null) => ExpressionBinder.Bind(this, searchSpace.Symbols, random);

    /// <inheritdoc cref="Build(IRandomNumberGenerator?)"/>
    public ExpressionTree Build(IReadOnlyList<Symbol> symbols, IRandomNumberGenerator? random = null)
    {
        return Build(new ExpressionTreeSearchSpace(int.MaxValue, int.MaxValue, symbols), random);
    }

    public bool TryBuild(ExpressionTreeSearchSpace searchSpace, [NotNullWhen(true)] out ExpressionTree? expression, IRandomNumberGenerator? random = null)
    {
        try
        {
            expression = Build(searchSpace, random);
            return true;
        }
        catch (InvalidOperationException)
        {
            expression = null;
            return false;
        }
    }

    public bool TryBuild(IReadOnlyList<Symbol> symbols, [NotNullWhen(true)] out ExpressionTree? expression, IRandomNumberGenerator? random = null)
    {
        try
        {
            expression = Build(symbols, random);
            return true;
        }
        catch (InvalidOperationException)
        {
            expression = null;
            return false;
        }
    }

    /// <summary>Gets the drafts of the inputs, in order.</summary>
    internal virtual ValueArray<ExpressionDraft> Children => [];

    internal abstract ExpressionNode BuildNode(ExpressionBinder binder);

    /// <summary>Reads an input column.</summary>
    /// <param name="name">The name of the column.</param>
    /// <param name="variableSymbol">The declaration to use, or <see langword="null"/> for the only one that has the variable.</param>
    public static ExpressionDraft Variable(string name, VariableSymbol? variableSymbol = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Variable name must not be empty.", nameof(name));
        if (variableSymbol is not null && !variableSymbol.Variables.Contains(name, StringComparer.Ordinal))
            throw new ArgumentException($"Variable symbol does not allow variable '{name}'.", nameof(variableSymbol));

        return new VariableDraft(name, variableSymbol);
    }

    /// <summary>Writes a fixed floating-point number.</summary>
    public static ExpressionDraft Constant(double value, string? displayName = null) => Constant(Symbols.Constant(value, displayName));

    /// <summary>Writes a fixed integer, which differs from the floating-point number of the same value.</summary>
    public static ExpressionDraft Constant(int value, string? displayName = null) => Constant(Symbols.Constant(value, displayName));

    /// <summary>Writes a fixed truth value.</summary>
    public static ExpressionDraft Constant(bool value, string? displayName = null) => Constant(Symbols.Constant(value, displayName));

    /// <summary>Writes a declared constant.</summary>
    public static ExpressionDraft Constant<T>(ConstantSymbol<T> symbol)
        where T : struct =>
        new ConstantDraft(symbol);

    /// <summary>Writes an adjustable number that starts at <paramref name="value"/>. Every use of the draft has its own value.</summary>
    /// <param name="value">The start, which must lie within the bounds.</param>
    /// <param name="minimum">
    /// The smallest allowed value, or <see langword="null"/> for none. Without any bound, the matching declaration of the
    /// search space supplies both. With one bound, both must equal those of the declaration.
    /// </param>
    /// <param name="maximum">The largest allowed value, or <see langword="null"/> for none, by the rule of <paramref name="minimum"/>.</param>
    public static ExpressionDraft Parameter(double value, double? minimum = null, double? maximum = null) =>
        ParameterDraft.Create(Symbols.Parameter().WithBounds(minimum, maximum), value);

    /// <summary>Writes an adjustable integer that starts at <paramref name="value"/>. Every use of the draft has its own value.</summary>
    /// <remarks>Fitting leaves an integer unchanged. Write <c>2.0</c> instead of <c>2</c> for a number to be fitted.</remarks>
    /// <inheritdoc cref="Parameter(double, double?, double?)"/>
    public static ExpressionDraft Parameter(int value, double? minimum = null, double? maximum = null) =>
        ParameterDraft.Create(Symbols.DefaultInteger(name: null, minimum, maximum), value);

    /// <summary>Writes an adjustable number that all uses of <paramref name="name"/> in the formula share.</summary>
    /// <inheritdoc cref="Parameter(double, double?, double?)"/>
    public static ExpressionDraft Parameter(string name, double value, double? minimum = null, double? maximum = null) =>
        ParameterDraft.Create(Symbols.Parameter(name, new UniformDoubleDistribution(-1.0, 1.0), minimum, maximum), value);

    /// <summary>Writes an adjustable integer that all uses of <paramref name="name"/> in the formula share.</summary>
    /// <inheritdoc cref="Parameter(int, double?, double?)"/>
    public static ExpressionDraft Parameter(string name, int value, double? minimum = null, double? maximum = null) =>
        ParameterDraft.Create(Symbols.DefaultInteger(name, minimum, maximum), value);

    /// <summary>Writes a declared parameter.</summary>
    /// <param name="symbol">The declaration to use.</param>
    /// <param name="value">The start, or <see langword="null"/> to start as declared.</param>
    public static ExpressionDraft Parameter(ParameterSymbol<double> symbol, double? value = null) =>
        ParameterDraft.Create(symbol, value, isExplicit: true);

    /// <inheritdoc cref="Parameter(ParameterSymbol{double}, double?)"/>
    public static ExpressionDraft Parameter(ParameterSymbol<int> symbol, int? value = null) =>
        ParameterDraft.Create(symbol, value, isExplicit: true);

    /// <summary>Applies a function to its inputs, in the order of its children.</summary>
    public static ExpressionDraft Apply(FunctionSymbol symbol, params ReadOnlySpan<ExpressionDraft> children)
    {
        ThrowIfWrongChildCount(symbol, children);
        return new FunctionDraft(symbol, ValueArray.Create(children));
    }

    /// <summary>Writes an occurrence of a symbol that stores <paramref name="value"/>.</summary>
    public static ExpressionDraft Apply<TNodeValue>(Symbol<TNodeValue> symbol, TNodeValue value, params ReadOnlySpan<ExpressionDraft> children)
    {
        ThrowIfWrongChildCount(symbol, children);
        symbol.ThrowIfInvalidValue(value);
        return new ValueDraft<TNodeValue>(symbol, value, ValueArray.Create(children));
    }

    private static void ThrowIfWrongChildCount(Symbol symbol, ReadOnlySpan<ExpressionDraft> children)
    {
        if (children.Length != symbol.Arity)
            throw new ArgumentException($"Symbol '{symbol.Name}' requires {symbol.Arity} children but received {children.Length}.", nameof(children));
    }

    public static ExpressionDraft Add(ExpressionDraft left, ExpressionDraft right) => Apply(Symbols.Addition, left, right);
    public static ExpressionDraft Subtract(ExpressionDraft left, ExpressionDraft right) => Apply(Symbols.Subtraction, left, right);
    public static ExpressionDraft Multiply(ExpressionDraft left, ExpressionDraft right) => Apply(Symbols.Multiplication, left, right);
    public static ExpressionDraft Divide(ExpressionDraft left, ExpressionDraft right) => Apply(Symbols.Division, left, right);
    public static ExpressionDraft Negate(ExpressionDraft child) => Apply(Symbols.Negation, child);
    public static ExpressionDraft Exp(ExpressionDraft child) => Apply(Symbols.Exponential, child);
    public static ExpressionDraft Sin(ExpressionDraft child) => Apply(Symbols.Sine, child);
    public static ExpressionDraft Cos(ExpressionDraft child) => Apply(Symbols.Cosine, child);
    public static ExpressionDraft Tan(ExpressionDraft child) => Apply(Symbols.Tangent, child);
    public static ExpressionDraft Tanh(ExpressionDraft child) => Apply(Symbols.HyperbolicTangent, child);
    public static ExpressionDraft Log(ExpressionDraft child) => Apply(Symbols.Logarithm, child);
    public static ExpressionDraft Sqrt(ExpressionDraft child) => Apply(Symbols.SquareRoot, child);
    public static ExpressionDraft Abs(ExpressionDraft child) => Apply(Symbols.Absolute, child);
    public static ExpressionDraft Square(ExpressionDraft child) => Apply(Symbols.Square, child);
    public static ExpressionDraft Cube(ExpressionDraft child) => Apply(Symbols.Cube, child);
    public static ExpressionDraft CubeRoot(ExpressionDraft child) => Apply(Symbols.CubeRoot, child);
    public static ExpressionDraft Power(ExpressionDraft value, ExpressionDraft exponent) => Apply(Symbols.Power, value, exponent);
    public static ExpressionDraft Root(ExpressionDraft value, ExpressionDraft degree) => Apply(Symbols.Root, value, degree);
    public static ExpressionDraft AnalyticQuotient(ExpressionDraft numerator, ExpressionDraft denominator) => Apply(Symbols.AnalyticQuotient, numerator, denominator);
    public static ExpressionDraft Sigmoid(ExpressionDraft child) => Apply(Symbols.Sigmoid, child);

    public static ExpressionDraft operator +(ExpressionDraft left, ExpressionDraft right) => Add(left, right);
    public static ExpressionDraft operator -(ExpressionDraft left, ExpressionDraft right) => Subtract(left, right);
    public static ExpressionDraft operator *(ExpressionDraft left, ExpressionDraft right) => Multiply(left, right);
    public static ExpressionDraft operator /(ExpressionDraft left, ExpressionDraft right) => Divide(left, right);
}

internal sealed record VariableDraft(string Name, VariableSymbol? Symbol) : ExpressionDraft
{
    internal override ExpressionNode BuildNode(ExpressionBinder binder) => binder.BuildVariable(this);
}

internal sealed record ConstantDraft(Symbol Symbol) : ExpressionDraft
{
    internal override ExpressionNode BuildNode(ExpressionBinder binder) => new TerminalNode(binder.Resolve(Symbol, Symbol.Name));
}

/// <param name="Symbol">The declaration, which describes the wanted one unless it is explicit.</param>
/// <param name="Start">The start the formula gives, or <see langword="null"/> to initialize as declared.</param>
/// <param name="IsExplicit">Whether exactly this declaration is wanted.</param>
internal sealed record ParameterDraft(IParameterSymbol Symbol, double? Start, bool IsExplicit) : ExpressionDraft
{
    internal bool HasBounds => Symbol.Minimum is not null || Symbol.Maximum is not null;

    internal static ParameterDraft Create(IParameterSymbol symbol, double? start, bool isExplicit = false)
    {
        if (start is double value && !symbol.IsValidNumber(value))
            throw new ArgumentException($"{symbol.Description} cannot start at {value.ToString(CultureInfo.InvariantCulture)}. {symbol.ValidValues}", nameof(start));

        return new ParameterDraft(symbol, start, isExplicit);
    }

    internal override ExpressionNode BuildNode(ExpressionBinder binder) => binder.BuildParameter(this);
}

// Without values, the parameters inside the function start as its formula says.
internal sealed record FunctionDraft(FunctionSymbol Symbol, ValueArray<ExpressionDraft> Inputs, ValueArray<double> LocalValues = default) : ExpressionDraft
{
    internal override ValueArray<ExpressionDraft> Children => Inputs;

    internal override ExpressionNode BuildNode(ExpressionBinder binder) => binder.BuildFunction(this);
}

internal sealed record ValueDraft<TNodeValue>(Symbol<TNodeValue> Symbol, TNodeValue Value, ValueArray<ExpressionDraft> Inputs) : ExpressionDraft
{
    internal override ValueArray<ExpressionDraft> Children => Inputs;

    internal override ExpressionNode BuildNode(ExpressionBinder binder) => binder.BuildValue(this);
}

/// <summary>An argument of a function being defined.</summary>
/// <param name="Owner">Identifies the definition, because another definition cannot use the argument.</param>
/// <param name="Index">The position of the argument.</param>
internal sealed record ArgumentDraft(object Owner, int Index) : ExpressionDraft
{
    internal override ExpressionNode BuildNode(ExpressionBinder binder) => binder.BuildArgument(this);
}
