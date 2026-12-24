using System.Text.Json;
using System.Text.Json.Nodes;

namespace HEAL.HeuristicLib.Tests.Configuration;

// Evaluates the part of JSON Schema 2020-12 that the configuration schema uses. An unknown keyword throws, so that a test
// cannot pass because the evaluator skipped a rule.
internal static class JsonSchemaEvaluator
{
    public static bool Accepts(string schema, string json)
    {
        var root = JsonNode.Parse(schema)!;
        return Accepts(root, JsonNode.Parse(json), root);
    }

    public static bool Accepts(JsonNode schema, JsonNode? value, JsonNode root)
    {
        return schema is JsonObject rules ? rules.All(rule => Holds(rule.Key, rule.Value!, rules, value, root)) : schema.GetValue<bool>();
    }

    private static bool Holds(string keyword, JsonNode rule, JsonObject rules, JsonNode? value, JsonNode root)
    {
        var data = value as JsonObject;
        return keyword switch
        {
            "$schema" or "$defs" or "description" or "default" => true,
            "$ref" => Accepts(root["$defs"]![rule.GetValue<string>()["#/$defs/".Length..]]!, value, root),
            "type" => IsOfType(value, rule.GetValue<string>()),
            "const" => JsonNode.DeepEquals(rule, value),
            "enum" => rule.AsArray().Any(name => JsonNode.DeepEquals(name, value)),
            "anyOf" => rule.AsArray().Any(alternative => Accepts(alternative!, value, root)),
            "not" => !Accepts(rule, value, root),
            "items" => value is not JsonArray list || list.All(item => Accepts(rule, item, root)),
            "required" => data is null || rule.AsArray().All(name => data.ContainsKey(name!.GetValue<string>())),
            "properties" => data is null || data.All(field => rule[field.Key] is not JsonNode known || Accepts(known, field.Value, root)),
            "additionalProperties" => data is null
                || data.All(field => rules["properties"]?.AsObject().ContainsKey(field.Key) == true || Accepts(rule, field.Value, root)),
            "propertyNames" => data is null || data.All(field => Accepts(rule, JsonValue.Create(field.Key), root)),
            _ => throw new NotSupportedException($"Unknown keyword '{keyword}'.")
        };
    }

    private static bool IsOfType(JsonNode? value, string type)
    {
        var kind = value?.GetValueKind() ?? JsonValueKind.Null;
        return type switch
        {
            "null" => kind == JsonValueKind.Null,
            "boolean" => kind is JsonValueKind.True or JsonValueKind.False,
            "string" => kind == JsonValueKind.String,
            "array" => kind == JsonValueKind.Array,
            "object" => kind == JsonValueKind.Object,
            "number" => kind == JsonValueKind.Number,
            // The draft counts every number without a fraction, such as 1.0.
            "integer" => kind == JsonValueKind.Number && double.IsInteger(double.Parse(value!.ToJsonString(), System.Globalization.CultureInfo.InvariantCulture)),
            _ => throw new NotSupportedException($"Unknown type '{type}'.")
        };
    }
}
