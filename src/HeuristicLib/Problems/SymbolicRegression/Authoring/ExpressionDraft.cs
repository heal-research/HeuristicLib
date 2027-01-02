using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using HEAL.HeuristicLib.MachineLearning;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Writes a formula in C#, to be built into an <see cref="ExpressionTree"/>.</summary>
/// <remarks>
/// <para>
/// A draft can be used several times. Each use becomes an occurrence of its own, so an unnamed
/// <c>Parameter</c> gets an independent value at each. Give the parameter a name to share one value.
/// </para>
/// <para>
/// Write a named parameter once and reuse the draft. If the formula writes the name several times, the number type, the
/// bounds, the start and the declaration must be the same at every use.
/// </para>
/// <para>
/// Building without a search space uses the declarations of the draft. Building with a search space or a list of symbols
/// takes the matching declarations from there: a variable matches by name, a constant and a function by value, and a
/// parameter by its name and number type. Exactly one symbol must match. If several do, name the wanted declaration in
/// the draft. A search space must also contain the finished formula.
/// </para>
/// </remarks>
public abstract record ExpressionDraft
{
    /// <summary>Builds the expression.</summary>
    /// <param name="random">
    /// Initializes the parameters for which neither the draft nor the declaration gives a start. Without them, no random
    /// number generator is needed.
    /// </param>
    /// <exception cref="InvalidOperationException">
    /// The draft cannot be built, for example because it writes one parameter name in different ways.
    /// </exception>
    public ExpressionTree Build(IRandomNumberGenerator? random = null) => ExpressionDraftBuilder.Build(this, symbols: null, random);

    /// <summary>Builds a formula of a search space.</summary>
    /// <param name="searchSpace">Supplies the declarations and restricts the formula.</param>
    /// <param name="random"><inheritdoc cref="Build(IRandomNumberGenerator?)" path="/param[@name='random']"/></param>
    /// <exception cref="InvalidOperationException">
    /// The draft cannot be built, or the search space does not contain the formula. The message says what does not fit.
    /// </exception>
    public ExpressionTree Build(ExpressionTreeSearchSpace searchSpace, IRandomNumberGenerator? random = null)
    {
        var expression = ExpressionDraftBuilder.Build(this, searchSpace.Symbols, random);
        return searchSpace.Contains(expression) ? expression : throw new InvalidOperationException(searchSpace.DescribeMisfit(expression));
    }

    /// <inheritdoc cref="Build(IRandomNumberGenerator?)"/>
    public ExpressionTree Build(IReadOnlyList<Symbol> symbols, IRandomNumberGenerator? random = null)
    {
        return ExpressionDraftBuilder.Build(this, CheckSymbols(symbols), random);
    }

    /// <summary>Builds a formula of a search space, if the draft can be built and the search space contains the formula.</summary>
    public bool TryBuild(ExpressionTreeSearchSpace searchSpace, [NotNullWhen(true)] out ExpressionTree? expression, IRandomNumberGenerator? random = null)
    {
        if (ExpressionDraftBuilder.TryBuild(this, searchSpace.Symbols, random, out expression, out _) && searchSpace.Contains(expression))
            return true;

        expression = null;
        return false;
    }

    public bool TryBuild(IReadOnlyList<Symbol> symbols, [NotNullWhen(true)] out ExpressionTree? expression, IRandomNumberGenerator? random = null)
    {
        return ExpressionDraftBuilder.TryBuild(this, CheckSymbols(symbols), random, out expression, out _);
    }

    // The search space only checks the list. Symbols alone do not restrict how they are combined.
    private static ValueArray<Symbol> CheckSymbols(IReadOnlyList<Symbol> symbols) => new ExpressionTreeSearchSpace(int.MaxValue, int.MaxValue, symbols).Symbols;

    internal abstract ExpressionNode BuildNode(DraftBuilder builder);

    /// <summary>Takes one element along the first dimension of an array, such as <c>spectrum[3]</c> or <c>spectrum[^1]</c>.</summary>
    /// <remarks>An array with several dimensions gives a part of it: <c>image[3]</c> has the shape <c>[8]</c> if <c>image</c> has <c>[12, 8]</c>.</remarks>
    /// <param name="index">The position, which starts at 0. It must lie within the array, or compiling the formula fails.</param>
    public ExpressionDraft this[Index index] => Apply(Symbols.Element, index, this);

