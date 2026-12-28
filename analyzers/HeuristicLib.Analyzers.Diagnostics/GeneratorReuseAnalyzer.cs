using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.FlowAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace HEAL.HeuristicLib.Analyzers.Diagnostics;

/// <summary>Checks that no random number generator reaches two calls that may fork it, because both would draw the same numbers.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class GeneratorReuseAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "HLib0008";
    private const string Title = "Give every call its own random number generator";

    private static readonly DiagnosticDescriptor Reused = new(
        DiagnosticId, Title,
        "'{0}' was already passed to '{1}' in line {2}, and both calls may draw the same numbers. Fork the generator once for each call, for example by the operator's name.",
        "Architecture", DiagnosticSeverity.Warning, isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor Repeated = new(
        DiagnosticId, Title,
        "'{0}' is passed to '{1}' again in every repetition, which may draw the same numbers. Fork the generator by the index of the repetition.",
        "Architecture", DiagnosticSeverity.Warning, isEnabledByDefault: true);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Reused, Repeated];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            if (ForkingCalls.Create(start.Compilation) is ForkingCalls calls)
                start.RegisterOperationBlockAction(block => Analyze(block, calls));
        });
    }

    private static void Analyze(OperationBlockAnalysisContext context, ForkingCalls calls)
    {
        // A constructor has one graph for its initializer and its body, which are separate operation blocks.
        var reported = new HashSet<Location>();
        // Building the graph is the expensive part, and few blocks contain a call that matters.
        foreach (var block in context.OperationBlocks.Where(block => block.DescendantsAndSelf().OfType<IInvocationOperation>().Any(calls.MayReachFork)))
            new GeneratorFlow(context.GetControlFlowGraph(block), new GeneratorBody(block, calls, Report, context.CancellationToken)).Check();

        void Report(GeneratorUse use, GeneratorUse? earlier)
        {
            var location = use.Argument.Syntax.GetLocation();
            if (!reported.Add(location))
                return;
            var generator = use.Argument.Value.Syntax.ToString();
            context.ReportDiagnostic(earlier is null
                ? Diagnostic.Create(Repeated, location, generator, use.Method.Name)
                : Diagnostic.Create(Reused, location, [earlier.Argument.Syntax.GetLocation()], generator, earlier.Method.Name,
                    earlier.Argument.Syntax.GetLocation().GetLineSpan().StartLinePosition.Line + 1));
        }
    }
}

/// <summary>Recognizes the calls that may fork the generator they receive.</summary>
internal sealed class ForkingCalls
{
    private readonly INamedTypeSymbol generator;
    private readonly ImmutableArray<INamedTypeSymbol> executed;
    private readonly ImmutableArray<INamedTypeSymbol> configured;
    private readonly ImmutableArray<INamedTypeSymbol> helpers;
    private readonly ImmutableArray<INamedTypeSymbol> repeating;

    private ForkingCalls(Compilation compilation, INamedTypeSymbol generator)
    {
        this.generator = generator;
        executed = Find(ExecutionTypes.ExecutionNode, "HEAL.HeuristicLib.IProblem", "HEAL.HeuristicLib.Execution.IInvocation`1");
        configured = Find(ExecutionTypes.ConfigurationNode);
        helpers = Find("HEAL.HeuristicLib.Execution.BatchExecution", "HEAL.HeuristicLib.Operators.WeightedRouter`1");
        repeating = [.. helpers, .. Find("System.Linq.Enumerable", "System.Linq.ParallelEnumerable", "System.Linq.AsyncEnumerable", "System.Linq.ImmutableArrayExtensions",
            "System.Collections.Generic.List`1", "System.Collections.Immutable.ImmutableList`1", "System.Array", "System.Threading.Tasks.Parallel")];

        ImmutableArray<INamedTypeSymbol> Find(params string[] names)
        {
            // Two assemblies define AsyncEnumerable, and both are in use.
            return [.. names.SelectMany(name => compilation.GetTypesByMetadataName(name))];
        }
    }

