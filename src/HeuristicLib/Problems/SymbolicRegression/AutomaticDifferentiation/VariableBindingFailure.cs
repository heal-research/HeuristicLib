namespace HEAL.HeuristicLib.SymbolicRegression;

internal sealed record VariableBindingFailure(string VariableName, VariableBindingFailureReason Reason);

internal enum VariableBindingFailureReason
{
    Missing,
    IncompatibleType
}
