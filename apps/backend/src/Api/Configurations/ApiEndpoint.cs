using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Configurations;

internal abstract class ApiEndpoint(HttpMethod method, string path, Delegate handler)
{
    public HttpMethod Method { get; } = method;
    public string Path { get; } = path;
    public Delegate Handler { get; } = handler;

    public virtual void Configure(RouteHandlerBuilder builder) { }
}

internal static class ApiEndpointExtensions
{
    public static void UseApiEndpoints(this WebApplication app)
    {
        var endpointTypes = typeof(IAssemblyMarker)
            .Assembly.GetTypes()
            .Where(type => !type.IsAbstract && type.IsSubclassOf(typeof(ApiEndpoint)));

        foreach (var type in endpointTypes)
        {
            var endpoint = (ApiEndpoint)Activator.CreateInstance(type)!;
            var builder = app.MapMethods(endpoint.Path, [endpoint.Method.Method], endpoint.Handler)
                .WithName(type.Name)
                .WithTags(FeatureOf(type));
            endpoint.Configure(builder);
            builder.Add(DocumentUnauthorizedResponse);
        }
    }

    // Runs after Configure, once AllowAnonymous is known.
    private static void DocumentUnauthorizedResponse(EndpointBuilder endpoint)
    {
        if (!endpoint.Metadata.OfType<IAllowAnonymous>().Any())
        {
            endpoint.Metadata.Add(
                new ProducesResponseTypeMetadata(
                    StatusCodes.Status401Unauthorized,
                    typeof(ProblemDetails),
                    ["application/problem+json"]
                )
            );
        }
    }

    private static string FeatureOf(Type endpointType)
    {
        const string featuresNamespace = "Api.Features.";
        var ns = endpointType.Namespace ?? string.Empty;
        if (!ns.StartsWith(featuresNamespace, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Endpoint '{endpointType.Name}' must live in a namespace under '{featuresNamespace}<Feature>'."
            );
        }

        return ns[featuresNamespace.Length..].Split('.')[0];
    }
}
