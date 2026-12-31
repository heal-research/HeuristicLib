namespace HEAL.HeuristicLib.Numerics;

/// <summary>
/// What an operation is, independently of what it computes.
/// </summary>
/// <remarks>
/// Every field applies to every operation, so none of them is optional. Kernels differ by arity and are looked up
/// separately.
/// </remarks>
internal readonly record struct NumericOperationInfo(
    Operation Operation,
    string Name,
    OperationKind Kind,
    int Arity,
    PayloadKind PayloadKind,
    bool IsDifferentiable,
    int ScratchSpanCount,
    int AdjointScratchSpanCount,
    OperationNotation Notation)
{
    /// <summary>The arity of an operation whose instructions state their own number of operands.</summary>
    public const int VariableArity = -1;

    public bool IsTerminal => Arity == 0;
}

/// <summary>What an operation does with the types and shapes of its operands.</summary>
internal enum OperationKind
{
    /// <summary>Reads a value and has no operands.</summary>
    Terminal,

    /// <summary>Calculates numbers from numbers, element by element.</summary>
    Calculation,

    /// <summary>Changes the element type.</summary>
    Conversion,

    /// <summary>Calculates one value from all elements of a row.</summary>
    Reduction,

    /// <summary>Compares two values, element by element.</summary>
    Comparison,

    /// <summary>Combines Boolean values, element by element.</summary>
    Logic,

    /// <summary>Tests a property of a number, element by element.</summary>
    Test,

    /// <summary>Selects from two values by a Boolean one.</summary>
    Selection,

    /// <summary>Calls a method of the user, which decides about types and shapes.</summary>
    ExternalCall,

    /// <summary>Copies neighboring elements of an array of any type.</summary>
    Indexing
}

/// <summary>How an instruction's payload index is read.</summary>
internal enum PayloadKind
{
    None,
    VariableReference,
    Constant,

    /// <summary>Indexes the caller-optimized parameter vector. Only differentiation programs carry this.</summary>
    Parameter,

    /// <summary>Indexes the methods of the user that belong to a compiled expression.</summary>
    ExternalFunction,

    /// <summary>The first taken position along the first dimension of the operand.</summary>
    Position
}

/// <summary>How an operation is written when an expression is rendered.</summary>
internal enum OperationNotation
{
    /// <summary>Written as a call, such as <c>exp(x)</c> or <c>pow(x, y)</c>.</summary>
    Function,

    /// <summary>Written between its operands, such as <c>(x + y)</c>. Only binary operations use this.</summary>
    Infix
}
