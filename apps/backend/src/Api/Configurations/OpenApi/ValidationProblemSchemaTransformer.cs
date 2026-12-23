using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Api.Configurations.OpenApi;

internal sealed class ValidationProblemSchemaTransformer : IOpenApiSchemaTransformer
{
    private const string CodesProperty = "codes";

    public Task TransformAsync(
        OpenApiSchema schema,
        OpenApiSchemaTransformerContext context,
        CancellationToken cancellationToken
    )
    {
        if (
            context.JsonPropertyInfo is not null
            || context.JsonTypeInfo.Type != typeof(HttpValidationProblemDetails)
        )
        {
            return Task.CompletedTask;
        }

        schema.Properties ??= new Dictionary<string, IOpenApiSchema>();
        schema.Properties[CodesProperty] = new OpenApiSchema
        {
            Type = JsonSchemaType.Object,
            AdditionalProperties = new OpenApiSchema
            {
                Type = JsonSchemaType.Array,
                Items = new OpenApiSchema { Type = JsonSchemaType.String },
            },
        };
        return Task.CompletedTask;
    }
}
