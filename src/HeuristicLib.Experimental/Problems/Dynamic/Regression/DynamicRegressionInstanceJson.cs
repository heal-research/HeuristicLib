using System.Text.Json;
using System.Text.Json.Serialization;
using HEAL.HeuristicLib.Data;
using HEAL.HeuristicLib.Encodings.SymbolicExpressions;

namespace HEAL.HeuristicLib.Problems.Dynamic.Regression;

/// <summary>
/// Versioned JSON for benchmark instances, independent of live problem and RNG state.
/// Target constants and variables preserve prediction semantics, not genotype mutation settings or display names.
/// Only the explicitly listed standard operations are supported; other symbols fail rather than being substituted.
/// </summary>
public static class DynamicRegressionInstanceJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true
    };

    // These identifiers belong to schema version 1; they must not follow CLR type or display-name changes.
    private static readonly IReadOnlyDictionary<string, OperationSymbol> Operations = new Dictionary<string, OperationSymbol>
    {
        ["add"] = Symbols.Addition,
        ["subtract"] = Symbols.Subtraction,
        ["multiply"] = Symbols.Multiplication,
        ["divide"] = Symbols.Division,
        ["negate"] = Symbols.Negation,
        ["sin"] = Symbols.Sine,
        ["cos"] = Symbols.Cosine,
        ["tan"] = Symbols.Tangent,
        ["tanh"] = Symbols.HyperbolicTangent,
        ["exp"] = Symbols.Exponential,
        ["log"] = Symbols.Logarithm,
        ["sqrt"] = Symbols.SquareRoot,
        ["abs"] = Symbols.Absolute,
        ["square"] = Symbols.Square,
        ["cube"] = Symbols.Cube,
        ["cbrt"] = Symbols.CubeRoot,
        ["power"] = Symbols.Power,
        ["root"] = Symbols.Root,
        ["analyticQuotient"] = Symbols.AnalyticQuotient,
        ["sigmoid"] = Symbols.Sigmoid
    };

    public static string Serialize(DynamicRegressionInstance instance)
    {
        var provenance = instance.Provenance;
        var document = new InstanceDocument(1, instance.Id,
            instance.Inputs.Columns.Cast<Series<double>>().Select(column => new ColumnDocument(column.Name, column.Values.ToArray())).ToArray(),
            instance.Targets.Select(target => Encode(target.Root)).ToArray(),
            instance.ConceptSequence.ToArray(), instance.Noise.ToArray(),
            new ProvenanceDocument(provenance.Generator, provenance.Version, provenance.Seed, provenance.Parameters.ToArray(), provenance.Source));
        return JsonSerializer.Serialize(document, Options);
    }

    public static DynamicRegressionInstance Deserialize(string json)
    {
        var document = JsonSerializer.Deserialize<InstanceDocument>(json, Options)
            ?? throw new JsonException("An instance document is required.");
        if (document.SchemaVersion != 1)
            throw new JsonException($"Unsupported regression instance schema version {document.SchemaVersion}.");
        Require(document.Inputs, "inputs");
        Require(document.Targets, "targets");
        Require(document.ConceptSequence, "conceptSequence");
        Require(document.Noise, "noise");
        Require(document.Provenance, "provenance");
        var provenance = document.Provenance;
        Require(provenance.Parameters, "parameters");
        var inputs = new DataFrame(document.Inputs.Select(column =>
        {
            Require(column, "input column");
            Require(column.Values, "input values");
            return new Series<double>(column.Name, column.Values);
        }));
        return new DynamicRegressionInstance(document.Id, inputs,
            document.Targets.Select(node => Decode(node).Build()).ToArray(), document.ConceptSequence, document.Noise,
            new RegressionInstanceProvenance(provenance.Generator, provenance.Version, provenance.Seed, provenance.Parameters, provenance.Source));
    }

    private static NodeDocument Encode(ExpressionNode node)
    {
        if (node is NumericConstantExpressionNode constant)
            return new NodeDocument("constant", constant.Value, null, []);
        if (node is VariableExpressionNode variable)
            return new NodeDocument("variable", null, variable.VariableName, []);
        var operation = Operations.FirstOrDefault(pair => pair.Value == node.Symbol).Key;
        if (operation is null)
            throw new NotSupportedException($"Target symbol '{node.Symbol.Name}' has no schema-v1 representation.");
        return new NodeDocument(operation, null, null, Enumerable.Range(0, node.Arity).Select(index => Encode(node.GetChild(index))).ToArray());
    }

    private static ExpressionDraft Decode(NodeDocument node)
    {
        Require(node, "target node");
        Require(node.Children, "node children");
        if (node.Operation == "constant" && node.Value is { } value && double.IsFinite(value)
            && node.Variable is null && node.Children.Length == 0)
            return ExpressionDraft.Constant(value);
        if (node.Operation == "variable" && !string.IsNullOrWhiteSpace(node.Variable)
            && node.Value is null && node.Children.Length == 0)
            return ExpressionDraft.Variable(node.Variable);
        if (node.Operation is not null && Operations.TryGetValue(node.Operation, out var symbol)
            && node.Value is null && node.Variable is null && node.Children.Length == symbol.Arity)
            return ExpressionDraft.Apply(symbol, node.Children.Select(Decode).ToArray());
        throw new JsonException($"Invalid target node or unsupported operation '{node.Operation}'.");
    }

    // JSON can contain explicit nulls even for required, non-nullable members.
    private static void Require(object? value, string name)
    {
        if (value is null)
            throw new JsonException($"'{name}' must not be null.");
    }

    private sealed record InstanceDocument(
        int SchemaVersion, string Id, ColumnDocument[] Inputs, NodeDocument[] Targets,
        int[] ConceptSequence, double[] Noise, ProvenanceDocument Provenance);
    private sealed record ColumnDocument(string Name, double[] Values);
    private sealed record NodeDocument(string Operation, double? Value, string? Variable, NodeDocument[] Children);
    private sealed record ProvenanceDocument(
        string Generator, string Version, int? Seed, RegressionGenerationParameter[] Parameters, string? Source);
}
