#:package Microsoft.CodeAnalysis.CSharp@5.9.0

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

// Run at the repository root. Count source declarations, including generic definitions just once.
// Matching a getter and a with expression says nothing about wire format or construction.
var owners = Directory.EnumerateFiles("src", "*.cs", SearchOption.AllDirectories)
    .Where(path => !path.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
    .Select(path => CSharpSyntaxTree.ParseText(File.ReadAllText(path), path: path))
    .SelectMany(tree => tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>())
    .Select(owner => (Owner: owner, Descriptors: owner.Members.OfType<PropertyDeclarationSyntax>()
        .Where(p => p.Modifiers.Any(SyntaxKind.StaticKeyword) &&
            p.Type is GenericNameSyntax { Identifier.ValueText: "Parameter" or "SettingParameter" or "ListParameter" or "ReferenceListParameter" })
        .ToArray()))
    .Where(row => row.Descriptors.Length > 0)
    .ToArray();

var descriptors = owners.SelectMany(row => row.Descriptors).ToArray();
Console.WriteLine($"{owners.Length} declaring type blocks, {descriptors.Length} static descriptor properties");
var direct = descriptors.Where(IsDirect).ToArray();
Console.WriteLine($"{direct.Length} direct descriptor declarations span {direct.Sum(DeclarationLines)} lines");
foreach (var group in descriptors.GroupBy(p => ((GenericNameSyntax)p.Type).Identifier.ValueText).OrderBy(g => g.Key))
    Console.WriteLine($"{group.Key}: {group.Count(IsDirect)} direct of {group.Count()}");
Console.WriteLine($"All direct: {owners.Count(row => row.Descriptors.All(IsDirect))} type blocks");
Console.WriteLine($"Generic: {owners.Count(row => row.Owner.Arity > 0)}");
Console.WriteLine($"Nested: {owners.Count(row => row.Owner.Parent is TypeDeclarationSyntax)}");
Console.WriteLine($"Override GetParameters: {owners.Count(row => row.Owner.Members.OfType<MethodDeclarationSyntax>()
    .Any(m => m.Identifier.ValueText == "GetParameters" && m.Modifiers.Any(SyntaxKind.OverrideKeyword)))}");

if (args.Contains("--exceptions"))
    foreach (var descriptor in descriptors.Where(p => !IsDirect(p)).OrderBy(p => p.SyntaxTree.FilePath))
        Console.WriteLine($"{descriptor.SyntaxTree.FilePath} {descriptor.Identifier}");

static int DeclarationLines(PropertyDeclarationSyntax property)
{
    var lines = property.GetLocation().GetLineSpan();
    return lines.EndLinePosition.Line - lines.StartLinePosition.Line + 1;
}

static bool IsDirect(PropertyDeclarationSyntax property)
{
    if (property.Initializer?.Value is not BaseObjectCreationExpressionSyntax
        { Initializer: null, ArgumentList.Arguments: [var name, var get, var set] })
        return false;
    if (name.Expression is not InvocationExpressionSyntax
        { Expression: IdentifierNameSyntax { Identifier.ValueText: "nameof" }, ArgumentList.Arguments: [{ Expression: IdentifierNameSyntax member }] })
        return false;
    if (get.Expression is not SimpleLambdaExpressionSyntax getter ||
        set.Expression is not ParenthesizedLambdaExpressionSyntax { ParameterList.Parameters: [var node, var value] } setter)
        return false;

    var slot = member.Identifier.ValueText;
    var read = SyntaxFactory.ParseExpression($"{getter.Parameter.Identifier}.{slot}");
    var write = SyntaxFactory.ParseExpression($"{node.Identifier} with {{ {slot} = {value.Identifier} }}");
    return property.Identifier.ValueText == slot + "Parameter" &&
        SyntaxFactory.AreEquivalent(read, getter.Body) && SyntaxFactory.AreEquivalent(write, setter.Body);
}
