using HEAL.HeuristicLib.Numerics;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Provides the built-in functions and creates constants, parameters, variables and composed functions.</summary>
/// <remarks>Use these declarations in a search space. Write formulas with <see cref="ExpressionDraft"/>.</remarks>
public static class Symbols
{
    public static FunctionSymbol Addition { get; } = new BuiltInFunctionSymbol(BuiltInFunction.Addition, "+", Operation.Add);
    public static FunctionSymbol Subtraction { get; } = new BuiltInFunctionSymbol(BuiltInFunction.Subtraction, "-", Operation.Subtract);
    public static FunctionSymbol Multiplication { get; } = new BuiltInFunctionSymbol(BuiltInFunction.Multiplication, "*", Operation.Multiply);
    public static FunctionSymbol Division { get; } = new BuiltInFunctionSymbol(BuiltInFunction.Division, "/", Operation.Divide);
    public static FunctionSymbol Negation { get; } = new BuiltInFunctionSymbol(BuiltInFunction.Negation, "negate", Operation.Negate);
    public static FunctionSymbol Exponential { get; } = new BuiltInFunctionSymbol(BuiltInFunction.Exponential, "exp", Operation.Exp);
    public static FunctionSymbol Sine { get; } = new BuiltInFunctionSymbol(BuiltInFunction.Sine, "sin", Operation.Sin);
    public static FunctionSymbol Cosine { get; } = new BuiltInFunctionSymbol(BuiltInFunction.Cosine, "cos", Operation.Cos);
    public static FunctionSymbol Tangent { get; } = new BuiltInFunctionSymbol(BuiltInFunction.Tangent, "tan", Operation.Tan);
    public static FunctionSymbol HyperbolicTangent { get; } = new BuiltInFunctionSymbol(BuiltInFunction.HyperbolicTangent, "tanh", Operation.Tanh);
    public static FunctionSymbol Logarithm { get; } = new BuiltInFunctionSymbol(BuiltInFunction.Logarithm, "log", Operation.Log);
    public static FunctionSymbol SquareRoot { get; } = new BuiltInFunctionSymbol(BuiltInFunction.SquareRoot, "sqrt", Operation.Sqrt);
    public static FunctionSymbol Absolute { get; } = new BuiltInFunctionSymbol(BuiltInFunction.Absolute, "abs", Operation.Abs);
    public static FunctionSymbol Square { get; } = new BuiltInFunctionSymbol(BuiltInFunction.Square, "square", Operation.Square);
    public static FunctionSymbol Cube { get; } = new BuiltInFunctionSymbol(BuiltInFunction.Cube, "cube", Operation.Cube);
    public static FunctionSymbol CubeRoot { get; } = new BuiltInFunctionSymbol(BuiltInFunction.CubeRoot, "cbrt", Operation.CubeRoot);
    public static FunctionSymbol Power { get; } = new BuiltInFunctionSymbol(BuiltInFunction.Power, "pow", Operation.Power);
    public static FunctionSymbol Root { get; } = new BuiltInFunctionSymbol(BuiltInFunction.Root, "root", Operation.Root);
    public static FunctionSymbol AnalyticQuotient { get; } = new BuiltInFunctionSymbol(BuiltInFunction.AnalyticQuotient, "aq", Operation.AnalyticQuotient);
    public static FunctionSymbol Sigmoid { get; } = new SigmoidSymbol();

    // Defined after the functions in its formula, because static properties are initialized in this order.
    /// <summary>Gets the bell curve exp(-x²), a function like any other that <c>Define</c> composes.</summary>
    public static FunctionSymbol Gaussian { get; } = Define("gaussian", x => Exp(Negate(Square(x))));

    public static IReadOnlyList<FunctionSymbol> MinimalOperations { get; } =
        [Addition, Subtraction, Multiplication, Division];

    public static IReadOnlyList<FunctionSymbol> DefaultOperations { get; } =
        [Addition, Subtraction, Multiplication, Division, Exponential, Logarithm, SquareRoot, Square];

    /// <summary>Gets the basic, exponential, trigonometric and power functions.</summary>
    public static IReadOnlyList<FunctionSymbol> ExtendedOperations { get; } =
    [
        Addition, Subtraction, Multiplication, Division,
        Negation, Exponential, Logarithm, SquareRoot,
        Sine, Cosine, Tangent, HyperbolicTangent,
        Absolute, Square, Cube, CubeRoot,
        Power, Root, AnalyticQuotient,
        Sigmoid
    ];

