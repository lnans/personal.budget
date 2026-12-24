using Api.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Api.Configurations.OpenApi;

internal sealed class BearerSecurityTransformer
    : IOpenApiDocumentTransformer,
        IOpenApiOperationTransformer
{
    private const string SchemeName = BearerAuthenticationHandler.SchemeName;

    public Task TransformAsync(
        OpenApiDocument document,
        OpenApiDocumentTransformerContext context,
        CancellationToken cancellationToken
    )
    {
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes[SchemeName] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            Description = "Access token returned by the sign-in and refresh endpoints.",
        };
        return Task.CompletedTask;
    }

    public Task TransformAsync(
        OpenApiOperation operation,
        OpenApiOperationTransformerContext context,
        CancellationToken cancellationToken
    )
    {
        var isAnonymous = context
            .Description.ActionDescriptor.EndpointMetadata.OfType<IAllowAnonymous>()
            .Any();

        if (!isAnonymous)
        {
            operation.Security =
            [
                new OpenApiSecurityRequirement
                {
                    [new OpenApiSecuritySchemeReference(SchemeName, context.Document)] = [],
                },
            ];
        }
        return Task.CompletedTask;
    }
}
