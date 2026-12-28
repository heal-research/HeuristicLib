using System.Text.Json.Nodes;
using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib.Configuration;

/// <summary>Describes the documents that a catalog can build for one root type as a JSON Schema.</summary>
/// <remarks>
/// Each slot and each configuration bound to a slot becomes one entry of <c>$defs</c>, because configurations nest without a
/// limit. A slot lists what a compatibility query does not rule out. The schema must accept every valid document, so it
/// accepts any value where only the whole document decides. Use one instance per schema.
/// </remarks>
internal sealed class ConfigurationSchema
{
    // A configuration whose child slot nests its own type argument deeper would otherwise yield new slot types forever.
    private const int MaxTypeDepth = 8;

    private const string Reference = "reference";
    private const string Definition = "definition";
    private const string Integer = "integer";
    private const string Real = "real";
    private const string Decimal = "decimal";

    private readonly ConfigurationCatalog catalog;
    private readonly ConfigurationSettings settings;
    private readonly JsonObject entries;
    private readonly Dictionary<(Type, ExecutionSignature?), string> slots = [];
    private readonly Dictionary<(string, ValueArray<Type>, ExecutionSignature?), string> components = [];
    // Completing one entry can request further ones.
    private readonly Queue<Action> pending = [];

    internal ConfigurationSchema(ConfigurationCatalog catalog, ConfigurationSettings settings)
    {
        this.catalog = catalog;
        this.settings = settings;
        entries = new JsonObject
        {
            [Reference] = Tag("$ref"),
            // A named definition takes its type from its uses, and an unused one is not checked at all.
            [Definition] = Closed([("type", OfType("string")), ("parameters", OfType("object"))], ["type"]),
            [Integer] = AnyOf([OfType("integer"), Tag("$integer")]),
            [Real] = AnyOf([OfType("number"), Tag("$real"), Tag("$integer")]),
            [Decimal] = AnyOf([OfType("integer"), Tag("$decimal"), Tag("$integer")])
        };
    }

    internal JsonObject Create(Type rootType, ExecutionSignature? execution)
    {
        var root = AnyOf(Components(catalog.FindCompatible(rootType, execution), execution));
        while (pending.TryDequeue(out var complete))
            complete();
        var schema = Closed(
        [
            ("version", new JsonObject { ["const"] = ConfigurationDocument.CurrentVersion }),
            ("root", root),
            ("definitions", new JsonObject { ["type"] = "object", ["additionalProperties"] = Link(Definition) })
        ], ["version", "root"]);
        schema.Insert(0, "$schema", "https://json-schema.org/draft/2020-12/schema");
        schema.Add("$defs", entries);
        return schema;
    }

    private IEnumerable<JsonNode> Components(IEnumerable<ConfigurationMatch> matches, ExecutionSignature? execution)
    {
        return matches.Where(match => match.Compatibility != ConfigurationCompatibility.Incompatible)
            .Select(match => match.Description).Where(IsBuildable).Select(description => Component(description, execution));
    }

    private JsonObject Component(ConfigurationDescription description, ExecutionSignature? execution)
    {
        return Entry(components, (description.Id, description.TypeArguments, execution), description.Id, () => Describe(description, execution));
    }

    private JsonObject Slot(ParameterDescription slot, ExecutionSignature? execution)
    {
        return Entry(slots, (slot.ValueType, execution), ExecutionSignature.Name(slot.ValueType),
            () => AnyOf([Link(Reference), .. Components(catalog.FindCompatible(slot, execution), execution)]));
    }

    // Links to the entry for a key and adds it on first use. The subject only names the entry.
    private JsonObject Entry<TKey>(Dictionary<TKey, string> known, TKey key, string subject, Func<JsonObject> describe) where TKey : notnull
    {
        if (!known.TryGetValue(key, out var name))
        {
            var stem = PlainName(subject);
            name = Enumerable.Range(1, int.MaxValue).Select(i => i == 1 ? stem : $"{stem}-{i}").First(candidate => entries.TryAdd(candidate, null));
            known.Add(key, name);
            pending.Enqueue(() => entries[name] = describe());
        }
        return Link(name);
    }

    // Keeps the letters and digits of a type name or identifier, which need no escaping in a link.
    private static string PlainName(string subject)
    {
        var plain = string.Concat(subject.Select(character => char.IsAsciiLetterOrDigit(character) ? character : ' '));
        var words = plain.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return words.Length == 0 ? "entry" : string.Join('.', words);
    }

    // No document can build a configuration that needs a value which only the host can supply.
    private bool IsBuildable(ConfigurationDescription description)
    {
        return !description.Parameters.Values.Any(input => input.IsRequired && !input.IsNullable && IsUnavailable(input));
    }

    private bool IsUnavailable(ParameterDescription input)
    {
        return input.Participation == ParameterParticipation.Setting && settings.Unavailable(input.ValueType) is not null;
    }

