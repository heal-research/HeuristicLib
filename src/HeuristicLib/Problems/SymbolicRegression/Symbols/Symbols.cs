using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Numerics;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Provides the built-in functions and creates constants, parameters, variables and composed functions.</summary>
/// <remarks>Use these declarations in a search space. Write formulas with <see cref="ExpressionDraft"/>.</remarks>
public static class Symbols
{
    public static FunctionSymbol Addition { get; } = new BuiltInFunctionSymbol(Operation.Add);
    public static FunctionSymbol Subtraction { get; } = new BuiltInFunctionSymbol(Operation.Subtract);
    public static FunctionSymbol Multiplication { get; } = new BuiltInFunctionSymbol(Operation.Multiply);
    public static FunctionSymbol Division { get; } = new BuiltInFunctionSymbol(Operation.Divide);
    public static FunctionSymbol Negation { get; } = new BuiltInFunctionSymbol(Operation.Negate);
    public static FunctionSymbol Exponential { get; } = new BuiltInFunctionSymbol(Operation.Exp);
    public static FunctionSymbol Sine { get; } = new BuiltInFunctionSymbol(Operation.Sin);
    public static FunctionSymbol Cosine { get; } = new BuiltInFunctionSymbol(Operation.Cos);
    public static FunctionSymbol Tangent { get; } = new BuiltInFunctionSymbol(Operation.Tan);
    public static FunctionSymbol HyperbolicTangent { get; } = new BuiltInFunctionSymbol(Operation.Tanh);
    public static FunctionSymbol Logarithm { get; } = new BuiltInFunctionSymbol(Operation.Log);
    public static FunctionSymbol SquareRoot { get; } = new BuiltInFunctionSymbol(Operation.Sqrt);
    public static FunctionSymbol Absolute { get; } = new BuiltInFunctionSymbol(Operation.Abs);
    public static FunctionSymbol Square { get; } = new BuiltInFunctionSymbol(Operation.Square);
    public static FunctionSymbol Cube { get; } = new BuiltInFunctionSymbol(Operation.Cube);
    public static FunctionSymbol CubeRoot { get; } = new BuiltInFunctionSymbol(Operation.CubeRoot);
    public static FunctionSymbol Power { get; } = new BuiltInFunctionSymbol(Operation.Power);
    public static FunctionSymbol Root { get; } = new BuiltInFunctionSymbol(Operation.Root);
    public static FunctionSymbol AnalyticQuotient { get; } = new BuiltInFunctionSymbol(Operation.AnalyticQuotient);
    public static FunctionSymbol Sigmoid { get; } = new SigmoidSymbol();

    /// <summary>Gets the conversion to a <see cref="double"/>. A Boolean value becomes 1 or 0.</summary>
    public static FunctionSymbol ToFloat64 { get; } = new BuiltInFunctionSymbol(Operation.ToFloat64);

    /// <summary>Gets the conversion to an <see cref="int"/>, which removes the decimal places. A Boolean value becomes 1 or 0.</summary>
    /// <remarks>Evaluating it for NaN, infinity or a number outside the range fails.</remarks>
    public static FunctionSymbol ToInt32 { get; } = new BuiltInFunctionSymbol(Operation.ToInt32);

    /// <summary>Gets the conversion to a Boolean value, which is false only for zero.</summary>
    /// <remarks>Evaluating it for NaN or infinity fails.</remarks>
    public static FunctionSymbol ToBoolean { get; } = new BuiltInFunctionSymbol(Operation.ToBoolean);

    /// <summary>Gets the sum of all elements of the array in one row. It has the type of the elements.</summary>
    public static FunctionSymbol Sum { get; } = new BuiltInFunctionSymbol(Operation.Sum);

    /// <summary>Gets the mean of all elements of the array in one row, which is a <see cref="double"/>.</summary>
    public static FunctionSymbol Mean { get; } = new BuiltInFunctionSymbol(Operation.Mean);

    /// <summary>Gets one element along the first dimension of the array in one row. Every occurrence stores its position.</summary>
    /// <remarks>A formula with a position outside the array does not compile. A search draws only positions inside.</remarks>
    public static Symbol<Index> Element { get; } = new ElementSymbol();

    /// <summary>
    /// Gets some neighboring elements along the first dimension of the array in one row. Every occurrence stores the
    /// positions, of which the end does not belong to the segment.
    /// </summary>
    /// <remarks>
    /// A formula with a segment that is empty or reaches beyond the array does not compile. A search draws all other segments
    /// with the same probability if the place in the formula accepts each of them or only one length. Otherwise it can prefer
    /// some lengths.
    /// </remarks>
    public static Symbol<Range> Segment { get; } = new SegmentSymbol();

