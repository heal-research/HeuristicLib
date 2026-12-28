using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.FlowAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace HEAL.HeuristicLib.Analyzers.Diagnostics;

/// <summary>
/// Holds what the functions of one member body share: its helpers and the variables that only name another variable.
/// </summary>
internal sealed class GeneratorBody
{
    // Following helpers uses the call stack, and generated code can chain hundreds of them.
    private const int MaxDepth = 50;

    // A function that is still being collected has a null entry, which ends a recursion.
    private readonly Dictionary<IMethodSymbol, GeneratorFlow?> localFunctions = new(SymbolEqualityComparer.Default);
    private readonly Dictionary<IMethodSymbol, GeneratorFlow?> privateMethods;

    private readonly Dictionary<ISymbol, IOperation> initialValues = new(SymbolEqualityComparer.Default);
    private readonly HashSet<ISymbol> assigned = new(SymbolEqualityComparer.Default);

    private int depth;

    internal GeneratorBody(IOperation root, ForkingCalls calls, Action<GeneratorUse, GeneratorUse?> report, CancellationToken cancellationToken)
        : this(root, calls, report, new(SymbolEqualityComparer.Default), 0, cancellationToken) { }

    private GeneratorBody(IOperation root, ForkingCalls calls, Action<GeneratorUse, GeneratorUse?> report, Dictionary<IMethodSymbol, GeneratorFlow?> privateMethods, int depth, CancellationToken cancellationToken)
    {
        Model = root.SemanticModel!;
        Calls = calls;
        Report = report;
        CancellationToken = cancellationToken;
        this.privateMethods = privateMethods;
        this.depth = depth;
        foreach (var operation in root.DescendantsAndSelf())
        {
            if (operation is IVariableDeclaratorOperation { Symbol.IsRef: false } declarator && declarator.GetVariableInitializer() is IVariableInitializerOperation initializer)
                initialValues[declarator.Symbol] = initializer.Value;
            foreach (var target in GeneratorPath.AssignedBy(operation).Select(GeneratorPath.Of).OfType<GeneratorPath>().Where(static path => path.IsVariable))
                assigned.Add(target.Root);
        }
    }

    internal SemanticModel Model { get; }
    internal ForkingCalls Calls { get; }
    internal Action<GeneratorUse, GeneratorUse?> Report { get; }
    internal CancellationToken CancellationToken { get; }

    /// <summary>
    /// Follows a variable that is never assigned again to the variable it copies. Returns null for a copy of NoRandom.
    /// </summary>
    internal GeneratorPath? Resolve(GeneratorPath path)
    {
        // Code that is being typed can declare a variable in terms of itself.
        var followed = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        while (path.IsVariable && !assigned.Contains(path.Root) && initialValues.TryGetValue(path.Root, out var value) && followed.Add(path.Root))
        {
            if (GeneratorPath.IsNoRandom(value))
                return null;
            // A property can return another generator on each read, and a field can change between two reads.
            if (GeneratorPath.Of(value) is not { IsVariable: true } source || source.Root is not (ILocalSymbol or IParameterSymbol) || assigned.Contains(source.Root))
                return path;
            path = source;
        }
        return path;
    }

    /// <summary>Returns the flow of a local function or of a private method in the same file, or null if its body is unknown.</summary>
    internal GeneratorFlow? Helper(IMethodSymbol method, ControlFlowGraph caller)
    {
        if (!ForkingCalls.IsHelper(method))
            return null;
        return method.MethodKind == MethodKind.LocalFunction ? LocalFunction(method, caller) : PrivateMethod(method);
    }

    internal GeneratorFlow? LocalFunction(IMethodSymbol function, ControlFlowGraph caller)
    {
        // In code that is being typed, a misplaced brace can turn a method into a local function of other code.
        var scope = caller;
        while (scope is not null && !scope.LocalFunctions.Contains(function, SymbolEqualityComparer.Default))
            scope = scope.Parent;
        return scope is null ? null : Find(localFunctions, function, () => new GeneratorFlow(scope.GetLocalFunctionControlFlowGraph(function, CancellationToken), this));
    }

    private GeneratorFlow? PrivateMethod(IMethodSymbol method)
    {
        return Find(privateMethods, method, () =>
        {
            var declaration = (method.PartialImplementationPart ?? method).DeclaringSyntaxReferences.FirstOrDefault(reference => reference.SyntaxTree == Model.SyntaxTree);
            if (declaration is null || Model.GetOperation(declaration.GetSyntax(CancellationToken), CancellationToken) is not IMethodBodyOperation root)
                return null;
            // The method reports its own reuses when the analyzer visits it.
            return new GeneratorFlow(ControlFlowGraph.Create(root, CancellationToken), new GeneratorBody(root, Calls, static (_, _) => { }, privateMethods, depth, CancellationToken));
        });
    }

    private GeneratorFlow? Find(Dictionary<IMethodSymbol, GeneratorFlow?> flows, IMethodSymbol method, Func<GeneratorFlow?> create)
    {
        if (flows.TryGetValue(method, out var known))
            return known;
        if (depth == MaxDepth)
            return null;
        flows[method] = null;
        depth++;
        var flow = create();
        depth--;
        return flows[method] = flow;
    }
}
