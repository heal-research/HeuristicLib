using HEAL.HeuristicLib.Tests.Architecture;
using Microsoft.CodeAnalysis;

namespace HEAL.HeuristicLib.Tests.TestSupport;

internal static class OperatorContractGuard
{
    private static readonly Lazy<(Compilation Compilation, INamedTypeSymbol[] PublicTypes)> Core = new(() =>
    {
        var compilation = SourceCompilation.CreateMainCompilation(SourceCompilation.FindRepositoryRoot()).Compilation;
        var publicTypes = compilation.GetSymbolsWithName(static _ => true, SymbolFilter.Type)
            .OfType<INamedTypeSymbol>()
            .Where(type => !type.IsAbstract && IsPubliclyVisible(type))
            .ToArray();
        return (compilation, publicTypes);
    });

    // The representations of the core package that ship operators of their own.
    internal static bool IsRepresentation(string ns) => ns is
        "HEAL.HeuristicLib.BoolVectors" or "HEAL.HeuristicLib.IntegerVectors" or "HEAL.HeuristicLib.Permutations" or
        "HEAL.HeuristicLib.RealVectors" or "HEAL.HeuristicLib.SymbolicRegression";

    internal static void AssertListed<TOperation, TCandidate>(
        Func<string, bool> includesNamespace, IEnumerable<Type> fixtureTypes, IReadOnlyDictionary<Type, string> exemptions)
        where TOperation : IOperation<TOperation>
    {
        var (compilation, publicTypes) = Core.Value;
        var operatorContract = compilation.GetTypeByMetadataName(typeof(IOperator<,>).FullName!).ShouldNotBeNull();
        var operation = compilation.GetTypeByMetadataName(typeof(TOperation).FullName!).ShouldNotBeNull();
        var candidate = compilation.GetTypeByMetadataName(typeof(TCandidate).FullName!).ShouldNotBeNull();

        foreach (var reason in exemptions.Values)
            reason.ShouldNotBeNullOrWhiteSpace();

        var listed = fixtureTypes.Concat(exemptions.Keys).Select(type =>
            (type.IsConstructedGenericType ? type.GetGenericTypeDefinition() : type).FullName);
        // An operator with a candidate type parameter needs a fixture or an exemption for this candidate.
        var applicable = publicTypes
            .Where(type => includesNamespace(type.ContainingNamespace.ToDisplayString()))
            .Where(type => type.AllInterfaces.Any(contract =>
                SymbolEqualityComparer.Default.Equals(contract.OriginalDefinition, operatorContract) &&
                SymbolEqualityComparer.Default.Equals(contract.TypeArguments[0], operation) &&
                (SymbolEqualityComparer.Default.Equals(contract.TypeArguments[1], candidate) ||
                 contract.TypeArguments[1] is ITypeParameterSymbol)))
            .Select(MetadataName)
            .ToArray();

        applicable.ShouldNotBeEmpty();
        applicable.Except(listed, StringComparer.Ordinal).Order(StringComparer.Ordinal).ShouldBeEmpty();
    }

    private static bool IsPubliclyVisible(INamedTypeSymbol type)
    {
        return type.DeclaredAccessibility == Accessibility.Public &&
            (type.ContainingType is null || IsPubliclyVisible(type.ContainingType));
    }

    private static string MetadataName(INamedTypeSymbol type)
    {
        return type.ContainingType is not null
            ? $"{MetadataName(type.ContainingType)}+{type.MetadataName}"
            : $"{type.ContainingNamespace.ToDisplayString()}.{type.MetadataName}";
    }
}
