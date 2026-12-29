#:package Microsoft.CodeAnalysis.CSharp.Workspaces@5.9.0
#:package Microsoft.CodeAnalysis.Workspaces.MSBuild@5.9.0
#:property PublishAot=false

// Lists the C# sites that the symbolic regression overhaul touches, resolved through the compiler.
//
//   migration-scan.cs <solution> [<output.tsv>]
//
// It counts creations and member references. A type name alone, such as a parameter type, is listed only for
// OperationSymbol. The exit code is 0 only if every project loads, compiles and resolves the watched names.

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.MSBuild;
using Microsoft.CodeAnalysis.Operations;

const string expressions = "HEAL.HeuristicLib.Encodings.SymbolicExpressions";
const string learning = "HEAL.HeuristicLib.MachineLearning";
const string problems = "HEAL.HeuristicLib.Problems.MachineLearning";

// Members whose references are listed, as "type.member". A type alone lists its type references.
var members = new Dictionary<string, string>
{
    [$"{expressions}.ExpressionDraft.Constant"] = "adjustable draft constant",
    [$"{expressions}.Symbols.Constant"] = "adjustable symbol",
    [$"{expressions}.ExpressionDraft.FixedConstant"] = "fixed draft constant",
    [$"{expressions}.Symbols.FixedConstant"] = "fixed symbol",
    [$"{expressions}.ExpressionTree.Complexity"] = "tree Complexity alias",
    [$"{expressions}.ExpressionMetrics.Complexity"] = "complexity metric",
    [$"{expressions}.Symbols.Variable"] = "variable symbol",
    [$"{expressions}.VariableSymbol.SelectionWeights"] = "variable weights",
    [$"{expressions}.ExpressionTreeSearchSpace.SelectionWeights"] = "space weights",
    [$"{learning}.SymbolicRegressorExtensions.ToRegressor"] = "raw predictor",
    [$"{learning}.LinearlyScaledRegressorExtensions.FitLinearScaling"] = "calibrated predictor",
    [$"{learning}.LinearlyScaledRegressor.Fit"] = "calibrated predictor",
    [$"{expressions}.ExpressionEvaluationExtensions.Evaluate"] = "raw evaluation",
    [$"{expressions}.ExpressionEvaluationExtensions.EvaluateSingleRow"] = "raw evaluation",
};
var types = new Dictionary<string, string>
{
    [$"{expressions}.OperationSymbol"] = "OperationSymbol reference",
};
var created = new Dictionary<string, string>
{
    [$"{expressions}.ExpressionTreeSearchSpace"] = "search space",
    [$"{expressions}.EvolvableConstantSymbol"] = "adjustable symbol",
    [$"{expressions}.FixedConstantSymbol"] = "fixed symbol",
    [$"{expressions}.VariableSymbol"] = "variable symbol",
    [$"{expressions}.NumericConstantExpressionNode"] = "constant node",
    [$"{learning}.SymbolicRegressor"] = "raw predictor",
    [$"{problems}.SymbolicRegressionProblem"] = "regression problem",
};
// Every member of these types reads or writes expression text.
string[] textTypes = ["InfixExpressionParser", "InfixExpressionFormattingExtensions", "CSharpExpressionFormattingExtensions", "PythonExpressionFormattingExtensions", "LatexExpressionFormattingExtensions", "ExpressionFormatters"];
var watchedNames = members.Keys.Concat(types.Keys).Concat(created.Keys).Select(name => name[(name.LastIndexOf('.') + 1)..]).ToHashSet();
string[] leadCalls = ["Constant", "FixedConstant", "WithConstants", "GetConstants", "ToRegressor"];
string[] leadFiles = ["SymbolicExpressions", "SymbolicRegression", "ExpressionTreeSearchSpace", "ExpressionDraft"];
string[] leadCreations = ["ExpressionTreeSearchSpace", "SymbolicRegressionProblem", "EvolvableConstantSymbol", "FixedConstantSymbol"];

if (args.Length is not (1 or 2) || !File.Exists(args[0]))
{
    Console.Error.WriteLine("Usage: migration-scan.cs <existing solution> [<output.tsv>]");
    return 2;
}