    /// <summary>Takes neighboring elements along the first dimension of an array, such as <c>spectrum[10..20]</c>.</summary>
    /// <param name="range">
    /// The first position and the one after the last. The segment must lie within the array and have at least one element, or
    /// compiling the formula fails.
    /// </param>
    public ExpressionDraft this[Range range] => Apply(Symbols.Segment, range, this);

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

    /// <summary>Writes a fixed number for each category of a column, such as the density of a material.</summary>
    /// <param name="by">The column, from the schema of a table.</param>
    /// <param name="values">The number for each category of the column, in any order.</param>
    /// <param name="displayName">The name shown in text, or <see langword="null"/> for one with the name of the column.</param>
    /// <exception cref="ArgumentException">
    /// The column lists no categories, or <paramref name="values"/> lacks one, names an unknown one or names one twice.
    /// </exception>
    public static ExpressionDraft Constant(ColumnSchema by, IReadOnlyList<(string Category, double Value)> values, string? displayName = null)
    {
        return Symbols.Constant(displayName ?? $"constant_by_{by.Name}", by, values).Call(Variable(by.Name));
    }

    /// <summary>Writes a declared constant.</summary>
    public static ExpressionDraft Constant<T>(ConstantSymbol<T> symbol)
        where T : struct, IEquatable<T>
    {
        return new ConstantDraft(symbol);
    }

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

    /// <summary>Writes an adjustable number for each category of a column. Every use of the draft has its own numbers.</summary>
    /// <remarks>It counts as two nodes, a function and the variable of the column.</remarks>
    /// <param name="by">The column, from the schema of a table.</param>
    /// <param name="start">The start of each number, or <see langword="null"/> to start as declared, by default drawn between -1 and 1.</param>
    /// <param name="minimum">The smallest allowed value, by the rule of <see cref="Parameter(double, double?, double?)"/>.</param>
    /// <param name="maximum">The largest allowed value, by the same rule.</param>
    /// <exception cref="ArgumentException">
    /// The column lists no categories, a start is outside the bounds, or there is no start although the bounds allow none
    /// between -1 and 1.
    /// </exception>
    public static ExpressionDraft Parameter(ColumnSchema by, double? start = null, double? minimum = null, double? maximum = null)
    {
        return CreateByCategory(name: null, by, RepeatStart(by, start), minimum, maximum);
    }

    /// <summary>Writes an adjustable number for each category of a column, each with its own start.</summary>
    /// <param name="by">The column, from the schema of a table.</param>
    /// <param name="start">The start for each category of the column, in any order.</param>
    /// <param name="minimum">The smallest allowed value, by the rule of <see cref="Parameter(double, double?, double?)"/>.</param>
    /// <param name="maximum">The largest allowed value, by the same rule.</param>
    /// <exception cref="ArgumentException">
    /// The column lists no categories, <paramref name="start"/> lacks one, names an unknown one or names one twice, or a start
    /// is outside the bounds.
    /// </exception>
    public static ExpressionDraft Parameter(
        ColumnSchema by, IReadOnlyList<(string Category, double Value)> start, double? minimum = null, double? maximum = null)
    {
        return CreateByCategory(name: null, by, Symbols.OrderByCategory(by, start, nameof(start)), minimum, maximum);
    }

    /// <summary>
    /// Writes an adjustable number for each category of a column. All uses of <paramref name="name"/> in the formula share the
    /// numbers, which are parameters of the expression with names such as <c>name[category]</c>.
    /// </summary>
    /// <inheritdoc cref="Parameter(ColumnSchema, double?, double?, double?)"/>
    public static ExpressionDraft Parameter(string name, ColumnSchema by, double? start = null, double? minimum = null, double? maximum = null)
    {
        return CreateByCategory(name, by, RepeatStart(by, start), minimum, maximum);
    }

    /// <summary>Does the same, but each number has its own start.</summary>
    /// <inheritdoc cref="Parameter(ColumnSchema, IReadOnlyList{ValueTuple{string, double}}, double?, double?)"/>
    public static ExpressionDraft Parameter(
        string name, ColumnSchema by, IReadOnlyList<(string Category, double Value)> start, double? minimum = null, double? maximum = null)
    {
        return CreateByCategory(name, by, Symbols.OrderByCategory(by, start, nameof(start)), minimum, maximum);
    }

    /// <summary>Writes a declared parameter.</summary>
    /// <param name="symbol">The declaration to use.</param>
    /// <param name="value">The start, or <see langword="null"/> to start as declared.</param>
    public static ExpressionDraft Parameter(ParameterSymbol<double> symbol, double? value = null) =>
        ParameterDraft.Create(symbol, value, isExplicit: true);

