namespace Personal.Budget.Api.Configurations;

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
            var builder = app.MapMethods(endpoint.Path, [endpoint.Method.Method], endpoint.Handler);
            endpoint.Configure(builder);
        }
    }
}