var solutionPath = Path.GetFullPath(args[0]);
var root = Path.GetDirectoryName(solutionPath)!;
var sites = new SortedSet<Site>();
var leads = new SortedDictionary<(string Name, string Binding), int>();
var scanned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
var unresolved = new SortedSet<string>(StringComparer.Ordinal);

using var workspace = MSBuildWorkspace.Create(new Dictionary<string, string> { ["Configuration"] = "Release" });
var loadFailures = 0;
var loadWarnings = 0;
using var loading = workspace.RegisterWorkspaceFailedHandler(loaded =>
{
    if (loaded.Diagnostic.Kind == WorkspaceDiagnosticKind.Failure)
        Interlocked.Increment(ref loadFailures);
    else
        Interlocked.Increment(ref loadWarnings);
    Console.Error.WriteLine($"{loaded.Diagnostic.Kind}: {loaded.Diagnostic.Message}");
});
var solution = await workspace.OpenSolutionAsync(solutionPath);
var compilations = await Task.WhenAll(solution.Projects.Select(async project => (await project.GetCompilationAsync())!));
var errors = compilations.AsParallel().Sum(compilation => compilation.GetDiagnostics().Count(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));
foreach (var compilation in compilations)
{
    foreach (var tree in compilation.SyntaxTrees)
    {
        var path = Path.GetRelativePath(root, tree.FilePath).Replace('\\', '/');
        if (path.StartsWith("..", StringComparison.Ordinal) || path.Contains("/obj/") || !scanned.Add(path))
            continue;

        Scan(path, tree, compilation.GetSemanticModel(tree));
    }
}

if (args.Length > 1)
    File.WriteAllText(args[1], "Category\tDetail\tArea\tPath\tLine\n" + string.Concat(sites.Select(site => $"{site.Category}\t{site.Detail}\t{site.Area}\t{site.Path}\t{site.Line}\n")));

Console.WriteLine($"projects={solution.Projects.Count()} files={scanned.Count} loadFailures={loadFailures} loadWarnings={loadWarnings} compilationErrors={errors} unresolvedNames={unresolved.Count}");
foreach (var name in unresolved)
    Console.WriteLine($"  unresolved {name}");
Console.WriteLine("\nCategory\tDetail\tsrc\ttest\tsamples\tother\tFiles");
foreach (var group in sites.GroupBy(site => (site.Category, site.Detail)))
{
    int Count(string area) => group.Count(site => site.Area == area);
    Console.WriteLine($"{group.Key.Category}\t{group.Key.Detail}\t{Count("src")}\t{Count("test")}\t{Count("samples")}\t{Count("other")}\t{group.Select(site => site.Path).Distinct().Count()}");
}

Console.WriteLine($"\n{sites.Count} sites in {sites.Select(site => site.Path).Distinct().Count()} files");
Console.WriteLine("\nNames from the earlier syntax scan, by what they bind to");
Console.WriteLine($"{leads.Values.Sum()} matches");
foreach (var ((name, binding), count) in leads)
    Console.WriteLine($"{name}\t{binding}\t{count}");
return loadFailures + errors + unresolved.Count == 0 ? 0 : 1;