    /// <summary>Gets the reciprocal 1 / x.</summary>
    public static FunctionSymbol Reciprocal { get; } = Define("reciprocal", x => ExpressionDraft.Constant(1.0) / x);

    /// <summary>Gets the sign, which is -1, 0 or 1.</summary>
    public static FunctionSymbol Sign { get; } = new BuiltInFunctionSymbol(Operation.Sign);

    /// <summary>Gets the quotient, rounded down.</summary>
    /// <remarks>A division by the integer 0 fails.</remarks>
    public static FunctionSymbol FloorDivide { get; } = new BuiltInFunctionSymbol(Operation.FloorDivide);

    /// <summary>Gets the remainder of <see cref="FloorDivide"/>, which has the sign of the divisor.</summary>
    /// <remarks>A division by the integer 0 fails.</remarks>
    public static FunctionSymbol Remainder { get; } = new BuiltInFunctionSymbol(Operation.Remainder);

    /// <summary>Gets the remainder with the sign of the dividend, like the operator % in C#.</summary>
    /// <remarks>A division by the integer 0 fails.</remarks>
    public static FunctionSymbol FMod { get; } = new BuiltInFunctionSymbol(Operation.FMod);

    /// <summary>Gets the smaller of two values. <see cref="Min"/> reduces an array.</summary>
    public static FunctionSymbol Minimum { get; } = new BuiltInFunctionSymbol(Operation.Minimum);

    /// <summary>Gets the larger of two values. <see cref="Max"/> reduces an array.</summary>
    public static FunctionSymbol Maximum { get; } = new BuiltInFunctionSymbol(Operation.Maximum);

    /// <summary>Gets the value limited to the range from a minimum to a maximum.</summary>
    public static FunctionSymbol Clip { get; } = Define("clip", (x, minimum, maximum) => Minimum(Maximum(x, minimum), maximum));

    /// <summary>Gets the power 2^x.</summary>
    public static FunctionSymbol Exp2 { get; } = new Exp2Symbol();

    /// <summary>Gets exp(x) - 1, also accurately for x close to 0.</summary>
    public static FunctionSymbol Expm1 { get; } = new BuiltInFunctionSymbol(Operation.Expm1);

    /// <summary>Gets the logarithm to base 2.</summary>
    public static FunctionSymbol Log2 { get; } = new BuiltInFunctionSymbol(Operation.Log2);

    /// <summary>Gets the logarithm to base 10.</summary>
    public static FunctionSymbol Log10 { get; } = new BuiltInFunctionSymbol(Operation.Log10);

    /// <summary>Gets log(1 + x), also accurately for x close to 0.</summary>
    public static FunctionSymbol Log1p { get; } = new BuiltInFunctionSymbol(Operation.Log1p);

    /// <summary>Gets log(exp(x) + exp(y)) without an overflow in between.</summary>
    public static FunctionSymbol LogAddExp { get; } = new BuiltInFunctionSymbol(Operation.LogAddExp);

    /// <summary>Gets log2(2^x + 2^y) without an overflow in between.</summary>
    public static FunctionSymbol LogAddExp2 { get; } = new BuiltInFunctionSymbol(Operation.LogAddExp2);

    /// <summary>Gets the inverse sine.</summary>
    public static FunctionSymbol Asin { get; } = new BuiltInFunctionSymbol(Operation.Asin);

    /// <summary>Gets the inverse cosine.</summary>
    public static FunctionSymbol Acos { get; } = new BuiltInFunctionSymbol(Operation.Acos);

    /// <summary>Gets the inverse tangent.</summary>
    public static FunctionSymbol Atan { get; } = new BuiltInFunctionSymbol(Operation.Atan);

    /// <summary>Gets the angle of the point (x, y). The first input is y.</summary>
    public static FunctionSymbol Atan2 { get; } = new BuiltInFunctionSymbol(Operation.Atan2);

    /// <summary>Gets the length sqrt(x² + y²).</summary>
    public static FunctionSymbol Hypot { get; } = new BuiltInFunctionSymbol(Operation.Hypot);

    /// <summary>Gets the angle in degrees for one in radians.</summary>
    public static FunctionSymbol Degrees { get; } = Define("degrees", x => x * ExpressionDraft.Constant(180.0 / Math.PI));

