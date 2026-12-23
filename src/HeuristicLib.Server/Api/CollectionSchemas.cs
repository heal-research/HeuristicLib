using System.Text.Json;
using HEAL.HeuristicLib.Worker;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace HEAL.HeuristicLib.Server;

/// <summary>Completes the OpenAPI document where its generator cannot know the JSON conventions of the server.</summary>
public sealed class CollectionSchemas : IOpenApiSchemaTransformer
{
    public async Task TransformAsync(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken cancellationToken)
    {
        // The server omits fields without a value.
        foreach (var property in context.JsonTypeInfo.Properties.Where(property => property.IsGetNullable || Nullable.GetUnderlyingType(property.PropertyType) is not null))
            schema.Required?.Remove(property.Name);

        var type = context.JsonTypeInfo.Type;
        type = Nullable.GetUnderlyingType(type) ?? type;
        if (type == typeof(double))
        {
            schema.Type = JsonSchemaType.Number | JsonSchemaType.Object;
            schema.Description ??= "A number, or an object such as {\"$real\":\"Infinity\"} for a value that JSON cannot express.";
        }

        // The generator cannot look inside a converter, and leaves the type of these collections open.
        if (schema.Type is not null)
            return;
        if (ItemOf(type) is Type item)
        {
            schema.Type = JsonSchemaType.Array;
            schema.Items = await context.GetOrCreateSchemaAsync(item, cancellationToken: cancellationToken);
        }
        else if (type == typeof(ValueMap<string, string>))
        {
            schema.Type = JsonSchemaType.Object;
            schema.AdditionalProperties = new OpenApiSchema { Type = JsonSchemaType.String };
        }
    }

    private static Type? ItemOf(Type type)
    {
        Type[] items =
        [
            typeof(string), typeof(double), typeof(RunRequest), typeof(ProblemDescription), typeof(TableDescription), typeof(ResultColumn),
            typeof(ObjectiveDirection), typeof(Result), typeof(JsonElement)
        ];
        return type.IsGenericType && type.GetGenericTypeDefinition() == typeof(ValueArray<>)
            ? items.FirstOrDefault(item => item == type.GenericTypeArguments[0])
            : null;
    }
}
