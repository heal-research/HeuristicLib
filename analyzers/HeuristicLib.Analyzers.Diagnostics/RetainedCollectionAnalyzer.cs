using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace HEAL.HeuristicLib.Analyzers.Diagnostics;

/// <summary>Checks that configuration records keep value equality when they retain collections.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class RetainedCollectionAnalyzer : DiagnosticAnalyzer
{
    private const string DiagnosticId = "HLib0007";
    private const string Title = "Retain collections with value equality";

    private static readonly DiagnosticDescriptor Retained = new(
        DiagnosticId, Title,
        "Configuration record member '{0}' retains '{1}', which has no known value equality. Use ValueArray<T> or another concrete collection that implements IEquatable<T> of itself.",
        "Architecture", DiagnosticSeverity.Warning, isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor Enumerable = new(
        DiagnosticId, Title,
        "Configuration record '{0}' implements IEnumerable. Expose its items through a ValueArray<T> property instead.",
        "Architecture", DiagnosticSeverity.Warning, isEnabledByDefault: true);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Retained, Enumerable];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            var contract = start.Compilation.GetTypeByMetadataName(ExecutionTypes.ConfigurationNode);
            var equatable = start.Compilation.GetTypeByMetadataName("System.IEquatable`1");
            if (contract is not null && equatable is not null)
                start.RegisterSymbolAction(symbol => Analyze(symbol, contract, equatable), SymbolKind.NamedType);
        });
    }

    private static void Analyze(SymbolAnalysisContext context, INamedTypeSymbol contract, INamedTypeSymbol equatable)
    {
        var owner = (INamedTypeSymbol)context.Symbol;
        if (!owner.IsRecord || !IsConfiguration(owner, contract))
            return;

        // A configuration base that is enumerable is reported itself, so its derived records are not.
        var baseIsReported = owner.BaseType is INamedTypeSymbol parent && IsConfiguration(parent, contract) && IsEnumerable(parent);
        if (IsEnumerable(owner) && !baseIsReported)
            context.ReportDiagnostic(Diagnostic.Create(Enumerable, owner.Locations[0], owner.Name));

        // Roslyn associates automatic and positional properties with their storage fields.
        foreach (var field in owner.GetMembers().OfType<IFieldSymbol>())
        {
            if (field.IsStatic || (field.IsImplicitlyDeclared && field.AssociatedSymbol is null))
                continue;
            var member = field.AssociatedSymbol ?? field;
            if (FindViolation(field.Type, equatable) is ITypeSymbol violation)
                context.ReportDiagnostic(Diagnostic.Create(Retained, member.Locations[0], member.Name,
                    violation.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)));
        }
    }

    /// <summary>Returns the retained collection without value equality, which can be nested in the member's type.</summary>
    private static ITypeSymbol? FindViolation(ITypeSymbol type, INamedTypeSymbol equatable)
    {
        if (type is IArrayTypeSymbol)
            return type;
        if (type is not INamedTypeSymbol named || type.SpecialType == SpecialType.System_String)
            return null;

        var isCollection = IsEnumerable(named);
        if (isCollection && !HasValueEquality(named, equatable))
            return type;

        // These types hold values of their type arguments. Others, such as delegates, only mention them.
        var holdsArguments = isCollection || named.IsTupleType
            || named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T;
        return holdsArguments
            ? named.TypeArguments.Select(argument => FindViolation(argument, equatable)).FirstOrDefault(found => found is not null)
            : null;
    }

    private static bool IsConfiguration(INamedTypeSymbol type, INamedTypeSymbol contract)
    {
        return type.AllInterfaces.Contains(contract, SymbolEqualityComparer.Default);
    }

    private static bool IsEnumerable(INamedTypeSymbol type)
    {
        return type.SpecialType == SpecialType.System_Collections_IEnumerable
            || type.AllInterfaces.Any(i => i.SpecialType == SpecialType.System_Collections_IEnumerable);
    }

    private static bool HasValueEquality(INamedTypeSymbol type, INamedTypeSymbol equatable)
    {
        // The value behind an interface or an abstract class can be of a type that compares references.
        if (type.IsAbstract)
            return false;
        // ImmutableArray<T> implements IEquatable<T> but compares array references, as does ArraySegment<T>.
        for (var self = type; self is not null && !IsInSystemNamespace(self); self = self.BaseType)
        {
            if (type.AllInterfaces.Contains(equatable.Construct(self), SymbolEqualityComparer.Default))
                return true;
        }
        return false;
    }

    private static bool IsInSystemNamespace(INamedTypeSymbol type)
    {
        var root = type.ContainingNamespace;
        while (root is { IsGlobalNamespace: false, ContainingNamespace.IsGlobalNamespace: false })
            root = root.ContainingNamespace;
        return root?.Name == "System";
    }
}