    /// <summary>Gets the angle in radians for one in degrees.</summary>
    public static FunctionSymbol Radians { get; } = Define("radians", x => x * ExpressionDraft.Constant(Math.PI / 180.0));

    /// <summary>Gets the hyperbolic sine.</summary>
    public static FunctionSymbol Sinh { get; } = new BuiltInFunctionSymbol(Operation.Sinh);

    /// <summary>Gets the hyperbolic cosine.</summary>
    public static FunctionSymbol Cosh { get; } = new BuiltInFunctionSymbol(Operation.Cosh);

    /// <summary>Gets the inverse hyperbolic sine.</summary>
    public static FunctionSymbol Asinh { get; } = new BuiltInFunctionSymbol(Operation.Asinh);

    /// <summary>Gets the inverse hyperbolic cosine.</summary>
    public static FunctionSymbol Acosh { get; } = new BuiltInFunctionSymbol(Operation.Acosh);

    /// <summary>Gets the inverse hyperbolic tangent.</summary>
    public static FunctionSymbol Atanh { get; } = new BuiltInFunctionSymbol(Operation.Atanh);

    /// <summary>Gets the next lower integer.</summary>
    public static FunctionSymbol Floor { get; } = new BuiltInFunctionSymbol(Operation.Floor);

    /// <summary>Gets the next higher integer.</summary>
    public static FunctionSymbol Ceil { get; } = new BuiltInFunctionSymbol(Operation.Ceil);

    /// <summary>Gets the number without its decimal places.</summary>
    public static FunctionSymbol Trunc { get; } = new BuiltInFunctionSymbol(Operation.Trunc);

    /// <summary>Gets the nearest integer, and the even one if two are equally close.</summary>
    public static FunctionSymbol Round { get; } = new BuiltInFunctionSymbol(Operation.Round);

    /// <summary>Gets the product of all elements of the array in one row. It has the type of the elements.</summary>
    public static FunctionSymbol Prod { get; } = new BuiltInFunctionSymbol(Operation.Prod);

    /// <summary>Gets the smallest element of the array in one row. <see cref="Minimum"/> compares two values.</summary>
    public static FunctionSymbol Min { get; } = new BuiltInFunctionSymbol(Operation.Min);

    /// <summary>Gets the largest element of the array in one row. <see cref="Maximum"/> compares two values.</summary>
    public static FunctionSymbol Max { get; } = new BuiltInFunctionSymbol(Operation.Max);

    /// <summary>Gets the standard deviation of all elements of the array in one row, which divides by their number.</summary>
    public static FunctionSymbol Std { get; } = new BuiltInFunctionSymbol(Operation.Std);

    /// <summary>Gets the variance of all elements of the array in one row, which divides by their number.</summary>
    public static FunctionSymbol Var { get; } = new BuiltInFunctionSymbol(Operation.Var);

    /// <summary>Gets the position of the first smallest element of the array in one row, as an <see cref="int"/>.</summary>
    /// <remarks>Positions start at 0 and count the elements in row-major order.</remarks>
    public static FunctionSymbol ArgMin { get; } = new BuiltInFunctionSymbol(Operation.ArgMin);

    /// <summary>Gets the position of the first largest element of the array in one row, as an <see cref="int"/>.</summary>
    /// <remarks>Positions start at 0 and count the elements in row-major order.</remarks>
    public static FunctionSymbol ArgMax { get; } = new BuiltInFunctionSymbol(Operation.ArgMax);

    /// <summary>Gets the root of the sum of all squared elements of the array in one row.</summary>
    public static FunctionSymbol Norm { get; } = new BuiltInFunctionSymbol(Operation.Norm);

    /// <summary>Gets the sum of the products of two vectors of the same length.</summary>
    public static FunctionSymbol Dot { get; } = new BuiltInFunctionSymbol(Operation.Dot);

    /// <summary>Gets whether at least one element of the Boolean array in one row is true.</summary>
    public static FunctionSymbol Any { get; } = new BuiltInFunctionSymbol(Operation.Any);

    /// <summary>Gets whether all elements of the Boolean array in one row are true.</summary>
    public static FunctionSymbol All { get; } = new BuiltInFunctionSymbol(Operation.All);

    /// <summary>Gets whether two numbers or two Boolean values are equal.</summary>
    public static FunctionSymbol Equal { get; } = new BuiltInFunctionSymbol(Operation.Equal);