    /// <summary>Returns whether <paramref name="name"/> without backticks means one of these functions in text.</summary>
    internal static bool IsReservedName(string name)
    {
        return ExtendedOperations.Any(function => string.Equals(function.Name, name, StringComparison.OrdinalIgnoreCase));
    }

    public static VariableSymbol Variable(IReadOnlyList<string> variables, IReadOnlyList<double>? selectionWeights = null) => new(variables, selectionWeights);

    /// <summary>Declares a fixed floating-point number.</summary>
    public static ConstantSymbol<double> Constant(double value, string? displayName = null) => new(value, displayName);

    /// <summary>Declares a fixed integer, which differs from the floating-point number of the same value.</summary>
    public static ConstantSymbol<int> Constant(int value, string? displayName = null) => new(value, displayName);

    /// <summary>Declares a fixed truth value. Expressions with one can be written and edited, but not yet evaluated.</summary>
    public static ConstantSymbol<bool> Constant(bool value, string? displayName = null) => new(value, displayName);

    /// <summary>Declares an unnamed number that starts uniformly between -1 and 1 and has no bounds.</summary>
    /// <param name="perturbation">The mutation of the number, or <see langword="null"/> for <see cref="NumericPerturbation.Default"/>.</param>
    public static ParameterSymbol<double> Parameter(NumericPerturbation? perturbation = null) =>
        Parameter(new UniformDoubleDistribution(-1.0, 1.0), perturbation: perturbation);

    /// <summary>Declares an unnamed number that starts at <paramref name="value"/> at every occurrence.</summary>
    /// <param name="value">The start, which must lie within the bounds.</param>
    /// <param name="minimum">The smallest allowed value, or <see langword="null"/> for no limit.</param>
    /// <param name="maximum">The largest allowed value, or <see langword="null"/> for no limit.</param>
    /// <param name="perturbation">The mutation of the number, or <see langword="null"/> for <see cref="NumericPerturbation.Default"/>.</param>
    public static ParameterSymbol<double> Parameter(double value, double? minimum = null, double? maximum = null, NumericPerturbation? perturbation = null) =>
        new(parameterName: null, new FixedStart<double>(value), minimum, maximum, perturbation ?? NumericPerturbation.Default);

    /// <summary>Declares an unnamed number whose starts are drawn from a distribution.</summary>
    /// <remarks>Draws outside the bounds are repeated.</remarks>
    /// <inheritdoc cref="Parameter(double, double?, double?, NumericPerturbation?)"/>
    public static ParameterSymbol<double> Parameter(IDistribution<double> initialDistribution, double? minimum = null, double? maximum = null, NumericPerturbation? perturbation = null) =>
        new(parameterName: null, initialDistribution, minimum, maximum, perturbation ?? NumericPerturbation.Default);

    /// <summary>Declares a number that all occurrences of <paramref name="name"/> in an expression share.</summary>
    /// <inheritdoc cref="Parameter(double, double?, double?, NumericPerturbation?)"/>
    public static ParameterSymbol<double> Parameter(string name, double value, double? minimum = null, double? maximum = null, NumericPerturbation? perturbation = null) =>
        new(RequireName(name), new FixedStart<double>(value), minimum, maximum, perturbation ?? NumericPerturbation.Default);

    /// <summary>Declares a number that all occurrences of <paramref name="name"/> in an expression share and that starts at a draw from a distribution.</summary>
    /// <inheritdoc cref="Parameter(IDistribution{double}, double?, double?, NumericPerturbation?)"/>
    public static ParameterSymbol<double> Parameter(string name, IDistribution<double> initialDistribution, double? minimum = null, double? maximum = null, NumericPerturbation? perturbation = null) =>
        new(RequireName(name), initialDistribution, minimum, maximum, perturbation ?? NumericPerturbation.Default);

    /// <summary>Declares an unnamed integer that starts at <paramref name="value"/> at every occurrence.</summary>
    /// <param name="value">The start, which must lie within the bounds. An integer literal makes the parameter an integer.</param>
    /// <param name="minimum">The smallest allowed value, which must be an integer, or <see langword="null"/> for no limit.</param>
    /// <param name="maximum">The largest allowed value, which must be an integer, or <see langword="null"/> for no limit.</param>
    public static ParameterSymbol<int> Parameter(int value, double? minimum = null, double? maximum = null) =>
        new(parameterName: null, new FixedStart<int>(value), ToIntegerBound(minimum, nameof(minimum)), ToIntegerBound(maximum, nameof(maximum)), perturbation: null);