    /// <inheritdoc cref="Parameter(ParameterSymbol{double}, double?)"/>
    public static ExpressionDraft Parameter(ParameterSymbol<int> symbol, int? value = null) =>
        ParameterDraft.Create(symbol, value, isExplicit: true);

    private static ValueArray<double> RepeatStart(ColumnSchema by, double? start)
    {
        return start is double value ? Enumerable.Repeat(value, by.Categories.Count).ToValueArray() : [];
    }

    private static FunctionDraft CreateByCategory(string? name, ColumnSchema by, ValueArray<double> start, double? minimum, double? maximum)
    {
        // The functions give each number the name of its category. Until then, messages name the column.
        var each = Symbols.Parameter(by.Name, new UniformDoubleDistribution(-1.0, 1.0), minimum, maximum);
        var function = name is null ? Symbols.Parameter(by, each) : Symbols.Parameter(name, by, each);
        foreach (var (category, value) in by.Categories.Zip(start))
        {
            if (!each.IsValidValue(value))
                throw new ArgumentException($"The number of category '{category}' of column '{by.Name}' cannot start at {value.ToString(CultureInfo.InvariantCulture)}. {each.ValidValues}", nameof(start));
        }

        // A draw practically never hits a single allowed number.
        if (start.IsEmpty && (minimum >= 1.0 || maximum <= -1.0 || minimum >= maximum))
            throw new ArgumentException($"The numbers of column '{by.Name}' start at random between -1 and 1, which the bounds do not allow. Give them a start.", nameof(start));

        return new FunctionDraft(function, [Variable(by.Name)], start, IsExplicit: false);
    }

    /// <summary>Applies a function to its inputs, in the order of its children.</summary>
    public static ExpressionDraft Apply(FunctionSymbol symbol, params ReadOnlySpan<ExpressionDraft> children)
    {
        ThrowIfWrongChildCount(symbol, children);
        return new FunctionDraft(symbol, ValueArray.Create(children));
    }

