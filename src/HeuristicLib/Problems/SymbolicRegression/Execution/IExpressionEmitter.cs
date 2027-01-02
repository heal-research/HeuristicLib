using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Receives the calculation of a symbol while an expression is compiled.</summary>
/// <remarks>
/// <para>
/// The calculation is written in postfix order. Children, variables and constants each add one value, and an operation
/// replaces its operands with its result. Exactly one value must remain. Otherwise compiling fails with an
/// <see cref="InvalidOperationException"/> that names the symbol.
/// </para>
/// <para>
/// The library provides every emitter. It is valid only during the call of <see cref="FunctionSymbol.Emit"/> or
/// <see cref="Symbol{TNodeValue}.Emit"/> that receives it.
/// </para>
/// </remarks>
public interface IExpressionEmitter
{
    /// <summary>Adds the value of a child.</summary>
    /// <param name="childIndex">The position of the child, from zero to one less than <see cref="Symbol.Arity"/>.</param>
    /// <remarks>
    /// A child that is emitted several times is computed several times. Nested calls of such a function multiply, so
    /// compiling an expression fails if they need more than 1,048,576 instructions.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">The symbol has no such child.</exception>
    void EmitChild(int childIndex);

    /// <summary>Adds the value of a variable.</summary>
    void EmitVariable(string name);

    /// <summary>Adds a fixed floating-point number.</summary>
    void EmitConstant(double value);

    /// <summary>Adds a fixed integer. It becomes a floating-point number if the other operand is one.</summary>
    void EmitConstant(int value);

    /// <summary>Adds a fixed Boolean value.</summary>
    void EmitConstant(bool value);

    /// <summary>Replaces the last values with the result of an operation. The left operand comes first.</summary>
    /// <remarks>
    /// Operands of other types are converted and combined by the rules of <see cref="ExpressionTree.Compile(DataSchema, bool)"/>.
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    /// The symbol has not emitted enough operands, or the operation cannot calculate with their types.
    /// </exception>
    void EmitOperation(Operation operation);

    /// <summary>Replaces the last value, an array, with one element along its first dimension.</summary>
    /// <param name="index">The position, such as <c>3</c> or <c>^1</c> for the last element.</param>
    /// <exception cref="InvalidOperationException">The last value is no array, or it has no such element.</exception>
    void EmitElement(Index index);

    /// <summary>Replaces the last value, an array, with some neighboring elements along its first dimension.</summary>
    /// <param name="range">The positions, such as <c>10..20</c>. The end does not belong to them.</param>
    /// <exception cref="InvalidOperationException">
    /// The last value is no array, a position lies outside of it, or the segment contains no element.
    /// </exception>
    void EmitSegment(Range range);

    /// <summary>Replaces a category and one value for each listed category with the value that belongs to the category of the row.</summary>
    /// <param name="categories">The categories in the order of their values.</param>
    /// <param name="hasOtherwise">Whether one more value follows, for all categories that the list does not contain.</param>
    /// <remarks>
    /// Emit the category first, such as the variable of a category column, and then the values. Each is one number or one
    /// Boolean value per row. It is calculated only for the rows that need it.
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    /// The symbol has not emitted enough values, the first one is no category, or a category has no value.
    /// </exception>
    void EmitSwitch(ValueArray<string> categories, bool hasOtherwise = false);

    /// <summary>Emits the value of an unnamed parameter, which its node holds.</summary>
    internal void EmitParameter(double value, DType dType);

    /// <summary>Emits a value that the expression holds under a name.</summary>
    internal void EmitSharedParameter(string name, DType dType);

    /// <summary>Emits a value that the enclosing occurrence of a defined function holds.</summary>
    internal void EmitLocalParameter(int slot, DType dType);

    /// <summary>Emits a child of the enclosing occurrence of a defined function.</summary>
    internal void EmitArgument(int index);

    /// <summary>Emits a call of the version that fits the types of the inputs, which are the children of the current node.</summary>
    internal void EmitCall(ValueArray<ExternalFunctionVersion> versions);

    /// <summary>Emits the formula of the current node, an occurrence of a defined function.</summary>
    internal void EmitBody(ExpressionNode body);
}
