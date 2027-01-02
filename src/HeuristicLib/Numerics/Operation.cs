namespace HEAL.HeuristicLib.Numerics;

/// <summary>
/// Identifies one numeric operation. This is the value an instruction stores, and the only thing a backend needs in
/// order to know what to compute.
/// </summary>
/// <remarks>
/// <para>
/// Behavior is not stored here: the instruction stream is data, and what each operation computes belongs to its
/// operation type.
/// </para>
/// <para>
/// Values are a compatibility contract. Genotypes are persistable and store symbols, and a separately compiled
/// device kernel would switch on these numbers, so values are appended and never reordered or reused. A retired
/// operation leaves its value permanently unused rather than freeing it.
/// </para>
/// </remarks>
public enum Operation : ushort
{
    Invalid = 0,

    /// <summary>Reads one row of an input column.</summary>
    Variable = 1,

    /// <summary>Reads a value fixed for the lifetime of the program.</summary>
    Constant = 2,

    /// <summary>
    /// Reads a value the caller optimizes. Only differentiation emits this; expression programs carry an evolvable
    /// constant as a <see cref="Constant"/>, because whether a constant is optimizable is a property of its symbol.
    /// </summary>
    Parameter = 3,

    Add = 10,
    Subtract = 11,
    Multiply = 12,
    Divide = 13,
    Negate = 14,
    Exp = 15,
    Sin = 16,
    Cos = 17,
    Tan = 18,
    Tanh = 19,
    Log = 20,
    Sqrt = 21,
    Abs = 22,
    Square = 23,
    Cube = 24,
    CubeRoot = 25,
    Power = 30,
    Root = 31,
    AnalyticQuotient = 32,

    /// <summary>Converts to <see cref="DType.Float64"/>. True becomes one.</summary>
    ToFloat64 = 40,

    /// <summary>Converts to <see cref="DType.Int32"/> and cuts off towards zero. Fails for a value outside the range.</summary>
    ToInt32 = 41,

    /// <summary>Converts to <see cref="DType.Boolean"/>, which is false for zero. Fails for NaN and infinity.</summary>
    ToBoolean = 42,

    /// <summary>Adds all elements of the array in one row.</summary>
    Sum = 50,

    /// <summary>Averages all elements of the array in one row.</summary>
    Mean = 51,

    /// <summary>Gives -1, 0 or 1.</summary>
    Sign = 60,

    /// <summary>Divides and rounds down.</summary>
    FloorDivide = 61,

    /// <summary>The remainder with the sign of the divisor, which belongs to <see cref="FloorDivide"/>.</summary>
    Remainder = 62,

    /// <summary>The remainder with the sign of the dividend, which belongs to a division that rounds towards zero.</summary>
    FMod = 63,

    /// <summary>The smaller of two values, or NaN if one of them is NaN.</summary>
    Minimum = 64,

    /// <summary>The larger of two values, or NaN if one of them is NaN.</summary>
    Maximum = 65,

    /// <summary>Calculates exp(x) - 1, also accurately for x close to 0.</summary>
    Expm1 = 70,
    Log2 = 71,
    Log10 = 72,

    /// <summary>Calculates log(1 + x), also accurately for x close to 0.</summary>
    Log1p = 73,

    /// <summary>Calculates log(exp(x) + exp(y)) without an overflow in between.</summary>
    LogAddExp = 74,

    /// <summary>Calculates log2(2^x + 2^y) without an overflow in between.</summary>
    LogAddExp2 = 75,

    Asin = 80,
    Acos = 81,
    Atan = 82,

    /// <summary>The angle of the point (x, y), where y is the first operand.</summary>
    Atan2 = 83,

    /// <summary>The length of the hypotenuse, sqrt(x² + y²).</summary>
    Hypot = 84,
    Sinh = 85,
    Cosh = 86,
    Asinh = 87,
    Acosh = 88,
    Atanh = 89,

    Floor = 90,
    Ceil = 91,
    Trunc = 92,

    /// <summary>Rounds to the nearest integer, and to the even one if two are equally close.</summary>
    Round = 93,

    /// <summary>Multiplies all elements of the array in one row.</summary>
    Prod = 100,

    /// <summary>The smallest element of the array in one row, or NaN if it contains one.</summary>
    Min = 101,

    /// <summary>The largest element of the array in one row, or NaN if it contains one.</summary>
    Max = 102,

    /// <summary>The standard deviation of all elements of the array in one row, which divides by their number.</summary>
    Std = 103,

    /// <summary>The variance of all elements of the array in one row, which divides by their number.</summary>
    Var = 104,

    /// <summary>The position of the first smallest element of the array in one row.</summary>
    ArgMin = 105,

    /// <summary>The position of the first largest element of the array in one row.</summary>
    ArgMax = 106,

    /// <summary>The root of the sum of all squared elements of the array in one row.</summary>
    Norm = 107,

    /// <summary>Multiplies two vectors element by element and adds the products.</summary>
    Dot = 108,

    /// <summary>Whether one element of the array in one row is true.</summary>
    Any = 109,

    /// <summary>Whether all elements of the array in one row are true.</summary>
    All = 110,

    Equal = 120,
    NotEqual = 121,
    Less = 122,
    LessEqual = 123,
    Greater = 124,
    GreaterEqual = 125,

    And = 130,
    Or = 131,
    Xor = 132,
    Not = 133,

    IsFinite = 140,
    IsNaN = 141,
    IsInfinity = 142,

    /// <summary>Selects the second operand where the first one is true, and the third one elsewhere.</summary>
    Where = 150,

    /// <summary>Calculates the second operand for the rows where the first one is true, and the third one for the others.</summary>
    If = 151,

    /// <summary>Calculates one of several operands for each row. The first operand is the position of the chosen one among the others.</summary>
    Switch = 152,

    /// <summary>Calls a C# method of the user, which can have any number of operands.</summary>
    CallExternal = 160,

    /// <summary>Takes one element along the first dimension of the array in one row.</summary>
    Element = 170,

    /// <summary>Takes some neighboring elements along the first dimension of the array in one row.</summary>
    Segment = 171
}