    /// <summary>Declares an unnamed integer whose starts are drawn from a distribution.</summary>
    /// <remarks>Draws outside the bounds are repeated.</remarks>
    /// <inheritdoc cref="Parameter(int, double?, double?)"/>
    public static ParameterSymbol<int> Parameter(IDistribution<int> initialDistribution, int? minimum = null, int? maximum = null) =>
        new(parameterName: null, initialDistribution, minimum, maximum, perturbation: null);

    /// <summary>Declares an integer that all occurrences of <paramref name="name"/> in an expression share.</summary>
    /// <inheritdoc cref="Parameter(int, double?, double?)"/>
    public static ParameterSymbol<int> Parameter(string name, int value, double? minimum = null, double? maximum = null) =>
        new(RequireName(name), new FixedStart<int>(value), ToIntegerBound(minimum, nameof(minimum)), ToIntegerBound(maximum, nameof(maximum)), perturbation: null);

    /// <summary>Declares an integer that all occurrences of <paramref name="name"/> in an expression share and that starts at a draw from a distribution.</summary>
    /// <inheritdoc cref="Parameter(IDistribution{int}, int?, int?)"/>
    public static ParameterSymbol<int> Parameter(string name, IDistribution<int> initialDistribution, int? minimum = null, int? maximum = null) =>
        new(RequireName(name), initialDistribution, minimum, maximum, perturbation: null);

    /// <summary>Composes a function of one argument from other symbols.</summary>
    /// <param name="name">The name shown in text. It does not have to differ from the name of another function.</param>
    /// <param name="definition">
    /// Writes the formula. It runs once, and the result is captured. The formula may use its arguments, constants,
    /// parameters and other functions, but no variables: pass a variable as an argument.
    /// </param>
    /// <remarks>
    /// <para>
    /// The function stays one node of an expression. Each occurrence holds its own values for the parameters in the
    /// formula. Within the formula, uses of one parameter name share a value. To share a value between occurrences, pass
    /// a named parameter as an argument.
    /// </para>
    /// <para>An argument that the formula uses several times is computed several times.</para>
    /// </remarks>
    /// <exception cref="ArgumentException">The formula uses something that is not available within a definition, or its parameters conflict.</exception>
    public static FunctionSymbol Define(string name, Func<ExpressionDraft, ExpressionDraft> definition) =>
        Define(name, 1, arguments => definition(arguments[0]));

    /// <summary>Composes a function of two arguments from other symbols.</summary>
    /// <inheritdoc cref="Define(string, Func{ExpressionDraft, ExpressionDraft})"/>
    public static FunctionSymbol Define(string name, Func<ExpressionDraft, ExpressionDraft, ExpressionDraft> definition) =>
        Define(name, 2, arguments => definition(arguments[0], arguments[1]));

    /// <summary>Composes a function of three arguments from other symbols.</summary>
    /// <inheritdoc cref="Define(string, Func{ExpressionDraft, ExpressionDraft})"/>
    public static FunctionSymbol Define(string name, Func<ExpressionDraft, ExpressionDraft, ExpressionDraft, ExpressionDraft> definition) =>
        Define(name, 3, arguments => definition(arguments[0], arguments[1], arguments[2]));

    /// <summary>Composes a function of a positive number of arguments, which the definition receives in the order of the children.</summary>
    /// <inheritdoc cref="Define(string, Func{ExpressionDraft, ExpressionDraft})"/>
    public static FunctionSymbol Define(string name, int arity, Func<IReadOnlyList<ExpressionDraft>, ExpressionDraft> definition)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(arity);

        return DefinitionDraftBuilder.Define(name, arity, definition);
    }

    private static string RequireName(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return name;
    }

    /// <summary>Declares an integer that starts as close to zero as its bounds allow, for a draft that states its own start.</summary>
    internal static ParameterSymbol<int> DefaultInteger(string? name, double? minimum, double? maximum)
    {
        var low = ToIntegerBound(minimum, nameof(minimum));
        var high = ToIntegerBound(maximum, nameof(maximum));
        var start = Math.Min(Math.Max(0, low ?? 0), high ?? int.MaxValue);
        return new ParameterSymbol<int>(name, new FixedStart<int>(start), low, high, perturbation: null);
    }

    private static int? ToIntegerBound(double? bound, string parameterName)
    {
        if (bound is null)
            return null;
        if (!double.IsInteger(bound.Value) || bound < int.MinValue || bound > int.MaxValue)
            throw new ArgumentOutOfRangeException(parameterName, bound, "A bound of an integer parameter must be an integer in the range of Int32.");

        return (int)bound.Value;
    }
}