    /// <summary>Gets whether two numbers or two Boolean values differ.</summary>
    public static FunctionSymbol NotEqual { get; } = new BuiltInFunctionSymbol(Operation.NotEqual);

    /// <summary>Gets whether the first number is less than the second one.</summary>
    public static FunctionSymbol Less { get; } = new BuiltInFunctionSymbol(Operation.Less);

    /// <summary>Gets whether the first number is at most the second one.</summary>
    public static FunctionSymbol LessEqual { get; } = new BuiltInFunctionSymbol(Operation.LessEqual);

    /// <summary>Gets whether the first number is greater than the second one.</summary>
    public static FunctionSymbol Greater { get; } = new BuiltInFunctionSymbol(Operation.Greater);

    /// <summary>Gets whether the first number is at least the second one.</summary>
    public static FunctionSymbol GreaterEqual { get; } = new BuiltInFunctionSymbol(Operation.GreaterEqual);

    /// <summary>Gets whether both Boolean values are true.</summary>
    public static FunctionSymbol And { get; } = new BuiltInFunctionSymbol(Operation.And);

    /// <summary>Gets whether at least one of two Boolean values is true.</summary>
    public static FunctionSymbol Or { get; } = new BuiltInFunctionSymbol(Operation.Or);

    /// <summary>Gets whether exactly one of two Boolean values is true.</summary>
    public static FunctionSymbol Xor { get; } = new BuiltInFunctionSymbol(Operation.Xor);

    /// <summary>Gets the opposite of a Boolean value.</summary>
    public static FunctionSymbol Not { get; } = new BuiltInFunctionSymbol(Operation.Not);

    /// <summary>Gets whether the number is neither NaN nor infinite.</summary>
    public static FunctionSymbol IsFinite { get; } = new BuiltInFunctionSymbol(Operation.IsFinite);

    /// <summary>Gets whether the number is NaN.</summary>
    public static FunctionSymbol IsNaN { get; } = new BuiltInFunctionSymbol(Operation.IsNaN);

    /// <summary>Gets whether the number is positive or negative infinity.</summary>
    public static FunctionSymbol IsInfinity { get; } = new BuiltInFunctionSymbol(Operation.IsInfinity);

    /// <summary>Gets the second input where the first one is true, and the third one elsewhere.</summary>
    /// <remarks>It calculates both values and selects afterwards.</remarks>
    public static FunctionSymbol Where { get; } = new BuiltInFunctionSymbol(Operation.Where);

    /// <summary>Gets the second input for the rows where the first one is true, and the third one for the others.</summary>
    /// <remarks>
    /// It calculates only the selected input of each row, so the other one cannot fail there. The condition is one Boolean
    /// value per row. Select the elements of an array with <see cref="Where"/>.
    /// </remarks>
    public static FunctionSymbol If { get; } = new BuiltInFunctionSymbol(Operation.If);

    /// <summary>Declares a function that chooses one of its inputs by the category of each row. The first input is the category.</summary>
    /// <param name="categories">The categories in the order of their inputs.</param>
    /// <param name="hasOtherwise">Whether one more input follows, for all categories that the list does not contain.</param>
    /// <remarks>
    /// <see cref="ExpressionDraft"/> writes it with <c>Switch</c>. This one is for a search space. With
    /// <paramref name="hasOtherwise"/>, a category that the column does not have is no error, and its input is never chosen.
    /// </remarks>
    /// <exception cref="ArgumentException">There is no category, or one is empty or stands in the list twice.</exception>
    public static FunctionSymbol Switch(IReadOnlyList<string> categories, bool hasOtherwise = false)
    {
        if (ColumnSchema.FindCategoryProblem("The switch", categories.ToValueArray()) is string problem)
            throw new ArgumentException(problem, nameof(categories));

        return new SwitchSymbol(categories.ToValueArray(), hasOtherwise);
    }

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

    /// <summary>Gets <see cref="ExtendedOperations"/> and all other functions that calculate a number from one, two or three numbers.</summary>
    public static IReadOnlyList<FunctionSymbol> NumericOperations { get; } =
    [
        .. ExtendedOperations,
        Reciprocal, Sign, FloorDivide, Remainder, FMod,
        Minimum, Maximum, Clip,
        Exp2, Expm1, Log2, Log10, Log1p, LogAddExp, LogAddExp2,
        Asin, Acos, Atan, Atan2, Hypot, Degrees, Radians,
        Sinh, Cosh, Asinh, Acosh, Atanh,
        Floor, Ceil, Trunc, Round
    ];