    internal static ForkingCalls? Create(Compilation compilation)
    {
        return compilation.GetTypeByMetadataName("HEAL.HeuristicLib.IRandomNumberGenerator") is INamedTypeSymbol generator
            ? new ForkingCalls(compilation, generator)
            : null;
    }

    /// <summary>Returns whether the call passes a generator to a method that may fork it, or to a helper whose body tells.</summary>
    internal bool MayReachFork(IInvocationOperation call)
    {
        return call.Arguments.Any(IsGenerator) && (MayFork(call.TargetMethod) || IsHelper(call.TargetMethod));
    }

    /// <summary>Returns whether the method can only be called from the code around it, so that its body tells what it does with a generator.</summary>
    internal static bool IsHelper(IMethodSymbol method)
    {
        return method.MethodKind == MethodKind.LocalFunction || method is { MethodKind: MethodKind.Ordinary, DeclaredAccessibility: Accessibility.Private };
    }

    internal bool IsGenerator(IArgumentOperation argument)
    {
        return argument.Parameter is IParameterSymbol parameter && Is(parameter.Type, generator);
    }

    /// <summary>Returns whether the call runs its delegate arguments once per item.</summary>
    internal bool RepeatsDelegates(IMethodSymbol method)
    {
        return IsOneOf(method.ContainingType, repeating) && method.Name != nameof(Parallel.Invoke);
    }

    // Operators, algorithms and problems offer their operations as public instance methods, and leave their steps to
    // overridable ones. Any other method with a generator is a helper, and a static one is the drawing core of an operator.
    internal bool MayFork(IMethodSymbol method)
    {
        if (IsOneOf(method.ContainingType, helpers))
            return method.DeclaredAccessibility == Accessibility.Public;
        if (Receiver(method) is ITypeSymbol receiver)
            return executed.Any(contract => Is(receiver, contract));
        return !method.IsStatic && (method.DeclaredAccessibility == Accessibility.Public || method.IsAbstract || method.IsVirtual || method.IsOverride)
            && !HandlesOneCandidate(method) && executed.Concat(configured).Any(contract => Is(method.ContainingType, contract));
    }

    // The batch methods of the single-candidate bases fork by position and pass each fork to such a method, which draws from it.
    private static bool HandlesOneCandidate(IMethodSymbol method)
    {
        while (method.OverriddenMethod is IMethodSymbol overridden)
            method = overridden;
        return method.ContainingType.Name.StartsWith("SingleCandidate", StringComparison.Ordinal)
            && method.ContainingNamespace.ToDisplayString() == "HEAL.HeuristicLib.Operators";
    }

    // Extensions on a configuration start a run. Repeating a run with the same generator is a documented way to replay it.
    private static ITypeSymbol? Receiver(IMethodSymbol method)
    {
        if (method.IsExtensionMethod)
            return method.Parameters[0].Type;
        return method.IsStatic ? null : method.ContainingType.ExtensionParameter?.Type;
    }

    private static bool IsOneOf(INamedTypeSymbol type, ImmutableArray<INamedTypeSymbol> types)
    {
        return types.Contains(type.OriginalDefinition, SymbolEqualityComparer.Default);
    }

    private static bool Is(ITypeSymbol type, INamedTypeSymbol contract)
    {
        return type is ITypeParameterSymbol parameter
            ? parameter.ConstraintTypes.Any(constraint => Is(constraint, contract))
            : type.AllInterfaces.Prepend(type).Any(candidate => SymbolEqualityComparer.Default.Equals(candidate.OriginalDefinition, contract));
    }
}

/// <summary>A generator that a call receives as an argument.</summary>
internal sealed class GeneratorUse(GeneratorPath path, IArgumentOperation argument, IMethodSymbol method)
{
    internal GeneratorPath Path => path;
    internal IArgumentOperation Argument => argument;
    internal IMethodSymbol Method => method;
}
