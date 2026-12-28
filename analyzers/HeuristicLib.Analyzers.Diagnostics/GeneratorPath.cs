using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace HEAL.HeuristicLib.Analyzers.Diagnostics;

/// <summary>
/// Names a generator by the variable it is read from and the members on the way to it, such as <c>invocation</c>, <c>Random</c>.
/// </summary>
internal sealed class GeneratorPath
{
    private readonly ImmutableArray<ISymbol> symbols;

    private GeneratorPath(ImmutableArray<ISymbol> symbols)
    {
        this.symbols = symbols;
    }

    /// <summary>Returns the path an expression reads or writes, or null for a computed value such as a fork.</summary>
    internal static GeneratorPath? Of(IOperation? operation)
    {
        return operation switch
        {
            ILocalReferenceOperation local => new([local.Local]),
            IParameterReferenceOperation parameter => new([parameter.Parameter]),
            IInstanceReferenceOperation { ReferenceKind: InstanceReferenceKind.ContainingTypeInstance, Type: ITypeSymbol type } => new([type.OriginalDefinition]),
            IFieldReferenceOperation field => Member(field),
            IPropertyReferenceOperation { Arguments.IsEmpty: true } property when !IsNoRandom(property) => Member(property),
            IConversionOperation { OperatorMethod: null } conversion => Of(conversion.Operand),
            IDeclarationExpressionOperation declaration => Of(declaration.Expression),
            _ => null
        };
    }

    internal static GeneratorPath Of(ISymbol variable) => new([variable]);

    /// <summary>Returns the variables and members that the operation assigns.</summary>
    internal static IEnumerable<IOperation> AssignedBy(IOperation operation)
    {
        return operation switch
        {
            IAssignmentOperation assignment => Targets(assignment.Target),
            IInvocationOperation call => Targets(call.Arguments),
            IObjectCreationOperation creation => Targets(creation.Arguments),
            _ => []
        };
    }

    private static IEnumerable<IOperation> Targets(ImmutableArray<IArgumentOperation> arguments)
    {
        return arguments.Where(static argument => argument.Parameter?.RefKind is RefKind.Ref or RefKind.Out).Select(static argument => argument.Value);
    }

    private static IEnumerable<IOperation> Targets(IOperation target)
    {
        return target switch
        {
            ITupleOperation tuple => tuple.Elements.SelectMany(Targets),
            IDeclarationExpressionOperation declaration => Targets(declaration.Expression),
            _ => [target]
        };
    }

    // Drawing from NoRandom fails, so its calls cannot repeat any numbers. Test helpers forward it under the same name.
    internal static bool IsNoRandom(IOperation operation)
    {
        return operation is IPropertyReferenceOperation { Property.Name: "NoRandom" } or IConversionOperation { OperatorMethod: null, Operand: IPropertyReferenceOperation { Property.Name: "NoRandom" } };
    }

    /// <summary>The variable that the path starts at.</summary>
    internal ISymbol Root => symbols[0];

    /// <summary>Returns whether the path is a variable without any members.</summary>
    internal bool IsVariable => symbols.Length == 1;

    private static GeneratorPath? Member(IMemberReferenceOperation reference)
    {
        // One body has one instance, which this and base both name.
        if (reference.Instance is null or IInstanceReferenceOperation { ReferenceKind: InstanceReferenceKind.ContainingTypeInstance })
            return new([reference.Member]);
        return Of(reference.Instance) is GeneratorPath owner ? new(owner.symbols.Add(reference.Member)) : null;
    }

    /// <summary>Returns whether writing this path changes what the other path reads.</summary>
    internal bool Covers(GeneratorPath other)
    {
        return symbols.Length <= other.symbols.Length && symbols.SequenceEqual(other.symbols.Take(symbols.Length), SymbolEqualityComparer.Default);
    }

    internal bool IsSame(GeneratorPath other) => symbols.Length == other.symbols.Length && Covers(other);

    /// <summary>Returns whether the path starts at a variable that the syntax declares.</summary>
    internal bool IsDeclaredIn(SyntaxNode syntax)
    {
        return symbols[0].DeclaringSyntaxReferences.Any(declaration => declaration.SyntaxTree == syntax.SyntaxTree && syntax.Span.Contains(declaration.Span));
    }

    /// <summary>Returns whether the path starts at a parameter or local variable of the function.</summary>
    internal bool StartsIn(IMethodSymbol function)
    {
        for (var owner = symbols[0].ContainingSymbol; owner is not null; owner = owner.ContainingSymbol)
        {
            if (SymbolEqualityComparer.Default.Equals(owner, function))
                return true;
        }
        return false;
    }
}
