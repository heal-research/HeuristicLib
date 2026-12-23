using Microsoft.CodeAnalysis;

namespace HEAL.HeuristicLib.Analyzers.Diagnostics;

/// <summary>Recognizes the library types that take part in execution, for the analyzers and their code fixes.</summary>
internal static class ExecutionTypes
{
    internal const string ConfigurationNode = "HEAL.HeuristicLib.IConfigurationNode";
    internal const string ExecutionNode = "HEAL.HeuristicLib.Execution.IExecutionNode";
    internal const string Executor = "HEAL.HeuristicLib.Execution.IExecutor";
    internal const string ResolutionScope = "HEAL.HeuristicLib.Execution.ResolutionScope";

    /// <summary>Returns whether the type has the given namespace-qualified name.</summary>
    /// <remarks>The name has no type arguments or arity, so a generic type matches by its definition's name.</remarks>
    internal static bool Is(ITypeSymbol? type, string name) =>
        type is not null && $"{type.ContainingNamespace?.ToDisplayString()}.{type.Name}" == name;
}