    private JsonObject Describe(ConfigurationDescription description, ExecutionSignature? execution)
    {
        var inputs = description.Parameters.Values.Where(input => input.IsNullable || !IsUnavailable(input)).ToArray();
        var required = inputs.Where(input => input.IsRequired).Select(input => input.Name).ToArray();
        var parameters = Closed(inputs.Select(input => (input.Name, Input(description, input, execution))), required);
        return Closed([("type", new JsonObject { ["const"] = JsonOutput.RequireUnicode(description.Id) }), ("parameters", parameters)],
            required.Length == 0 ? ["type"] : ["type", "parameters"]);
    }

    private JsonObject Input(ConfigurationDescription owner, ParameterDescription input, ExecutionSignature? execution)
    {
        if (IsUnavailable(input))
            return OfType("null");
        JsonObject value;
        if (input.Participation == ParameterParticipation.Setting)
            value = Value(input.Shape);
        else if (input.Participation == ParameterParticipation.Reference || Depth(input.ValueType) > MaxTypeDepth)
            value = AnyOf([Link(Reference), Link(Definition)]);
        else
            value = Slot(input, ConfigurationMatch.ChildExecution(owner, input, execution));
        if (input.IsList)
            value = ListOf(value);
        return input.IsNullable ? OrNull(value) : value;
    }

    private static int Depth(Type type)
    {
        Type[] parts = type.HasElementType ? [type.GetElementType()!] : type.GetGenericArguments();
        return 1 + parts.Select(Depth).DefaultIfEmpty().Max();
    }

    private static JsonObject Value(ParameterShape shape)
    {
        return shape switch
        {
            ParameterShape.Boolean => OfType("boolean"),
            ParameterShape.Integer => Link(Integer),
            ParameterShape.Real => Link(Real),
            ParameterShape.Decimal => Link(Decimal),
            ParameterShape.Text => OfType("string"),
            ParameterShape.Enumeration enumeration => OneOfNames(enumeration.Choices),
            ParameterShape.Choice { Alternatives.Count: > 0 } choice => AnyOf(Ordered(choice.Alternatives).Select(pair => Value(pair.Value))),
            ParameterShape.Sequence sequence => ListOf(Value(sequence.Element)),
            ParameterShape.Object data => Data(data),
            // The metadata does not determine the value, so any value fits.
            _ => []
        };
    }

    // Data with a reserved key must be wrapped, and other data can be.
    private static JsonObject Data(ParameterShape.Object data)
    {
        var plain = Fields(data);
        plain.Add("propertyNames", new JsonObject { ["not"] = OneOfNames(ConfigurationJson.ReservedKeys) });
        return AnyOf([plain, Closed([("$data", Fields(data))], ["$data"])]);
    }

    // The converter decides which fields it needs and whether one can be null, which the shape does not say.
    private static JsonObject Fields(ParameterShape.Object data)
    {
        return new JsonObject
        {
            ["type"] = "object",
            ["properties"] = Properties(Ordered(data.Fields).Select(pair => (pair.Key, OrNull(Value(pair.Value)))))
        };
    }

    private static IEnumerable<(string Key, ParameterShape Value)> Ordered(ValueMap<string, ParameterShape> shapes)
    {
        return shapes.OrderBy(pair => pair.Key, StringComparer.Ordinal);
    }

    private static JsonObject Tag(string tag) => Closed([(tag, OfType("string"))], [tag]);

    // An object with only the listed properties.
    private static JsonObject Closed(IEnumerable<(string Name, JsonObject Schema)> properties, string[] required)
    {
        var schema = new JsonObject { ["type"] = "object", ["properties"] = Properties(properties) };
        if (required.Length > 0)
            schema.Add("required", Names(required));
        schema.Add("additionalProperties", false);
        return schema;
    }

    private static JsonObject Properties(IEnumerable<(string Name, JsonObject Schema)> properties)
    {
        return new JsonObject(properties.Select(property => KeyValuePair.Create(JsonOutput.RequireUnicode(property.Name), (JsonNode?)property.Schema)));
    }

    private static JsonObject AnyOf(IEnumerable<JsonNode> alternatives)
    {
        var schemas = new JsonArray([.. alternatives]);
        // The draft requires at least one alternative. Nothing satisfies the negation of the empty schema.
        return schemas.Count > 0 ? new JsonObject { ["anyOf"] = schemas } : new JsonObject { ["not"] = new JsonObject() };
    }

    private static JsonObject OrNull(JsonObject schema) => AnyOf([schema, OfType("null")]);

    private static JsonObject ListOf(JsonObject schema) => new() { ["type"] = "array", ["items"] = schema };

    private static JsonObject OfType(string type) => new() { ["type"] = type };

    private static JsonObject OneOfNames(IEnumerable<string> names) => new() { ["enum"] = Names(names) };

    private static JsonArray Names(IEnumerable<string> names)
    {
        return [.. names.Select(name => (JsonNode)JsonOutput.RequireUnicode(name))];
    }

    private static JsonObject Link(string name) => new() { ["$ref"] = $"#/$defs/{name}" };
}
