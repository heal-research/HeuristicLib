using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace HEAL.HeuristicLib.Analyzers.Diagnostics;

/// <summary>Recognizes expressions that denote the current instance.</summary>
internal static class CurrentInstance
{
    /// <summary>Returns whether the expression is <c>this</c> or <c>base</c>, also behind parentheses, null suppression or a cast.</summary>
    /// <remarks>Only a user-defined conversion can turn a cast of the current instance into another object, such as a child.</remarks>
    internal static bool Is(ExpressionSyntax expression, SemanticModel model, CancellationToken cancellationToken)
    {
        return expression switch
        {
            ThisExpressionSyntax or BaseExpressionSyntax => true,
            ParenthesizedExpressionSyntax parentheses => Is(parentheses.Expression, model, cancellationToken),
            PostfixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.SuppressNullableWarningExpression } suppression
                => Is(suppression.Operand, model, cancellationToken),
            BinaryExpressionSyntax { RawKind: (int)SyntaxKind.AsExpression } conversion => Is(conversion.Left, model, cancellationToken),
            CastExpressionSyntax cast
                => Is(cast.Expression, model, cancellationToken) && !IsUserDefinedConversion(cast, model, cancellationToken),
            _ => false
        };
    }

    private static bool IsUserDefinedConversion(CastExpressionSyntax cast, SemanticModel model, CancellationToken cancellationToken)
    {
        var type = model.GetTypeInfo(cast.Type, cancellationToken).Type;
        return type is not null && model.ClassifyConversion(cast.Expression, type, isExplicitInSource: true).IsUserDefined;
    }
}
