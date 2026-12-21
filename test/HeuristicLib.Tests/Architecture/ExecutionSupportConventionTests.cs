using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static HEAL.HeuristicLib.Tests.Architecture.SourceCompilation;

namespace HEAL.HeuristicLib.Tests.Architecture;

// A core implementation of IConfigurationNode.Supports either accepts every execution or hands the execution
// unchanged to the static SupportsExecution predicate its own type declares.
// Catalog matching answers a slot without an instance: it takes the type that declares the implementation the
// interface map selects, treats the default and Operator`2 as accepting every execution, and otherwise calls
// the predicate declared in that type. A body that checked anything else, or a predicate that was missing, inherited,
// overloaded or not static, would let matching and resolution answer differently while every other test passes.
public sealed class ExecutionSupportConventionTests
{
    private const string PredicateName = "SupportsExecution";

    private static readonly CSharpCompilation MainCompilation = CreateMainCompilation(FindRepositoryRoot()).Compilation;

    private static readonly IMethodSymbol Supports = Contract("HEAL.HeuristicLib.Execution.IConfigurationNode")
        .GetMembers("Supports").OfType<IMethodSymbol>().Single();

    private static readonly string[] Unconditional =
        [Owner(Supports), Contract("HEAL.HeuristicLib.Operators.Operator`2").ToDisplayString()];

    private static readonly IMethodSymbol[] Implementations =
        [.. TypesIn(MainCompilation.Assembly.GlobalNamespace)
            .SelectMany(type => type.GetMembers().OfType<IMethodSymbol>())
            .Where(Implements)];

    public static TheoryData<string> PredicateOwners =>
        [.. Implementations.Select(Owner).Where(owner => !Unconditional.Contains(owner))];

    [Fact]
    public void OnlyTheDefaultAndTheAgnosticOperator_AcceptEveryExecution()
    {
        Implementations.Where(method => Returned(method).IsKind(SyntaxKind.TrueLiteralExpression)).Select(Owner)
            .ShouldBe(Unconditional, ignoreOrder: true);
    }

    [Theory]
    [MemberData(nameof(PredicateOwners))]
    public void ItsSupports_ForwardsTheExecutionToThePredicateItDeclares(string owner)
    {
        var supports = Implementations.Single(method => Owner(method) == owner);
        var predicate = supports.ContainingType.GetMembers(PredicateName).ShouldHaveSingleItem(owner)
            .ShouldBeAssignableTo<IMethodSymbol>(owner);
        predicate.IsStatic.ShouldBeTrue(owner);
        predicate.DeclaredAccessibility.ShouldBe(Accessibility.Internal, owner);
        predicate.ReturnType.SpecialType.ShouldBe(SpecialType.System_Boolean, owner);
        SymbolEqualityComparer.Default.Equals(predicate.Parameters.ShouldHaveSingleItem(owner).Type,
            Supports.Parameters[0].Type).ShouldBeTrue(owner);

        var call = Returned(supports).ShouldBeOfType<InvocationExpressionSyntax>(owner);
        var model = MainCompilation.GetSemanticModel(call.SyntaxTree);
        var target = model.GetSymbolInfo(call, TestContext.Current.CancellationToken).Symbol;
        SymbolEqualityComparer.Default.Equals(target?.OriginalDefinition, predicate).ShouldBeTrue(owner);
        var argument = call.ArgumentList.Arguments.ShouldHaveSingleItem(owner).Expression;
        var forwarded = model.GetSymbolInfo(argument, TestContext.Current.CancellationToken).Symbol;
        SymbolEqualityComparer.Default.Equals(forwarded, supports.Parameters[0]).ShouldBeTrue(owner);
    }

    // Whether the interface map can select this method for Supports. An override takes the slot of the method
    // it overrides, which is the implementation the catalog reads at run time.
    private static bool Implements(IMethodSymbol method)
    {
        return SymbolEqualityComparer.Default.Equals(method, Supports)
            || method.ExplicitInterfaceImplementations.Contains(Supports, SymbolEqualityComparer.Default)
            || SymbolEqualityComparer.Default.Equals(method.ContainingType.FindImplementationForInterfaceMember(Supports), method)
            || (method.OverriddenMethod is not null && Implements(method.OverriddenMethod.OriginalDefinition));
    }

    private static ExpressionSyntax? Returned(IMethodSymbol method)
    {
        return method.DeclaringSyntaxReferences.ShouldHaveSingleItem().GetSyntax() switch
        {
            MethodDeclarationSyntax { ExpressionBody: ArrowExpressionClauseSyntax body } => body.Expression,
            MethodDeclarationSyntax { Body.Statements: [ReturnStatementSyntax statement] } => statement.Expression,
            _ => null
        };
    }

    private static string Owner(IMethodSymbol method) => method.ContainingType.ToDisplayString();

    private static IEnumerable<INamedTypeSymbol> TypesIn(INamespaceOrTypeSymbol container)
    {
        foreach (var type in container.GetTypeMembers())
        {
            yield return type;
            foreach (var nested in TypesIn(type))
                yield return nested;
        }

        if (container is INamespaceSymbol ns)
        {
            foreach (var type in ns.GetNamespaceMembers().SelectMany(TypesIn))
                yield return type;
        }
    }

    private static INamedTypeSymbol Contract(string metadataName)
    {
        return MainCompilation.Assembly.GetTypeByMetadataName(metadataName).ShouldNotBeNull();
    }
}