    /// <summary>Gets the functions that compare two values.</summary>
    public static IReadOnlyList<FunctionSymbol> ComparisonOperations { get; } =
        [Equal, NotEqual, Less, LessEqual, Greater, GreaterEqual];

    /// <summary>Gets the functions that combine Boolean values.</summary>
    public static IReadOnlyList<FunctionSymbol> LogicalOperations { get; } = [And, Or, Xor, Not];

    /// <summary>
    /// Returns the symbols for a table: <see cref="DefaultOperations"/>, a group of all columns and an adjustable number,
    /// together with some functions that the other columns need.
    /// </summary>
    /// <param name="inputs">The columns.</param>
    /// <returns>
    /// Arrays of numbers add <see cref="Mean"/>, <see cref="Std"/>, <see cref="Min"/> and <see cref="Max"/>. Boolean columns
    /// add <see cref="If"/>, <see cref="And"/>, <see cref="Or"/> and <see cref="Not"/>, and Boolean arrays also
    /// <see cref="Any"/> and <see cref="All"/>. Each category column adds a parameter with a number for each of its categories.
    /// <see cref="Element"/>, <see cref="Segment"/> and the comparisons are left out, because they make the search much larger.
    /// </returns>
    /// <exception cref="ArgumentException">A column contains neither numbers, Boolean values nor listed categories.</exception>
    public static IReadOnlyList<Symbol> Defaults(DataSchema inputs)
    {
        var problems = inputs.Columns.Select(column => TypeRules.FindColumnProblem(inputs, column.Name)).OfType<string>().ToArray();
        if (problems.Length > 0)
            throw new ArgumentException($"{string.Join(" ", problems)} Leave such columns out.", nameof(inputs));

        var isBoolean = inputs.Columns.ToLookup(column => column.DType == DType.Boolean);
        var symbols = new List<Symbol>(DefaultOperations);
        if (isBoolean[false].Any(column => column.Shape.Rank > 0))
            symbols.AddRange([Mean, Std, Min, Max]);
        if (isBoolean[true].Any())
            symbols.AddRange([If, And, Or, Not]);
        if (isBoolean[true].Any(column => column.Shape.Rank > 0))
            symbols.AddRange([Any, All]);
        symbols.AddRange(inputs.Columns.Where(column => column.DType == DType.Category).Select(column => Parameter(by: column)));
        if (!inputs.Columns.IsEmpty)
            symbols.Add(Variable([.. inputs.Columns.Select(column => column.Name)]));
        symbols.Add(Parameter());
        return symbols;
    }

    // Every function that text can name without a search space.
    private static readonly Dictionary<string, FunctionSymbol> BuiltInFunctionByName = ((FunctionSymbol[])
    [
        .. NumericOperations, .. ComparisonOperations, .. LogicalOperations,
        ToFloat64, ToInt32, ToBoolean, IsFinite, IsNaN, IsInfinity, Where, If,
        Sum, Mean, Prod, Min, Max, Std, Var, ArgMin, ArgMax, Norm, Dot, Any, All
    ]).ToDictionary(function => function.Name, StringComparer.OrdinalIgnoreCase);

    internal static IEnumerable<FunctionSymbol> BuiltInFunctions => BuiltInFunctionByName.Values;

    /// <summary>Returns whether text can name the function without a search space that contains it.</summary>
    internal static bool IsBuiltIn(FunctionSymbol function) => function.Equals(FindBuiltIn(function.Name));

    /// <summary>Returns the function that <paramref name="name"/> means in text without backticks, or <see langword="null"/>.</summary>
    internal static FunctionSymbol? FindBuiltIn(string name) => BuiltInFunctionByName.GetValueOrDefault(name);

    public static VariableSymbol Variable(IReadOnlyList<string> variables, IReadOnlyList<double>? selectionWeights = null) => new(variables, selectionWeights);

    /// <summary>Declares a fixed floating-point number.</summary>
    public static ConstantSymbol<double> Constant(double value, string? displayName = null) => new(value, displayName);

    /// <summary>Declares a fixed integer, which differs from the floating-point number of the same value.</summary>
    public static ConstantSymbol<int> Constant(int value, string? displayName = null) => new(value, displayName);

    /// <summary>Declares a fixed truth value. A calculation with numbers needs <see cref="ToFloat64"/> or <see cref="ToInt32"/> first.</summary>
    public static ConstantSymbol<bool> Constant(bool value, string? displayName = null) => new(value, displayName);