    /// <summary>Writes an occurrence of a symbol that stores <paramref name="value"/>.</summary>
    public static ExpressionDraft Apply<TNodeValue>(Symbol<TNodeValue> symbol, TNodeValue value, params ReadOnlySpan<ExpressionDraft> children)
        where TNodeValue : IEquatable<TNodeValue>
    {
        ThrowIfWrongChildCount(symbol, children);
        symbol.ThrowIfInvalidValue(value);

        // Both ways to write a variable are the same draft.
        if (symbol is VariableSymbol variables && value is string name)
            return Variable(name, variables);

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

    /// <summary>Converts to a <see cref="double"/>. A Boolean value becomes 1 or 0.</summary>
    public static ExpressionDraft ToFloat64(ExpressionDraft child) => Apply(Symbols.ToFloat64, child);

    /// <summary>Converts to an <see cref="int"/> by removing the decimal places. A Boolean value becomes 1 or 0.</summary>
    /// <remarks>Evaluating it for NaN, infinity or a number outside the range fails.</remarks>
    public static ExpressionDraft ToInt32(ExpressionDraft child) => Apply(Symbols.ToInt32, child);

    /// <summary>Converts to a Boolean value, which is false only for zero.</summary>
    /// <remarks>Evaluating it for NaN or infinity fails.</remarks>
    public static ExpressionDraft ToBoolean(ExpressionDraft child) => Apply(Symbols.ToBoolean, child);

    /// <summary>Adds all elements of the array in one row. The sum has the type of the elements.</summary>
    public static ExpressionDraft Sum(ExpressionDraft child) => Apply(Symbols.Sum, child);

    /// <summary>Calculates the mean of all elements of the array in one row, which is a <see cref="double"/>.</summary>
    public static ExpressionDraft Mean(ExpressionDraft child) => Apply(Symbols.Mean, child);

    /// <summary>Calculates 1 / x.</summary>
    public static ExpressionDraft Reciprocal(ExpressionDraft child) => Apply(Symbols.Reciprocal, child);

    /// <summary>Gives -1, 0 or 1.</summary>
    public static ExpressionDraft Sign(ExpressionDraft child) => Apply(Symbols.Sign, child);

    /// <summary>Divides and rounds down.</summary>
    /// <remarks>A division by the integer 0 fails.</remarks>
    public static ExpressionDraft FloorDivide(ExpressionDraft dividend, ExpressionDraft divisor) => Apply(Symbols.FloorDivide, dividend, divisor);

    /// <summary>Calculates the remainder of <see cref="FloorDivide"/>, which has the sign of the divisor.</summary>
    /// <remarks>A division by the integer 0 fails.</remarks>
    public static ExpressionDraft Remainder(ExpressionDraft dividend, ExpressionDraft divisor) => Apply(Symbols.Remainder, dividend, divisor);

    /// <summary>Calculates the remainder with the sign of the dividend, like the operator % in C#.</summary>
    /// <remarks>A division by the integer 0 fails.</remarks>
    public static ExpressionDraft FMod(ExpressionDraft dividend, ExpressionDraft divisor) => Apply(Symbols.FMod, dividend, divisor);

    /// <summary>Gives the smaller of two values. <see cref="Min"/> reduces an array.</summary>
    public static ExpressionDraft Minimum(ExpressionDraft left, ExpressionDraft right) => Apply(Symbols.Minimum, left, right);

    /// <summary>Gives the larger of two values. <see cref="Max"/> reduces an array.</summary>
    public static ExpressionDraft Maximum(ExpressionDraft left, ExpressionDraft right) => Apply(Symbols.Maximum, left, right);

    /// <summary>Limits a value to the range from a minimum to a maximum.</summary>
    public static ExpressionDraft Clip(ExpressionDraft child, ExpressionDraft minimum, ExpressionDraft maximum) => Apply(Symbols.Clip, child, minimum, maximum);

    /// <summary>Calculates 2^x.</summary>
    public static ExpressionDraft Exp2(ExpressionDraft child) => Apply(Symbols.Exp2, child);

    /// <summary>Calculates exp(x) - 1, also accurately for x close to 0.</summary>
    public static ExpressionDraft Expm1(ExpressionDraft child) => Apply(Symbols.Expm1, child);

    /// <summary>Calculates the logarithm to base 2.</summary>
    public static ExpressionDraft Log2(ExpressionDraft child) => Apply(Symbols.Log2, child);

    /// <summary>Calculates the logarithm to base 10.</summary>
    public static ExpressionDraft Log10(ExpressionDraft child) => Apply(Symbols.Log10, child);

    /// <summary>Calculates log(1 + x), also accurately for x close to 0.</summary>
    public static ExpressionDraft Log1p(ExpressionDraft child) => Apply(Symbols.Log1p, child);

    /// <summary>Calculates log(exp(x) + exp(y)) without an overflow in between.</summary>
    public static ExpressionDraft LogAddExp(ExpressionDraft left, ExpressionDraft right) => Apply(Symbols.LogAddExp, left, right);

    /// <summary>Calculates log2(2^x + 2^y) without an overflow in between.</summary>
    public static ExpressionDraft LogAddExp2(ExpressionDraft left, ExpressionDraft right) => Apply(Symbols.LogAddExp2, left, right);

    /// <summary>Calculates the inverse sine.</summary>
    public static ExpressionDraft Asin(ExpressionDraft child) => Apply(Symbols.Asin, child);

    /// <summary>Calculates the inverse cosine.</summary>
    public static ExpressionDraft Acos(ExpressionDraft child) => Apply(Symbols.Acos, child);

    /// <summary>Calculates the inverse tangent.</summary>
    public static ExpressionDraft Atan(ExpressionDraft child) => Apply(Symbols.Atan, child);

    /// <summary>Calculates the angle of the point (x, y).</summary>
    public static ExpressionDraft Atan2(ExpressionDraft y, ExpressionDraft x) => Apply(Symbols.Atan2, y, x);

    /// <summary>Calculates the length sqrt(x² + y²).</summary>
    public static ExpressionDraft Hypot(ExpressionDraft left, ExpressionDraft right) => Apply(Symbols.Hypot, left, right);

    /// <summary>Converts an angle from radians to degrees.</summary>
    public static ExpressionDraft Degrees(ExpressionDraft child) => Apply(Symbols.Degrees, child);

    /// <summary>Converts an angle from degrees to radians.</summary>
    public static ExpressionDraft Radians(ExpressionDraft child) => Apply(Symbols.Radians, child);

    /// <summary>Calculates the hyperbolic sine.</summary>
    public static ExpressionDraft Sinh(ExpressionDraft child) => Apply(Symbols.Sinh, child);

    /// <summary>Calculates the hyperbolic cosine.</summary>
    public static ExpressionDraft Cosh(ExpressionDraft child) => Apply(Symbols.Cosh, child);

    /// <summary>Calculates the inverse hyperbolic sine.</summary>
    public static ExpressionDraft Asinh(ExpressionDraft child) => Apply(Symbols.Asinh, child);

    /// <summary>Calculates the inverse hyperbolic cosine.</summary>
    public static ExpressionDraft Acosh(ExpressionDraft child) => Apply(Symbols.Acosh, child);

    /// <summary>Calculates the inverse hyperbolic tangent.</summary>
    public static ExpressionDraft Atanh(ExpressionDraft child) => Apply(Symbols.Atanh, child);

    /// <summary>Rounds down.</summary>
    public static ExpressionDraft Floor(ExpressionDraft child) => Apply(Symbols.Floor, child);

    /// <summary>Rounds up.</summary>
    public static ExpressionDraft Ceil(ExpressionDraft child) => Apply(Symbols.Ceil, child);

    /// <summary>Rounds towards zero.</summary>
    public static ExpressionDraft Trunc(ExpressionDraft child) => Apply(Symbols.Trunc, child);

    /// <summary>Rounds to the nearest integer, and to the even one if two are equally close.</summary>
    public static ExpressionDraft Round(ExpressionDraft child) => Apply(Symbols.Round, child);

    /// <summary>Multiplies all elements of the array in one row. The product has the type of the elements.</summary>
    public static ExpressionDraft Prod(ExpressionDraft child) => Apply(Symbols.Prod, child);

    /// <summary>Gives the smallest element of the array in one row. <see cref="Minimum"/> compares two values.</summary>
    public static ExpressionDraft Min(ExpressionDraft child) => Apply(Symbols.Min, child);

    /// <summary>Gives the largest element of the array in one row. <see cref="Maximum"/> compares two values.</summary>
    public static ExpressionDraft Max(ExpressionDraft child) => Apply(Symbols.Max, child);

    /// <summary>Calculates the standard deviation of all elements of the array in one row, which divides by their number.</summary>
    public static ExpressionDraft Std(ExpressionDraft child) => Apply(Symbols.Std, child);

    /// <summary>Calculates the variance of all elements of the array in one row, which divides by their number.</summary>
    public static ExpressionDraft Var(ExpressionDraft child) => Apply(Symbols.Var, child);

    /// <summary>Gives the position of the first smallest element of the array in one row, as an <see cref="int"/>.</summary>
    /// <remarks>Positions start at 0 and count the elements in row-major order.</remarks>
    public static ExpressionDraft ArgMin(ExpressionDraft child) => Apply(Symbols.ArgMin, child);

    /// <summary>Gives the position of the first largest element of the array in one row, as an <see cref="int"/>.</summary>
    /// <remarks>Positions start at 0 and count the elements in row-major order.</remarks>
    public static ExpressionDraft ArgMax(ExpressionDraft child) => Apply(Symbols.ArgMax, child);

    /// <summary>Calculates the root of the sum of all squared elements of the array in one row.</summary>
    public static ExpressionDraft Norm(ExpressionDraft child) => Apply(Symbols.Norm, child);

    /// <summary>Adds the products of two vectors of the same length.</summary>
    public static ExpressionDraft Dot(ExpressionDraft left, ExpressionDraft right) => Apply(Symbols.Dot, left, right);

    /// <summary>Tests whether at least one element of the Boolean array in one row is true.</summary>
    public static ExpressionDraft Any(ExpressionDraft child) => Apply(Symbols.Any, child);

    /// <summary>Tests whether all elements of the Boolean array in one row are true.</summary>
    public static ExpressionDraft All(ExpressionDraft child) => Apply(Symbols.All, child);

    /// <summary>Tests whether two numbers or two Boolean values are equal when the formula is evaluated.</summary>
    /// <remarks>The operators == and != have another meaning: they tell whether two drafts are the same formula.</remarks>
    public static ExpressionDraft Equal(ExpressionDraft left, ExpressionDraft right) => Apply(Symbols.Equal, left, right);

    /// <summary>Tests whether two numbers or two Boolean values differ when the formula is evaluated.</summary>
    /// <remarks>The operators == and != have another meaning: they tell whether two drafts are the same formula.</remarks>
    public static ExpressionDraft NotEqual(ExpressionDraft left, ExpressionDraft right) => Apply(Symbols.NotEqual, left, right);

    /// <summary>Tests whether the left number is less than the right one.</summary>
    public static ExpressionDraft Less(ExpressionDraft left, ExpressionDraft right) => Apply(Symbols.Less, left, right);

    /// <summary>Tests whether the left number is at most the right one.</summary>
    public static ExpressionDraft LessEqual(ExpressionDraft left, ExpressionDraft right) => Apply(Symbols.LessEqual, left, right);

    /// <summary>Tests whether the left number is greater than the right one.</summary>
    public static ExpressionDraft Greater(ExpressionDraft left, ExpressionDraft right) => Apply(Symbols.Greater, left, right);

    /// <summary>Tests whether the left number is at least the right one.</summary>
    public static ExpressionDraft GreaterEqual(ExpressionDraft left, ExpressionDraft right) => Apply(Symbols.GreaterEqual, left, right);

    /// <summary>Tests whether both Boolean values are true.</summary>
    public static ExpressionDraft And(ExpressionDraft left, ExpressionDraft right) => Apply(Symbols.And, left, right);

    /// <summary>Tests whether at least one of two Boolean values is true.</summary>
    public static ExpressionDraft Or(ExpressionDraft left, ExpressionDraft right) => Apply(Symbols.Or, left, right);

    /// <summary>Tests whether exactly one of two Boolean values is true.</summary>
    public static ExpressionDraft Xor(ExpressionDraft left, ExpressionDraft right) => Apply(Symbols.Xor, left, right);

    /// <summary>Gives the opposite of a Boolean value.</summary>
    public static ExpressionDraft Not(ExpressionDraft child) => Apply(Symbols.Not, child);

    /// <summary>Tests whether the number is neither NaN nor infinite.</summary>
    public static ExpressionDraft IsFinite(ExpressionDraft child) => Apply(Symbols.IsFinite, child);

    /// <summary>Tests whether the number is NaN.</summary>
    public static ExpressionDraft IsNaN(ExpressionDraft child) => Apply(Symbols.IsNaN, child);

    /// <summary>Tests whether the number is positive or negative infinity.</summary>
    public static ExpressionDraft IsInfinity(ExpressionDraft child) => Apply(Symbols.IsInfinity, child);

    /// <summary>Selects <paramref name="whenTrue"/> where the condition is true, and <paramref name="whenFalse"/> elsewhere, element by element.</summary>
    /// <remarks>It calculates both values and selects afterwards.</remarks>
    public static ExpressionDraft Where(ExpressionDraft condition, ExpressionDraft whenTrue, ExpressionDraft whenFalse) => Apply(Symbols.Where, condition, whenTrue, whenFalse);

    /// <summary>
    /// Calculates <paramref name="whenTrue"/> for the rows where the condition is true, and <paramref name="whenFalse"/> for
    /// the others.
    /// </summary>
    /// <remarks>
    /// It calculates only the selected value of each row, so <c>If(x > 0, Log(x), 0.0)</c> takes no logarithm of a negative
    /// number. The condition is one Boolean value per row.
    /// </remarks>
    public static ExpressionDraft If(ExpressionDraft condition, ExpressionDraft whenTrue, ExpressionDraft whenFalse) =>
        Apply(Symbols.If, condition, whenTrue, whenFalse);

    /// <summary>Calculates for each row the value that belongs to its category.</summary>
    /// <param name="category">The category, such as the variable of a category column.</param>
    /// <param name="values">
    /// The value for each category. All categories of the column must have one, or compiling the formula fails.
    /// </param>
    /// <remarks>
    /// Each value is one number or one Boolean value per row. It is calculated only for the rows that need it, as in
    /// <see cref="If"/>.
    /// </remarks>
    /// <exception cref="ArgumentException">There is no category, or one is empty or has several values.</exception>
    public static ExpressionDraft Switch(ExpressionDraft category, params IReadOnlyList<(string Category, ExpressionDraft Value)> values)
    {
        return Apply(Symbols.Switch([.. values.Select(entry => entry.Category)]), [category, .. values.Select(entry => entry.Value)]);
    }

    /// <summary>Calculates for each row the value that belongs to its category, and <paramref name="otherwise"/> for all other categories.</summary>
    /// <param name="category">The category, such as the variable of a category column.</param>
    /// <param name="values">The value for some categories.</param>
    /// <param name="otherwise">
    /// The value for the other categories that the schema of the table lists. With it, a category in <paramref name="values"/>
    /// that the column does not have is no error, even if it is a spelling mistake. Its value is never chosen.
    /// </param>
    /// <inheritdoc cref="Switch(ExpressionDraft, IReadOnlyList{ValueTuple{string, ExpressionDraft}})"/>
    public static ExpressionDraft Switch(
        ExpressionDraft category, IReadOnlyList<(string Category, ExpressionDraft Value)> values, ExpressionDraft otherwise)
    {
        var symbol = Symbols.Switch([.. values.Select(entry => entry.Category)], hasOtherwise: true);
        return Apply(symbol, [category, .. values.Select(entry => entry.Value), otherwise]);
    }

    public static ExpressionDraft operator +(ExpressionDraft left, ExpressionDraft right) => Add(left, right);
    public static ExpressionDraft operator -(ExpressionDraft left, ExpressionDraft right) => Subtract(left, right);
    public static ExpressionDraft operator *(ExpressionDraft left, ExpressionDraft right) => Multiply(left, right);
    public static ExpressionDraft operator /(ExpressionDraft left, ExpressionDraft right) => Divide(left, right);
    public static ExpressionDraft operator <(ExpressionDraft left, ExpressionDraft right) => Less(left, right);
    public static ExpressionDraft operator <=(ExpressionDraft left, ExpressionDraft right) => LessEqual(left, right);
    public static ExpressionDraft operator >(ExpressionDraft left, ExpressionDraft right) => Greater(left, right);
    public static ExpressionDraft operator >=(ExpressionDraft left, ExpressionDraft right) => GreaterEqual(left, right);
    public static ExpressionDraft operator &(ExpressionDraft left, ExpressionDraft right) => And(left, right);
    public static ExpressionDraft operator |(ExpressionDraft left, ExpressionDraft right) => Or(left, right);
    public static ExpressionDraft operator ^(ExpressionDraft left, ExpressionDraft right) => Xor(left, right);
    public static ExpressionDraft operator !(ExpressionDraft child) => Not(child);
}

internal sealed record VariableDraft(string Name, VariableSymbol? Symbol) : ExpressionDraft
{
    internal override ExpressionNode BuildNode(DraftBuilder builder) => builder.BuildVariable(this);
}

internal sealed record ConstantDraft(ConstantSymbol Symbol) : ExpressionDraft
{
    internal override ExpressionNode BuildNode(DraftBuilder builder) => builder.BuildConstant(this);
}

/// <param name="Symbol">The declaration, which describes the wanted one unless it is explicit.</param>
/// <param name="Start">The start the formula gives, or <see langword="null"/> to initialize as declared.</param>
/// <param name="IsExplicit">Whether exactly this declaration is wanted.</param>
internal sealed record ParameterDraft(ParameterSymbol Symbol, double? Start, bool IsExplicit) : ExpressionDraft
{
    internal bool HasBounds => Symbol.LowerBound is not null || Symbol.UpperBound is not null;