void Scan(string path, SyntaxTree tree, SemanticModel model)
{
    foreach (var node in tree.GetRoot().DescendantNodes(descendIntoTrivia: true))
    {
        switch (node)
        {
            case SimpleNameSyntax name:
                ScanName(name);
                break;
            case BaseObjectCreationExpressionSyntax creation when model.GetOperation(creation) is IObjectCreationOperation operation:
                if (created.TryGetValue(FullName(operation.Constructor!.ContainingType), out var category))
                    Add(category, DescribeCreation(operation, creation is ImplicitObjectCreationExpressionSyntax), creation);
                break;
            case WithExpressionSyntax with when model.GetTypeInfo(with).Type is { } type && created.TryGetValue(FullName(type), out var copied):
                Add(copied, "with expression", with);
                break;
            case LiteralExpressionSyntax { Token.Value: string text } literal when text.Contains("param(") || text.Contains("fixed(") || watchedNames.Any(name => name.Length > 12 && text.Contains(name)):
                Add("text in a C# string", text.Contains("param(") || text.Contains("fixed(") ? "constant marker" : "type or member name", literal);
                break;
        }
    }

    // The earlier scan matched syntax in files that contain one of these texts. Bind the same matches.
    var source = tree.ToString();
    if (!leadFiles.Any(source.Contains))
        return;

    foreach (var node in tree.GetRoot().DescendantNodes())
    {
        (string? Name, SyntaxNode? Node) lead = node switch
        {
            InvocationExpressionSyntax invocation when leadCalls.Contains(invocation.Expression.GetLastToken().ValueText) => (invocation.Expression.GetLastToken().ValueText, node),
            ObjectCreationExpressionSyntax creation when leadCreations.Contains(creation.Type.ToString().Split('.').Last()) => (creation.Type.ToString().Split('.').Last(), node),
            IdentifierNameSyntax { Identifier.ValueText: "OperationSymbol" } => ("OperationSymbol", node),
            _ => (null, null)
        };
        if (lead.Name is null)
            continue;

        var binding = Resolve(model, lead.Node!) is { } symbol ? Owner(symbol) : "unbound";
        leads[(lead.Name, binding)] = leads.GetValueOrDefault((lead.Name, binding)) + 1;
    }

    void ScanName(SimpleNameSyntax name)
    {
        var symbol = Resolve(model, name);
        if (symbol is null)
        {
            if (watchedNames.Contains(name.Identifier.ValueText) && name.Parent is not (NameColonSyntax or NameEqualsSyntax { Parent: UsingDirectiveSyntax }))
                unresolved.Add($"{path}:{Line(name)} {name}");
            return;
        }

        var documentation = name.IsPartOfStructuredTrivia();
        if (symbol is INamedTypeSymbol type)
        {
            if (types.TryGetValue(FullName(type), out var category))
                Add(category, documentation ? "documentation" : DescribeTypeUse(name), name);
            else if (documentation && created.ContainsKey(FullName(type)))
                Add("documentation reference", type.Name, name);
            return;
        }

        if (symbol is not (IMethodSymbol { MethodKind: not MethodKind.Constructor } or IPropertySymbol))
            return;

        var owner = Owner(symbol);
        if (members.TryGetValue($"{owner}.{symbol.Name}", out var member))
            Add(member, documentation ? "documentation" : DescribeUse(name, symbol), name);
        else if (textTypes.Any(text => owner == $"{expressions}.{text}"))
            Add("expression text", documentation ? "documentation" : $"{owner[(owner.LastIndexOf('.') + 1)..]}.{symbol.Name}{DescribeLiterals(name)}", name);
        else if (owner == $"{expressions}.ExpressionDraft" && symbol is IMethodSymbol { Name: "Build" or "TryBuild" } build && build.Parameters is [{ Type.Name: "IReadOnlyList" }, ..])
            Add("search space", "built inside ExpressionDraft.Build", name);
    }

    string DescribeUse(SimpleNameSyntax name, ISymbol symbol)
    {
        if (symbol is IPropertySymbol)
            return "property";
        if (name.FirstAncestorOrSelf<InvocationExpressionSyntax>() is not { } invocation || invocation.Expression.GetLastToken() != name.GetLastToken() || model.GetOperation(invocation) is not IInvocationOperation operation)
            return "method reference";

        if (operation.Arguments.FirstOrDefault(argument => argument.Parameter?.Name == "selectionWeights") is { } weights)
            return $"factory, {DescribeWeights(weights)}";

        var value = operation.Arguments.FirstOrDefault(argument => argument.Parameter?.Name == "value")?.Value;
        return value is IConversionOperation { Operand.Type.SpecialType: SpecialType.System_Int32 } ? "call with an integer" : "call";
    }

    string DescribeLiterals(SimpleNameSyntax name)
    {
        if (name.FirstAncestorOrSelf<InvocationExpressionSyntax>() is not { } invocation || model.GetOperation(invocation) is not IInvocationOperation operation)
            return "";

        var literals = operation.Arguments.FirstOrDefault(argument => argument.Parameter?.Name == "numericLiterals");
        return literals is null ? "" : literals.ArgumentKind == ArgumentKind.DefaultValue ? " (default literals)" : " (explicit literals)";
    }

    void Add(string category, string detail, SyntaxNode node)
    {
        var area = path.Split('/')[0] is "src" or "test" or "samples" ? path.Split('/')[0] : "other";
        sites.Add(new Site(category, detail, area, path, Line(node), node.SpanStart));
    }

    int Line(SyntaxNode node) => node.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
}