    /// <summary>Declares a function that gives a fixed number for each category of a column, such as the density of a material.</summary>
    /// <param name="name">The name shown in text.</param>
    /// <param name="by">The column, from the schema of a table. Its variable is the only input of the function.</param>
    /// <param name="values">The number for each category of the column, in any order.</param>
    /// <exception cref="ArgumentException">
    /// The column lists no categories, or <paramref name="values"/> lacks one, names an unknown one or names one twice.
    /// </exception>
    public static FunctionSymbol Constant(string name, ColumnSchema by, IReadOnlyList<(string Category, double Value)> values)
    {
        var numbers = OrderByCategory(by, values, nameof(values));
        return Define(name, category => ExpressionDraft.Switch(category, [.. by.Categories.Zip(numbers, (known, number) => (known, ExpressionDraft.Constant(number)))]));
    }

    /// <summary>Returns the number for each category in the order of the column.</summary>
    internal static ValueArray<double> OrderByCategory(ColumnSchema by, IReadOnlyList<(string Category, double Value)> values, string parameterName)
    {
        ThrowIfNoCategories(by);
        var named = values.Select(entry => entry.Category).ToArray();
        string? problem = null;
        if (named.Except(by.Categories).FirstOrDefault() is string unknown)
            problem = $"'{unknown}' is no category of column '{by.Name}'.";
        else if (by.Categories.Except(named).FirstOrDefault() is string missing)
            problem = $"The category '{missing}' of column '{by.Name}' has no number.";
        else if (named.CountBy(category => category).FirstOrDefault(entry => entry.Value > 1).Key is string duplicate)
            problem = $"The category '{duplicate}' of column '{by.Name}' has more than one number.";
        if (problem is not null)
            throw new ArgumentException(problem, parameterName);

        return by.Categories.Select(category => values.First(entry => entry.Category == category).Value).ToValueArray();
    }

    private static void ThrowIfNoCategories(ColumnSchema by)
    {
        if (by.Categories.IsEmpty)
            throw new ArgumentException($"Column '{by.Name}' lists no categories.", nameof(by));
    }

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

    /// <summary>Declares a function that gives an adjustable number for each category of a column.</summary>
    /// <param name="by">The column, from the schema of a table. Its variable is the only input of the function.</param>
    /// <param name="each">
    /// The start, the bounds and the mutation of each number, or <see langword="null"/> for those of <see cref="Parameter(NumericPerturbation?)"/>.
    /// A mutation changes all numbers of the function together.
    /// </param>
    /// <remarks>
    /// Every occurrence has its own numbers. In a search without a grammar, the function can also read another column with the
    /// same or fewer categories.
    /// </remarks>
    /// <exception cref="ArgumentException">The column lists no categories.</exception>
    public static FunctionSymbol Parameter(ColumnSchema by, ParameterSymbol<double>? each = null)
    {
        return DefineParameterByCategory($"parameter_by_{by.Name}", by, each, sharesParameters: false);
    }

    /// <summary>Declares a function that gives an adjustable number for each category of a column. All its occurrences in an expression share the numbers.</summary>
    /// <param name="name">The name of the function. The numbers are parameters of the expression with names such as <c>name[category]</c>.</param>
    /// <param name="by">The column, from the schema of a table. Its variable is the only input of the function.</param>
    /// <param name="each">
    /// The start, the bounds and the mutation of each number, or <see langword="null"/> for those of <see cref="Parameter(NumericPerturbation?)"/>.
    /// A mutation changes all numbers of the function together.
    /// </param>
    /// <exception cref="ArgumentException">The column lists no categories.</exception>
    public static FunctionSymbol Parameter(string name, ColumnSchema by, ParameterSymbol<double>? each = null)
    {
        return DefineParameterByCategory(name, by, each, sharesParameters: true);
    }

    private static FunctionSymbol DefineParameterByCategory(string name, ColumnSchema by, ParameterSymbol<double>? each, bool sharesParameters)
    {
        ThrowIfNoCategories(by);
        var declaration = each ?? Parameter();
        return Define(
            name,
            category => ExpressionDraft.Switch(category, [.. by.Categories.Select(known => (known, ExpressionDraft.Parameter(declaration.Rename(known, start: null))))]),
            sharesParameters);
    }

