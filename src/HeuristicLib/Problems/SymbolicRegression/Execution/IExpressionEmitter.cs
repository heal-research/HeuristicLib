using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>
/// Emits compiled instructions for a symbol during expression compilation.
/// </summary>
/// <remarks>
/// An emitter instance is valid only during the synchronous <see cref="Symbol{TNodeValue}.Emit"/> callback that receives it; calls
/// after compilation finishes or fails are rejected.
/// </remarks>
public interface IExpressionEmitter
{
    void EmitChild(int childIndex);
    void EmitVariable(string name);
    void EmitConstant(double value);
    void EmitOperation(Operation operation);
}
