using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace HEAL.HeuristicLib.Analyzers.Diagnostics;

/// <summary>Checks stored configuration members even when their author uses no generation attributes.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ParameterCompletenessAnalyzer : DiagnosticAnalyzer
{
    private static readonly DiagnosticDescriptor Missing = new(
        "HLib0004", "Declare stored configuration values",
        "Stored member '{0}' has no parameter returned by GetParameters()",
        "Architecture", DiagnosticSeverity.Warning, isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor MissingBase = new(
        "HLib0005", "Include inherited configuration parameters",
        "Return base.GetParameters() as part of the parameters of '{0}'",
        "Architecture", DiagnosticSeverity.Warning, isEnabledByDefault: true);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Missing, MissingBase];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            var contract = start.Compilation.GetTypeByMetadataName("HEAL.HeuristicLib.IConfigurationNode");
            if (contract is not null)
                start.RegisterSymbolAction(symbol => Analyze(symbol, contract), SymbolKind.NamedType);
        });
    }

    private static void Analyze(SymbolAnalysisContext context, INamedTypeSymbol contract)
    {
        var owner = (INamedTypeSymbol)context.Symbol;
        if (owner.TypeKind == TypeKind.Interface || !owner.AllInterfaces.Contains(contract, SymbolEqualityComparer.Default))
            return;

        // Identity-based leaves such as counters and analyzers need not describe their runtime dependencies.
        if (!owner.IsRecord && owner.TypeKind != TypeKind.Struct && !DeclaresParameters(owner))
            return;

        var method = owner.GetMembers().OfType<IMethodSymbol>().FirstOrDefault(m =>
            !m.IsStatic && m.Arity == 0 && m.Parameters.IsEmpty
            && (m.Name == "GetParameters" || m.ExplicitInterfaceImplementations.Any(i => i.Name == "GetParameters")));
        var token = context.CancellationToken;
        var returned = new HashSet<string>(StringComparer.Ordinal);
        if (method is not null)
        {
            if (method.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(token) is not MethodDeclarationSyntax syntax)
                return;
            var expression = syntax.ExpressionBody?.Expression
                ?? (syntax.Body?.Statements.Count == 1 && syntax.Body.Statements[0] is ReturnStatementSyntax statement ? statement.Expression : null);
            // Custom implementations can compute a list in a helper. Only check declarations we can follow.
            if (expression is null || !Read(expression, context, returned, new HashSet<ISymbol>(SymbolEqualityComparer.Default)))
                return;
            if (method.OverriddenMethod is IMethodSymbol { IsAbstract: false } && !expression.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>().Any(IsBaseCall))
                context.ReportDiagnostic(Diagnostic.Create(MissingBase, method.Locations[0], owner.Name));
        }

        // Roslyn associates automatic and positional properties with their storage fields.
        foreach (var field in owner.GetMembers().OfType<IFieldSymbol>())
        {
            if (field.IsStatic || field.IsConst || (field.IsImplicitlyDeclared && field.AssociatedSymbol is null))
                continue;
            var member = field.AssociatedSymbol ?? field;
            if (member is IEventSymbol || returned.Contains(member.Name)
                || (member is IFieldSymbol && IsBackingField(field, returned, token)))
                continue;
            context.ReportDiagnostic(Diagnostic.Create(Missing, member.Locations[0], member.Name));
        }
    }

    private static bool IsBackingField(IFieldSymbol field, HashSet<string> returned, CancellationToken token)
    {
        foreach (var name in returned)
        {
            foreach (var property in field.ContainingType.GetMembers(name).OfType<IPropertySymbol>())
            {
                if (property.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(token) is not PropertyDeclarationSyntax syntax)
                    continue;
                var getter = syntax.AccessorList?.Accessors.FirstOrDefault(a => a.IsKind(SyntaxKind.GetAccessorDeclaration));
                var value = syntax.ExpressionBody?.Expression ?? getter?.ExpressionBody?.Expression;
                if (getter?.Body?.Statements.Count == 1 && getter.Body.Statements[0] is ReturnStatementSyntax statement)
                    value = statement.Expression;
                if (value is MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } access)
                    value = access.Name;
                if (value is IdentifierNameSyntax identifier && identifier.Identifier.ValueText == field.Name)
                    return true;
            }
        }
        return false;
    }

    private static bool DeclaresParameters(INamedTypeSymbol owner)
    {
        for (var type = owner; type is not null; type = type.BaseType)
        {
            if (type.GetMembers("GetParameters").Length > 0 || type.GetMembers("Parameters").Length > 0)
                return true;
        }
        return false;
    }

    private static bool IsBaseCall(InvocationExpressionSyntax call)
    {
        return call.Expression is MemberAccessExpressionSyntax { Expression: BaseExpressionSyntax, Name.Identifier.ValueText: "GetParameters" };
    }

    // Follow the returned collection through static lists and typed descriptors to their declared names.
    private static bool Read(ExpressionSyntax expression, SymbolAnalysisContext context, HashSet<string> names, HashSet<ISymbol> visited)
    {
        if (expression is InvocationExpressionSyntax call)
            return IsBaseCall(call);
        // The generator builds a list on first use when it holds handwritten descriptors, and checks each of them.
        if (expression is AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.CoalesceAssignmentExpression } lazy)
            return Read(lazy.Right, context, names, visited);
        if (expression is BinaryExpressionSyntax { RawKind: (int)SyntaxKind.CoalesceExpression, Right: ThrowExpressionSyntax } required)
            return Read(required.Left, context, names, visited);
        if (expression is CollectionExpressionSyntax collection)
            return collection.Elements.All(item => item switch
            {
                ExpressionElementSyntax element => Read(element.Expression, context, names, visited),
                SpreadElementSyntax spread => Read(spread.Expression, context, names, visited),
                _ => false
            });

        var token = context.CancellationToken;
        var owner = (INamedTypeSymbol)context.Symbol;
        if (expression is BaseObjectCreationExpressionSyntax { ArgumentList.Arguments.Count: > 0 } creation)
        {
            var declared = creation.ArgumentList.Arguments[0].Expression switch
            {
                InvocationExpressionSyntax { Expression: IdentifierNameSyntax { Identifier.ValueText: "nameof" }, ArgumentList.Arguments.Count: 1 } name
                    => name.ArgumentList.Arguments[0].Expression.GetLastToken().ValueText,
                LiteralExpressionSyntax literal => literal.Token.Value as string,
                IdentifierNameSyntax constant => owner.GetMembers(constant.Identifier.ValueText).OfType<IFieldSymbol>()
                    .FirstOrDefault()?.ConstantValue as string,
                _ => null
            };
            if (declared is null)
                return false;
            names.Add(declared);
            return true;
        }

        // An owner can qualify its own members, as in Consumer.Parameters.
        if (expression is MemberAccessExpressionSyntax { Expression: SimpleNameSyntax qualifier } access
            && qualifier.Identifier.ValueText == owner.Name && qualifier.Arity == owner.Arity)
            expression = access.Name;
        if (expression is not IdentifierNameSyntax identifier)
            return false;
        var symbol = owner.GetMembers(identifier.Identifier.ValueText).FirstOrDefault();
        if (symbol is null || !symbol.IsStatic)
            return false;
        if (!visited.Add(symbol))
            return true;
        var value = symbol.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(token) switch
        {
            PropertyDeclarationSyntax property => property.Initializer?.Value ?? property.ExpressionBody?.Expression,
            VariableDeclaratorSyntax variable => variable.Initializer?.Value,
            _ => null
        };
        return value is not null && Read(value, context, names, visited);
    }
}