    /// <summary>Composes a function of one argument from other symbols.</summary>
    /// <param name="name">The name shown in text. It does not have to differ from the name of another function, unless both share their parameters.</param>
    /// <param name="definition">
    /// Writes the formula. It runs once, and the result is captured. The formula may use its arguments, constants,
    /// parameters and other functions, but no variables: pass a variable as an argument.
    /// </param>
    /// <param name="sharesParameters">
    /// Whether all occurrences of the function in an expression use the same values for the parameters in the formula. They
    /// are then shared parameters of the expression, and the name of each consists of both names: <c>line[slope]</c> is the
    /// parameter <c>slope</c> of the function <c>line</c>.
    /// </param>
    /// <remarks>
    /// <para>
    /// The function stays one node of an expression. Unless <paramref name="sharesParameters"/> is set, each occurrence holds
    /// its own values for the parameters in the formula. Within the formula, uses of one parameter name share a value. To
    /// share a single value between occurrences, pass a named parameter as an argument.
    /// </para>
    /// <para>
    /// A function that shares its parameters needs a name for each of them. It cannot call a function with parameters of its
    /// own, and no other function can call it. An expression or a search space cannot have two different functions of this
    /// kind with the same name.
    /// </para>
    /// <para>
    /// An argument that the formula uses several times is computed several times. Nested calls of such a function multiply,
    /// so compiling an expression fails if they need more than 1,048,576 instructions.
    /// </para>
    /// <para>Derive from <see cref="FunctionSymbol"/> to write the instructions or the complexity score yourself.</para>
    /// </remarks>
    /// <exception cref="ArgumentException">The formula uses something that is not available within a definition, or its parameters conflict.</exception>
    public static FunctionSymbol Define(string name, Func<ExpressionDraft, ExpressionDraft> definition, bool sharesParameters = false)
    {
        return Define(name, 1, arguments => definition(arguments[0]), sharesParameters);
    }

    /// <summary>Composes a function of two arguments from other symbols.</summary>
    /// <inheritdoc cref="Define(string, Func{ExpressionDraft, ExpressionDraft}, bool)"/>
    public static FunctionSymbol Define(string name, Func<ExpressionDraft, ExpressionDraft, ExpressionDraft> definition, bool sharesParameters = false)
    {
        return Define(name, 2, arguments => definition(arguments[0], arguments[1]), sharesParameters);
    }

    /// <summary>Composes a function of three arguments from other symbols.</summary>
    /// <inheritdoc cref="Define(string, Func{ExpressionDraft, ExpressionDraft}, bool)"/>
    public static FunctionSymbol Define(
        string name, Func<ExpressionDraft, ExpressionDraft, ExpressionDraft, ExpressionDraft> definition, bool sharesParameters = false)
    {
        return Define(name, 3, arguments => definition(arguments[0], arguments[1], arguments[2]), sharesParameters);
    }

    /// <summary>Composes a function of a positive number of arguments, which the definition receives in the order of the children.</summary>
    /// <inheritdoc cref="Define(string, Func{ExpressionDraft, ExpressionDraft}, bool)"/>
    public static FunctionSymbol Define(
        string name, int arity, Func<IReadOnlyList<ExpressionDraft>, ExpressionDraft> definition, bool sharesParameters = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(arity);

        return DefinitionDraftBuilder.Define(name, arity, sharesParameters, definition);
    }

    /// <summary>Creates a function from a method for one number, such as <c>x => x * x</c>.</summary>
    /// <remarks>
    /// The method calculates element by element, and an array expands as in a built-in function. It must give the same result
    /// for the same input. Give the parameters of a lambda explicit types for other inputs than <see cref="double"/>.
    /// </remarks>
    /// <typeparam name="T">The type of the result: <see cref="double"/>, <see cref="int"/> or <see cref="bool"/>.</typeparam>
    /// <param name="name">The name shown in text. It does not have to differ from the name of another function.</param>
    /// <param name="compute">The method.</param>
    /// <param name="derivative">
    /// Returns the partial derivative for each input, from the same numbers. Only fitting a parameter that influences an
    /// input of the function needs it.
    /// </param>
    /// <exception cref="ArgumentException">
    /// The result has another type, or it has no derivative because it is not a <see cref="double"/>.
    /// </exception>
    public static ExternalFunctionSymbol Function<T>(string name, Func<double, T> compute, Func<double, double>? derivative = null) =>
        new(name, [ExternalFunctionVersion.Create(name, compute, derivative: derivative)]);