    /// <summary>Whether a declaration is one that the draft describes.</summary>
    internal bool Accepts(ParameterSymbol declaration)
    {
        if (IsExplicit)
            return declaration.Equals(Symbol);

        return declaration.IsInteger == Symbol.IsInteger
            && string.Equals(declaration.ParameterName, Symbol.ParameterName, StringComparison.Ordinal)
            && (!HasBounds || declaration.HasSameBounds(Symbol));
    }

    internal static ParameterDraft Create(ParameterSymbol symbol, double? start, bool isExplicit = false)
    {
        return start is double value && symbol.FindStartProblem(value) is string problem
            ? throw new ArgumentException(problem, nameof(start))
            : new ParameterDraft(symbol, start, isExplicit);
    }

    public bool Equals(ParameterDraft? other)
    {
        return other is not null
            && IsExplicit == other.IsExplicit
            && Symbol.Equals(other.Symbol)
            && ExactValueComparer<double?>.Instance.Equals(Start, other.Start);
    }

    public override int GetHashCode() => HashCode.Combine(Symbol, ExactValueComparer<double?>.Instance.GetHashCode(Start), IsExplicit);

    /// <summary>Returns a sentence that names what distinguishes two uses of a name that are written differently.</summary>
    internal static string DescribeDifference(string name, ExpressionDraft first, ExpressionDraft second)
    {
        return first is ParameterDraft parameter && second is ParameterDraft other
            ? parameter.DescribeDifference(other)
            : $"The functions that share the parameter '{name}' differ, for example in their formula or their list of categories.";
    }