static string DescribeCreation(IObjectCreationOperation creation, bool targetTyped)
{
    IArgumentOperation? Argument(string name) => creation.Arguments.FirstOrDefault(argument => argument.Parameter?.Name == name);
    var parameters = creation.Constructor!.Parameters;
    var detail = creation.Constructor.ContainingType.Name switch
    {
        "ExpressionTreeSearchSpace" when Argument("operations") is not null => Argument("constants") is not { } constants ? "constants omitted" : IsEmpty(constants.Value) ? "constants empty" : "constants given",
        "ExpressionTreeSearchSpace" when Argument("selectionWeights") is { } weights => $"symbol list, {DescribeWeights(weights)}",
        "ExpressionTreeSearchSpace" => parameters[2].Type.ToDisplayString().Contains("Weight") ? "symbol and weight pairs" : "symbol list",
        "SymbolicRegressionProblem" => Argument("useLinearScaling")?.ArgumentKind == ArgumentKind.DefaultValue ? "scaling omitted" : "scaling explicit",
        "VariableSymbol" => DescribeWeights(Argument("selectionWeights")!),
        _ => "constructor"
    };
    return targetTyped ? $"{detail}, target-typed" : detail;
}

// A forwarded parameter says nothing about whether its caller supplies weights.
static string DescribeWeights(IArgumentOperation argument) => argument switch
{
    { ArgumentKind: ArgumentKind.DefaultValue } => "weights omitted",
    { Value.ConstantValue: { HasValue: true, Value: null } } => "weights null",
    { Value: IParameterReferenceOperation or IConversionOperation { Operand: IParameterReferenceOperation } } => "weights forwarded",
    _ => "weights given"
};

static bool IsEmpty(IOperation value) => value switch
{
    IConversionOperation conversion => IsEmpty(conversion.Operand),
    ICollectionExpressionOperation collection => collection.Elements.IsEmpty,
    IInvocationOperation { TargetMethod: { Name: "Empty", Parameters.IsEmpty: true } } => true,
    _ => false
};

static string DescribeTypeUse(SimpleNameSyntax name) => name.AncestorsAndSelf().Select(node => node switch
{
    BaseTypeSyntax => "base type",
    TypeOfExpressionSyntax => "typeof",
    PatternSyntax or SwitchExpressionArmSyntax => "pattern",
    BinaryExpressionSyntax { RawKind: (int)SyntaxKind.IsExpression } => "pattern",
    TypeArgumentListSyntax => "type argument",
    ArrayTypeSyntax => "array",
    ParameterSyntax => "parameter",
    ExpressionSyntax and not TypeSyntax => "expression",
    MemberDeclarationSyntax => "member type",
    _ => null
}).First(use => use is not null)!;

static ISymbol? Resolve(SemanticModel model, SyntaxNode node)
{
    var info = model.GetSymbolInfo(node);
    var symbol = info.Symbol ?? info.CandidateSymbols.FirstOrDefault();
    return symbol is IAliasSymbol alias ? alias.Target : symbol;
}

static string Owner(ISymbol symbol)
{
    var type = symbol as INamedTypeSymbol ?? symbol.ContainingType;
    // Members of an extension block belong to an unnamed type inside the static class.
    while (type is { IsExtension: true })
        type = type.ContainingType;
    return type is null ? "" : FullName(type);
}

static string FullName(ITypeSymbol type) => type.OriginalDefinition.ToDisplayString(SymbolDisplayFormat.CSharpErrorMessageFormat);

internal sealed record Site(string Category, string Detail, string Area, string Path, int Line, int Position) : IComparable<Site>
{
    public int CompareTo(Site? other)
    {
        return other is null ? 1 : (Category, Detail, Path, Position).CompareTo((other.Category, other.Detail, other.Path, other.Position));
    }
}