    /// <summary>Creates a function from a method for two numbers, such as <c>(x, y) => x * y</c>.</summary>
    /// <inheritdoc cref="Function{T}(string, Func{double, T}, Func{double, double}?)"/>
    public static ExternalFunctionSymbol Function<T>(
        string name, Func<double, double, T> compute, Func<double, double, (double, double)>? derivative = null) =>
        new(name, [ExternalFunctionVersion.Create(name, compute, derivative: derivative)]);

    /// <summary>Creates a function from a method for three numbers.</summary>
    /// <inheritdoc cref="Function{T}(string, Func{double, T}, Func{double, double}?)"/>
    public static ExternalFunctionSymbol Function<T>(
        string name, Func<double, double, double, T> compute, Func<double, double, double, (double, double, double)>? derivative = null) =>
        new(name, [ExternalFunctionVersion.Create(name, compute, derivative: derivative)]);

    /// <summary>Creates a function from a method that calculates many numbers at once, such as <c>TensorPrimitives.Exp</c>.</summary>
    /// <inheritdoc cref="Function(string, Delegate, ArrayShapeRule?, Delegate?)"/>
    public static ExternalFunctionSymbol Function(
        string name, Action<ReadOnlySpan<double>, Span<double>> compute,
        Action<ReadOnlySpan<double>, ReadOnlySpan<double>, ReadOnlySpan<double>, Span<double>>? backward = null) =>
        Function(name, (Delegate)compute, shape: null, backward);

    /// <summary>Creates a function from a method that calculates many numbers from two inputs at once.</summary>
    /// <inheritdoc cref="Function(string, Delegate, ArrayShapeRule?, Delegate?)"/>
    public static ExternalFunctionSymbol Function(
        string name, Action<ReadOnlySpan<double>, ReadOnlySpan<double>, Span<double>> compute,
        Action<ReadOnlySpan<double>, ReadOnlySpan<double>, ReadOnlySpan<double>, ReadOnlySpan<double>,
            Span<double>, Span<double>>? backward = null) =>
        Function(name, (Delegate)compute, shape: null, backward);

    /// <summary>Creates a function from a method with other types, or with arrays.</summary>
    /// <remarks>
    /// <para>A method has one of these forms, where T is <see cref="double"/>, <see cref="int"/> or <see cref="bool"/>:</para>
    /// <list type="bullet">
    /// <item><description>It takes one T per input and returns the result.</description></item>
    /// <item><description>
    /// It takes a <c>ReadOnlySpan&lt;T&gt;</c> per input and writes into a <c>Span&lt;T&gt;</c>, element by element.
    /// </description></item>
    /// <item><description>
    /// It takes or writes arrays as <c>ReadOnlyTensorSpan&lt;T&gt;</c> and <c>TensorSpan&lt;T&gt;</c>, whose first dimension
    /// counts the rows. A value with one element per row stays a span. The shape rule states the other dimensions, and the
    /// inputs must fit it exactly.
    /// </description></item>
    /// </list>
    /// <para>
    /// The method receives many rows at once, in blocks of any size and order. It must calculate each row from this row
    /// alone, fill the whole result and keep no span. The library cannot check this. Several threads may call the method
    /// at once.
    /// </para>
    /// <para>
    /// The last digits of many vectorized methods of .NET, such as <c>TensorPrimitives.Exp</c>, depend on the memory address
    /// and on neighboring numbers. A search with such a method can give another result for the same seed.
    /// </para>
    /// <para>
    /// An exception of the method leaves the evaluation unchanged, and ends a search.
    /// </para>
    /// </remarks>
    /// <param name="name">The name shown in text. It does not have to differ from the name of another function.</param>
    /// <param name="compute">The method.</param>
    /// <param name="shape">The shapes of one row, exactly if the method uses arrays.</param>
    /// <param name="backward">
    /// Calculates the derivatives for many rows. It takes the inputs, the result, the derivative of the output by each element
    /// of the result, and one destination for each input of type <see cref="double"/>, in this order. It must fill every
    /// destination with the product of the given derivative and that of the function. Only fitting a parameter that influences an input
    /// needs it.
    /// </param>
    /// <exception cref="ArgumentException">The method, the rule or the derivative is unsuitable. The message says why.</exception>
    public static ExternalFunctionSymbol Function(string name, Delegate compute, ArrayShapeRule? shape = null, Delegate? backward = null) =>
        new(name, [ExternalFunctionVersion.Create(name, compute, shape, backward: backward)]);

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