    private string DescribeDifference(ParameterDraft other)
    {
        if (IsExplicit != other.IsExplicit)
            return $"Only some uses of the parameter '{Symbol.ParameterName}' state its declaration.";
        if (!Symbol.Equals(other.Symbol))
            return Symbol.DescribeDifference(other.Symbol);

        return $"The uses of the parameter '{Symbol.ParameterName}' differ in their start: {FormatStart()} and {other.FormatStart()}.";
    }

    internal override ExpressionNode BuildNode(DraftBuilder builder) => builder.BuildParameter(this);

    private string FormatStart() => Start is double start ? start.ToString(CultureInfo.InvariantCulture) : "as declared";
}

/// <param name="Symbol">The function, which describes the wanted one unless it is explicit.</param>
/// <param name="Inputs">The inputs.</param>
/// <param name="LocalValues">A start for each parameter inside the function, or nothing to start as the function says.</param>
/// <param name="IsExplicit">Whether exactly this function is wanted.</param>
internal sealed record FunctionDraft(
    FunctionSymbol Symbol, ValueArray<ExpressionDraft> Inputs, ValueArray<double> LocalValues = default, bool IsExplicit = true) : ExpressionDraft
{
    /// <summary>
    /// Whether a function is one that the draft describes, which calculates the same. Without bounds, it fits to parameters
    /// with any bounds.
    /// </summary>
    internal bool Accepts(FunctionSymbol function)
    {
        if (IsExplicit || function is not DefinedFunctionSymbol known || Symbol is not DefinedFunctionSymbol wanted)
            return function.Equals(Symbol);

        return string.Equals(known.Name, wanted.Name, StringComparison.Ordinal)
            && known.Arity == wanted.Arity
            && known.SharedDeclarations.IsEmpty == wanted.SharedDeclarations.IsEmpty
            && known.Body.Length == wanted.Body.Length
            && known.Body.ListPreOrder().Zip(wanted.Body.ListPreOrder()).All(pair => IsSameOrAccepted(pair.First.Symbol, pair.Second.Symbol));
    }

    private static bool IsSameOrAccepted(Symbol known, Symbol wanted)
    {
        return known is ParameterSymbol declaration && wanted is ParameterSymbol parameter
            ? new ParameterDraft(parameter, Start: null, IsExplicit: false).Accepts(declaration)
            : known.Equals(wanted);
    }

    /// <summary>Returns why the parameters inside a function cannot start as the draft says, or <see langword="null"/>.</summary>
    internal string? FindStartProblem(FunctionSymbol function)
    {
        var problem = function.LocalParameters.Zip(LocalValues, (parameter, start) => parameter.Declaration.FindStartProblem(start)).OfType<string>().FirstOrDefault();
        return problem is null ? null : $"'{function.Name}' needs another start. {problem}";
    }

    public bool Equals(FunctionDraft? other)
    {
        return other is not null
            && IsExplicit == other.IsExplicit
            && Symbol.Equals(other.Symbol)
            && Inputs.Equals(other.Inputs)
            && LocalValues.SequenceEqual(other.LocalValues, ExactValueComparer<double>.Instance);
    }

    public override int GetHashCode() => HashCode.Combine(Symbol, Inputs, IsExplicit);

    internal override ExpressionNode BuildNode(DraftBuilder builder) => builder.BuildFunction(this);
}

/// <summary>A symbol that stores a value at each occurrence, whose type does not matter here.</summary>
internal abstract record ValueDraft(ValueArray<ExpressionDraft> Inputs) : ExpressionDraft
{
    /// <summary>Creates an occurrence with other children than the inputs.</summary>
    internal abstract ExpressionNode CreateOccurrence(ImmutableArray<ExpressionNode> children);
}

internal sealed record ValueDraft<TNodeValue>(Symbol<TNodeValue> Symbol, TNodeValue Value, ValueArray<ExpressionDraft> Inputs) : ValueDraft(Inputs)
    where TNodeValue : IEquatable<TNodeValue>
{
    internal override ExpressionNode CreateOccurrence(ImmutableArray<ExpressionNode> children) => Symbol.CreateNode(Value, children);

    internal override ExpressionNode BuildNode(DraftBuilder builder) => builder.BuildValue(this);
}

/// <summary>An argument of a function being defined.</summary>
/// <param name="Definition">The definition, because another one cannot use the argument.</param>
/// <param name="Index">The position of the argument.</param>
internal sealed record ArgumentDraft(DefinitionDraftBuilder Definition, int Index) : ExpressionDraft
{
    internal override ExpressionNode BuildNode(DraftBuilder builder) => builder.BuildArgument(this);
}
