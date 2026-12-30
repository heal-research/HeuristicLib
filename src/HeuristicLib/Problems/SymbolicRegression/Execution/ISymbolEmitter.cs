namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Adds what only the library's own symbols need: values and formulas that depend on where a node occurs.</summary>
internal interface ISymbolEmitter : IExpressionEmitter
{
    /// <summary>Emits the value of an unnamed parameter, which its node holds.</summary>
    void EmitParameter(double value);

    /// <summary>Emits a value that the expression holds under a name.</summary>
    void EmitSharedParameter(string name);

    /// <summary>Emits a value that the enclosing occurrence of a defined function holds.</summary>
    void EmitLocalParameter(int slot);

    /// <summary>Emits a child of the enclosing occurrence of a defined function.</summary>
    void EmitArgument(int index);

    /// <summary>Emits the formula of the current node, whose parameters have the given values.</summary>
    void EmitBody(ExpressionNode body, ValueArray<double> localValues);

    /// <summary>Emits the formula of the current node, whose parameters are among those of the enclosing occurrence.</summary>
    void EmitNestedBody(ExpressionNode body, int firstSlot);
}
